namespace RestaurantAI.Domain.Entities;

public readonly record struct VisitDiscount(int ItemPercent, int BillPercent)
{
    public static VisitDiscount ForVisit(int visit) => visit switch
    {
        >= 11 => new(0, 10),
        >= 6 => new(5, 3),
        >= 4 => new(0, 5),
        _ => new(0, 0)
    };

    public decimal PerUnit(decimal price) => Charges.Round(price * ItemPercent / 100);
    public decimal OnBill(decimal afterItems) => Charges.Round(afterItems * BillPercent / 100);
}
