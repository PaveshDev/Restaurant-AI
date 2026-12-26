using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

public sealed partial class Restaurant
{
    public int SignupBonus { get; set; }
    public decimal ServicePercent { get; set; }
    public decimal TaxPercent { get; set; }
}

public sealed class Seating : TenantBaseEntity
{
    private Seating() { }
    public Seating(RestaurantTable table, Guid? waiter)
    {
        SetTenant(table.TenantId);
        TableId = table.Id;
        WaiterId = waiter;
    }
    public Guid TableId { get; private set; }
    public Guid? WaiterId { get; set; }
    public DateTime? RequestedUtc { get; set; }
    public string? BillCode { get; set; }
    public DateTime? ClosedUtc { get; set; }
}

public sealed class TillShift : TenantBaseEntity
{
    private TillShift() { }
    public TillShift(Guid tenant, Guid actor, decimal opening)
    {
        SetTenant(tenant);
        OpenedBy = actor;
        Opening = opening;
    }
    public Guid OpenedBy { get; private set; }
    public decimal Opening { get; private set; }
    public decimal? Counted { get; set; }
    public Guid? ClosedBy { get; set; }
    public DateTime? ClosedUtc { get; set; }
}

public sealed class Bill : TenantBaseEntity
{
    private Bill() { }
    public Bill(Seating visit, Guid shift, Guid cashier, decimal cash, decimal card,
        string snapshot, Guid? reward)
    {
        SetTenant(visit.TenantId);
        SeatingId = visit.Id;
        ShiftId = shift;
        Cashier = cashier;
        Cash = cash;
        Card = card;
        Snapshot = snapshot;
        RewardId = reward;
    }
    public Guid SeatingId { get; private set; }
    public Guid ShiftId { get; private set; }
    public Guid Cashier { get; private set; }
    public decimal Cash { get; private set; }
    public decimal Card { get; private set; }
    public string Snapshot { get; private set; } = "";
    public Guid? RewardId { get; private set; }
    public Guid? RefundShiftId { get; set; }
    public Guid? RefundedBy { get; set; }
    public DateTime? RefundedUtc { get; set; }
    public string? RefundReason { get; set; }
}

// Managers explicitly map an offer title to its financial benefit. Never parse promotional prose.
public sealed class Benefit : TenantBaseEntity
{
    private Benefit() { }
    public Benefit(Guid tenant, string title)
    {
        SetTenant(tenant);
        Title = title;
    }
    public string Title { get; private set; } = "";
    public decimal Percent { get; set; }
    public Guid? FreeItem { get; set; }
}

public record Charges(decimal Subtotal, decimal Discount, decimal Service, decimal Tax, decimal Total)
{
    public static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
    public static Charges Calculate(decimal subtotal, decimal discount, decimal service, decimal tax)
    {
        if (discount < 0 || discount > subtotal || service is < 0 or > 100 || tax is < 0 or > 100)
            throw new DomainException("Check discount, tax and service rates.");
        var basis = subtotal - discount;
        var fee = Round(basis * service / 100);
        var taxes = Round(basis * tax / 100);
        return new(subtotal, discount, fee, taxes, basis + fee + taxes);
    }
}
