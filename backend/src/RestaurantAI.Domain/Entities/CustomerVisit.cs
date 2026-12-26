using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Records a customer's table scan/submission visit at a restaurant branch.
/// </summary>
public sealed class CustomerVisit : TenantBaseEntity
{
    private CustomerVisit() { }

    public CustomerVisit(
        Guid tenantId,
        Guid customerId,
        Guid restaurantBranchId,
        Guid? restaurantTableId,
        DateTime visitedAtUtc)
    {
        SetTenant(tenantId);

        if (customerId == Guid.Empty)
            throw new DomainException("CustomerId is required.");
        if (restaurantBranchId == Guid.Empty)
            throw new DomainException("RestaurantBranchId is required.");

        PairCode = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(4));
        CustomerId = customerId;
        RestaurantBranchId = restaurantBranchId;
        RestaurantTableId = restaurantTableId;
        VisitedAtUtc = visitedAtUtc;
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public string? PairCode { get; private set; }
    public Guid? PairedOrder { get; set; }
    public DateTime? CodeRenewedUtc { get; private set; }
    public void Renew(DateTime now)
    {
        PairCode = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(4));
        PairedOrder = null;
        CodeRenewedUtc = now;
    }
    public Guid CustomerId { get; private set; }
    public Guid RestaurantBranchId { get; private set; }
    public Guid? RestaurantTableId { get; private set; }
    public DateTime VisitedAtUtc { get; private set; }

    public Customer? Customer { get; private set; }
    public RestaurantBranch? Branch { get; private set; }
    public RestaurantTable? Table { get; private set; }
}
