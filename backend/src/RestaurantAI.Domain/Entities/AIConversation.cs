using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Anonymous or customer-linked AI menu chat session scoped to a tenant and table.
/// </summary>
public sealed class AIConversation : TenantBaseEntity
{
    private readonly List<AIMessage> _messages = [];

    private AIConversation() { }

    public AIConversation(
        Guid tenantId,
        Guid restaurantId,
        Guid restaurantBranchId,
        Guid restaurantTableId,
        DateTime startedAtUtc,
        Guid? customerId = null,
        Guid? customerVisitId = null)
    {
        SetTenant(tenantId);

        if (restaurantId == Guid.Empty)
            throw new DomainException("RestaurantId is required.");
        if (restaurantBranchId == Guid.Empty)
            throw new DomainException("RestaurantBranchId is required.");
        if (restaurantTableId == Guid.Empty)
            throw new DomainException("RestaurantTableId is required.");

        RestaurantId = restaurantId;
        RestaurantBranchId = restaurantBranchId;
        RestaurantTableId = restaurantTableId;
        CustomerId = customerId;
        CustomerVisitId = customerVisitId;
        Status = AIConversationStatus.Active;
        StartedAtUtc = startedAtUtc;
        LastActivityAtUtc = startedAtUtc;
    }

    public Guid RestaurantId { get; private set; }
    public Guid RestaurantBranchId { get; private set; }
    public Guid RestaurantTableId { get; private set; }
    public Guid? CustomerVisitId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public AIConversationStatus Status { get; private set; }
    public DateTime StartedAtUtc { get; private set; }
    public DateTime LastActivityAtUtc { get; private set; }

    public IReadOnlyCollection<AIMessage> Messages => _messages.AsReadOnly();

    public void Touch(DateTime utcNow)
    {
        if (utcNow > LastActivityAtUtc)
        {
            LastActivityAtUtc = utcNow;
            MarkUpdated();
        }
    }

    public void Close()
    {
        Status = AIConversationStatus.Closed;
        MarkUpdated();
    }
}
