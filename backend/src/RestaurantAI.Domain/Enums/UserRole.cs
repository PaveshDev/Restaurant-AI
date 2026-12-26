namespace RestaurantAI.Domain.Enums;

/// <summary>
/// Platform-wide and tenant-scoped user roles for Role-Based Access Control (RBAC).
/// </summary>
public enum UserRole
{
    SuperAdmin = 1,
    RestaurantOwner = 2,
    RestaurantManager = 3,
    RestaurantStaff = 4,
    Customer = 5,
    Kitchen = 6,
    Cashier = 7
}
