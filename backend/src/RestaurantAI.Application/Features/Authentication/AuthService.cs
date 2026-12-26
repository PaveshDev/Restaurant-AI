using System.Text.RegularExpressions;
using RestaurantAI.Application.DTOs.Auth;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Application.Features.Authentication;

public record MessagingDefaults(string TimeZoneId);

/// <summary>
/// Handles SaaS restaurant onboarding, credential verification, and refresh token rotation.
/// </summary>
public sealed class AuthService : IAuthService
{
    private readonly MessagingDefaults? _defaults;
    private const int RefreshTokenDays = 14;
    private readonly IIdentityRepository _repository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenGenerator _jwtGenerator;
    private readonly ITenantContext _tenantContext;
    private readonly IPhoneNumberNormalizer? _phoneNormalizer;

    public AuthService(
        IIdentityRepository repository,
        IPasswordHasher passwordHasher,
        IJwtTokenGenerator jwtGenerator,
        ITenantContext tenantContext,
        IPhoneNumberNormalizer? phoneNormalizer = null, MessagingDefaults? defaults = null)
    {
        _defaults = defaults;
        _repository = repository;
        _passwordHasher = passwordHasher;
        _jwtGenerator = jwtGenerator;
        _tenantContext = tenantContext;
        _phoneNormalizer = phoneNormalizer;
    }

    public async Task<AuthResponse> RegisterRestaurantOwnerAsync(
        RegisterRestaurantRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (await _repository.EmailExistsAsync(normalizedEmail, cancellationToken))
        {
            throw new DomainException("An account with this email already exists.");
        }

        var slug = await GenerateUniqueSlugAsync(request.RestaurantName, cancellationToken);
        var phone = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null :
            _phoneNormalizer?.NormalizeToE164(request.PhoneNumber) ?? request.PhoneNumber;
        var tenant = new Tenant(request.RestaurantName, slug, normalizedEmail, phone);

        // Scope the onboarding request to the newly provisioned tenant so SaveChanges validation passes.
        _tenantContext.SetTenant(tenant.Id);

        var restaurant = new Restaurant(tenant.Id, request.RestaurantName, slug, request.CuisineType);
        if (_defaults != null) restaurant.ConfigureMessaging(restaurant.Messaging() with { TimeZoneId = _defaults.TimeZoneId });
        if (_phoneNormalizer is not null)
            restaurant.UpdateDefaultCountryCode(_phoneNormalizer.DefaultCountryCode);
        var branch = new RestaurantBranch(
            tenant.Id,
            restaurant.Id,
            string.IsNullOrWhiteSpace(request.BranchName) ? "Main Location" : request.BranchName,
            request.BranchAddress,
            request.BranchCity,
            phone);

        var passwordHash = _passwordHasher.Hash(request.Password);
        var owner = new User(
            tenant.Id,
            normalizedEmail,
            passwordHash,
            request.OwnerFirstName,
            request.OwnerLastName,
            UserRole.RestaurantOwner,
            phone);

        await _repository.AddTenantAsync(tenant, cancellationToken);
        await _repository.AddRestaurantAsync(restaurant, cancellationToken);
        await _repository.AddBranchAsync(branch, cancellationToken);
        await _repository.AddUserAsync(owner, cancellationToken);

        var starterPlan = await _repository.GetPlanByCodeAsync("starter", cancellationToken);
        if (starterPlan is not null)
        {
            var subscription = new Subscription(
                tenant.Id,
                starterPlan.Id,
                SubscriptionStatus.Trialing,
                DateTime.UtcNow,
                DateTime.UtcNow.AddDays(14));
            await _repository.AddSubscriptionAsync(subscription, cancellationToken);
        }

        return await IssueTokensAsync(owner, cancellationToken);
    }

    public async Task<AuthResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await _repository.GetUserByEmailAsync(normalizedEmail, cancellationToken);

        if (user is null || !user.IsActive || !_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            throw new DomainException("Invalid email or password.");
        }

        user.RecordLogin();
        return await IssueTokensAsync(user, cancellationToken);
    }

    public async Task<AuthResponse> RefreshAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            throw new DomainException("Refresh token is required.");
        }

        var tokenHash = _jwtGenerator.HashToken(request.RefreshToken);
        var existingToken = await _repository.GetRefreshTokenByHashAsync(tokenHash, cancellationToken);

        if (existingToken is null || !existingToken.IsActive || existingToken.User is null || !existingToken.User.IsActive)
        {
            throw new DomainException("Refresh token is invalid or expired.");
        }

        var (accessToken, expiresAtUtc) = _jwtGenerator.GenerateAccessToken(existingToken.User);
        var newRawRefreshToken = _jwtGenerator.GenerateRefreshToken();
        var newRefreshHash = _jwtGenerator.HashToken(newRawRefreshToken);

        existingToken.Revoke(newRefreshHash);
        await _repository.AddRefreshTokenAsync(
            new RefreshToken(existingToken.User.Id, newRefreshHash, DateTime.UtcNow.AddDays(RefreshTokenDays)),
            cancellationToken);

        await _repository.SaveChangesAsync(cancellationToken);

        return BuildAuthResponse(accessToken, expiresAtUtc, newRawRefreshToken, existingToken.User);
    }

    private async Task<AuthResponse> IssueTokensAsync(User user, CancellationToken cancellationToken)
    {
        var (accessToken, expiresAtUtc) = _jwtGenerator.GenerateAccessToken(user);
        var rawRefreshToken = _jwtGenerator.GenerateRefreshToken();
        var refreshHash = _jwtGenerator.HashToken(rawRefreshToken);

        await _repository.AddRefreshTokenAsync(
            new RefreshToken(user.Id, refreshHash, DateTime.UtcNow.AddDays(RefreshTokenDays)),
            cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return BuildAuthResponse(accessToken, expiresAtUtc, rawRefreshToken, user);
    }

    private static AuthResponse BuildAuthResponse(
        string accessToken,
        DateTime expiresAtUtc,
        string rawRefreshToken,
        User user)
    {
        return new AuthResponse(
            accessToken,
            expiresAtUtc,
            rawRefreshToken,
            new UserSummaryDto(
                user.Id,
                user.TenantId,
                user.Email,
                user.FirstName,
                user.LastName,
                user.LoginRole()));
    }

    private async Task<string> GenerateUniqueSlugAsync(string name, CancellationToken cancellationToken)
    {
        var baseSlug = Regex.Replace(name.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        if (string.IsNullOrEmpty(baseSlug))
        {
            baseSlug = "restaurant";
        }

        var candidate = baseSlug;
        var suffix = 1;
        while (await _repository.TenantSlugExistsAsync(candidate, cancellationToken))
        {
            suffix++;
            candidate = $"{baseSlug}-{suffix}";
        }

        return candidate;
    }
}
