using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Application.Features.AiAssistant;

public interface IAiSettingsService
{
    Task<AiSettingsDto> GetSettingsAsync(CancellationToken cancellationToken = default);
    Task<AiSettingsDto> UpdateSettingsAsync(UpdateAiSettingsRequest request, CancellationToken cancellationToken = default);
    Task<AiUsageSummaryDto> GetUsageSummaryAsync(CancellationToken cancellationToken = default);
}

public interface IRestaurantKnowledgeService
{
    Task<IReadOnlyList<RestaurantKnowledgeDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<RestaurantKnowledgeDto> CreateAsync(UpsertRestaurantKnowledgeRequest request, CancellationToken cancellationToken = default);
    Task<RestaurantKnowledgeDto> UpdateAsync(Guid id, UpsertRestaurantKnowledgeRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class AiSettingsService : IAiSettingsService
{
    private readonly IIdentityRepository _identityRepository;
    private readonly IAiUsageLogRepository _usageLogRepository;
    private readonly ITenantContext _tenantContext;
    private readonly IMenuKnowledgeProvider _knowledgeProvider;

    public AiSettingsService(
        IIdentityRepository identityRepository,
        IAiUsageLogRepository usageLogRepository,
        ITenantContext tenantContext,
        IMenuKnowledgeProvider knowledgeProvider)
    {
        _identityRepository = identityRepository;
        _usageLogRepository = usageLogRepository;
        _tenantContext = tenantContext;
        _knowledgeProvider = knowledgeProvider;
    }

    public async Task<AiSettingsDto> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        var restaurant = await RequireRestaurantAsync(cancellationToken);
        return new AiSettingsDto(restaurant.AiAssistantEnabled, restaurant.AiGreeting, restaurant.DailyAiMessageLimit);
    }

    public async Task<AiSettingsDto> UpdateSettingsAsync(
        UpdateAiSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        var restaurant = await RequireRestaurantAsync(cancellationToken);
        restaurant.UpdateAiSettings(request.AiAssistantEnabled, request.AiGreeting, request.DailyAiMessageLimit);
        await _identityRepository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider.InvalidateTenant(restaurant.TenantId);

        return new AiSettingsDto(restaurant.AiAssistantEnabled, restaurant.AiGreeting, restaurant.DailyAiMessageLimit);
    }

    public async Task<AiUsageSummaryDto> GetUsageSummaryAsync(CancellationToken cancellationToken = default)
    {
        var restaurant = await RequireRestaurantAsync(cancellationToken);
        return await _usageLogRepository.GetSummaryAsync(DateTime.UtcNow.Date, restaurant.DailyAiMessageLimit, cancellationToken);
    }

    private async Task<Restaurant> RequireRestaurantAsync(CancellationToken cancellationToken)
    {
        if (!_tenantContext.TenantId.HasValue)
            throw new TenantAccessException("Active tenant context is required.");

        return await _identityRepository.GetCurrentRestaurantAsync(cancellationToken)
               ?? throw new NotFoundException("Restaurant profile not found for current tenant.");
    }
}

public sealed class RestaurantKnowledgeService : IRestaurantKnowledgeService
{
    private readonly IRestaurantKnowledgeRepository _repository;
    private readonly IIdentityRepository _identityRepository;
    private readonly ITenantContext _tenantContext;
    private readonly IMenuKnowledgeProvider _knowledgeProvider;

    public RestaurantKnowledgeService(
        IRestaurantKnowledgeRepository repository,
        IIdentityRepository identityRepository,
        ITenantContext tenantContext,
        IMenuKnowledgeProvider knowledgeProvider)
    {
        _repository = repository;
        _identityRepository = identityRepository;
        _tenantContext = tenantContext;
        _knowledgeProvider = knowledgeProvider;
    }

    public async Task<IReadOnlyList<RestaurantKnowledgeDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        RequireTenant();
        var notes = await _repository.ListAsync(cancellationToken);
        return notes.Select(MapDto).ToList();
    }

    public async Task<RestaurantKnowledgeDto> CreateAsync(
        UpsertRestaurantKnowledgeRequest request,
        CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        Validate(request);

        var restaurant = await _identityRepository.GetCurrentRestaurantAsync(cancellationToken)
                         ?? throw new NotFoundException("Restaurant profile not found.");

        var note = new RestaurantKnowledge(tenantId, restaurant.Id, request.Title, request.Content, request.IsActive);
        await _repository.AddAsync(note, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider.InvalidateTenant(tenantId);

        return MapDto(note);
    }

    public async Task<RestaurantKnowledgeDto> UpdateAsync(
        Guid id,
        UpsertRestaurantKnowledgeRequest request,
        CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        Validate(request);

        var note = await _repository.GetByIdAsync(id, cancellationToken)
                   ?? throw new NotFoundException("Knowledge note not found.");

        note.Update(request.Title, request.Content, request.IsActive);
        await _repository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider.InvalidateTenant(tenantId);

        return MapDto(note);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenantId = RequireTenant();
        var note = await _repository.GetByIdAsync(id, cancellationToken)
                   ?? throw new NotFoundException("Knowledge note not found.");

        _repository.Remove(note);
        await _repository.SaveChangesAsync(cancellationToken);
        _knowledgeProvider.InvalidateTenant(tenantId);
    }

    private Guid RequireTenant()
    {
        if (!_tenantContext.TenantId.HasValue)
            throw new TenantAccessException("Active tenant context is required.");
        return _tenantContext.TenantId.Value;
    }

    private static void Validate(UpsertRestaurantKnowledgeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 150)
            throw new DomainException("Knowledge title is required and must be 150 characters or fewer.");
        if (string.IsNullOrWhiteSpace(request.Content) || request.Content.Trim().Length > 1500)
            throw new DomainException("Knowledge content is required and must be 1500 characters or fewer.");
    }

    private static RestaurantKnowledgeDto MapDto(RestaurantKnowledge n) =>
        new(n.Id, n.Title, n.Content, n.IsActive, n.CreatedAtUtc, n.UpdatedAtUtc);
}
