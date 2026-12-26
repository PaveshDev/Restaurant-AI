using RestaurantAI.Application.Features.Menu;
using RestaurantAI.Application.Features.Rewards;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Application.Features.Customers;

/// <summary>
/// Public anonymous QR scan, pre-menu deal capture, consent logging, and menu query orchestrator.
/// Tenant authority is always resolved server-side from the QR token.
/// </summary>
public sealed class PublicScanService : IPublicScanService
{


    private readonly IQrTenantResolver _qrTenantResolver;
    private readonly ITenantContext _tenantContext;
    private readonly ICustomerRepository _customerRepository;
    private readonly IPhoneNumberNormalizer _phoneNormalizer;
    private readonly IWelcomeRewardService _welcomeRewardService;
    private readonly IMenuService _menuService;
    private readonly IPhoneVerification? _verification;
    private readonly INotificationScheduler _notificationScheduler;

    public PublicScanService(
        IQrTenantResolver qrTenantResolver,
        ITenantContext tenantContext,
        ICustomerRepository customerRepository,
        IPhoneNumberNormalizer phoneNormalizer,
        IWelcomeRewardService welcomeRewardService,
        IMenuService menuService,
        INotificationScheduler notificationScheduler, IPhoneVerification? verification = null)
    {
        _qrTenantResolver = qrTenantResolver;
        _tenantContext = tenantContext;
        _customerRepository = customerRepository;
        _phoneNormalizer = phoneNormalizer;
        _welcomeRewardService = welcomeRewardService;
        _menuService = menuService;
        _verification = verification;
        _notificationScheduler = notificationScheduler;
    }

    public async Task<PublicScanInfoDto> GetScanInfoAsync(string qrToken, CancellationToken cancellationToken = default)
    {
        var table = await ResolveAndScopeTableAsync(qrToken, cancellationToken);

        return new PublicScanInfoDto(
            table.RestaurantName,
            table.RestaurantSlug,
            table.Description,
            table.CuisineType,
            table.LogoUrl,
            table.WelcomeDealTitle,
            table.WelcomeDealValidDays,
            table.TableLabel,
            ConsentTexts.Version,
            ConsentTexts.MarketingSmsText,
            ConsentTexts.MarketingEmailText,
            ConsentTexts.TransactionalText,
            table.AiAssistantEnabled,
            table.AiGreeting, table.RequirePhoneVerification);
    }

    public Task<PublicSignupResponse> SignupAsync(
        string qrToken,
        PublicSignupRequest request,
        string? clientIp,
        CancellationToken cancellationToken = default) =>
        Register(qrToken, request, clientIp, CustomerSource.Qr, cancellationToken);

    public Task<PublicSignupResponse> SignupAtCounterAsync(string qrToken, PublicSignupRequest request,
        string? clientIp, CancellationToken cancellationToken) =>
        Register(qrToken, request, clientIp, CustomerSource.Manual, cancellationToken);

    private async Task<PublicSignupResponse> Register(string qrToken, PublicSignupRequest request,
        string? clientIp, CustomerSource source, CancellationToken cancellationToken)
    {
        var consentSource = source == CustomerSource.Manual ? "Cashier" : "QR";
        var table = await ResolveAndScopeTableAsync(qrToken, cancellationToken);
        var utcNow = DateTime.UtcNow;
        var utcToday = DateOnly.FromDateTime(utcNow);

        var (name, normalizedPhone, normalizedEmail, birthday) =
            PublicSignupValidator.ValidateAndNormalize(request, _phoneNormalizer, utcToday, table.DefaultCountryCode);

        if (table.RequirePhoneVerification && (_verification == null ||
            !await _verification.Verify(table, normalizedPhone, request.VerificationCode, cancellationToken)))
            throw new DomainException("Enter a valid verification code before claiming your offer.");

        if (await _customerRepository.IsRegisteredAsync(normalizedPhone, normalizedEmail, cancellationToken))
            throw new ConflictException("That phone number or email is already registered. Give your registered phone number to the cashier when you pay.");

        var bonus = table.SignupBonus;
        var customer = new Customer(table.TenantId, name, normalizedPhone, normalizedEmail, birthday, source, utcNow);
        await _customerRepository.AddCustomerAsync(customer, cancellationToken);
        if (bonus > 0) _customerRepository.AddSignupCredit(customer, bonus);

        var visit = new CustomerVisit(
            table.TenantId,
            customer.Id,
            table.BranchId,
            table.TableId,
            utcNow);
        await _customerRepository.AddVisitAsync(visit, cancellationToken);

        var consents = new[]
        {
            new CustomerConsent(
                table.TenantId,
                customer.Id,
                ConsentType.MarketingSms,
                request.MarketingSmsOptIn,
                utcNow,
                ConsentTexts.Version,
                ConsentTexts.MarketingSmsText,
                consentSource,
                clientIp),
            new CustomerConsent(
                table.TenantId,
                customer.Id,
                ConsentType.MarketingEmail,
                request.MarketingEmailOptIn,
                utcNow,
                ConsentTexts.Version,
                ConsentTexts.MarketingEmailText,
                consentSource,
                clientIp),
            new CustomerConsent(
                table.TenantId,
                customer.Id,
                ConsentType.TransactionalMessages,
                true,
                utcNow,
                ConsentTexts.Version,
                ConsentTexts.TransactionalText,
                consentSource,
                clientIp)
        };
        await _customerRepository.AddConsentsAsync(consents, cancellationToken);
        await _customerRepository.SaveChangesAsync(cancellationToken);

        var reward = await _welcomeRewardService.IssueOrGetWelcomeOfferAsync(
            table.TenantId,
            customer.Id,
            table.RestaurantSlug,
            table.WelcomeDealTitle,
            table.WelcomeDealValidDays,
            utcNow,
            cancellationToken);

        if (reward.NewlyIssued)
        {
            await _notificationScheduler.ScheduleWelcomeOfferAsync(
                table.TenantId,
                customer.Id,
                reward.RewardId,
                cancellationToken);
        }

        var message = reward.NewlyIssued
            ? "Your welcome offer code is ready!"
            : "You have already claimed a welcome offer with this phone number. Here is your existing reward code.";

        return new PublicSignupResponse(
            reward.NewlyIssued,
            !reward.NewlyIssued,
            message,
            reward.Code,
            reward.Title,
            reward.IssuedAtUtc,
            reward.ExpiresAtUtc,
            reward.Status) { VisitId = visit.Id, PairCode = visit.PairCode, SignupPoints = bonus };
    }

    public async Task<PublicMenuDto> GetPublicMenuAsync(string qrToken, CancellationToken cancellationToken = default)
    {
        var table = await ResolveAndScopeTableAsync(qrToken, cancellationToken);
        return await _menuService.GetPublicMenuAsync(table, cancellationToken);
    }

    private async Task<QrResolvedTable> ResolveAndScopeTableAsync(string qrToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(qrToken))
            throw new NotFoundException("QR code is invalid or inactive.");

        var resolved = await _qrTenantResolver.ResolveByTokenAsync(qrToken.Trim(), cancellationToken)
                       ?? throw new NotFoundException("QR code is invalid or inactive.");

        _tenantContext.SetTenant(resolved.TenantId, resolved.RestaurantId);
        return resolved;
    }
}
