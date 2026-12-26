using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

/// <summary>
/// Optional day-of-week and time-of-day availability window for a menu item.
/// </summary>
public sealed class MenuAvailability : TenantBaseEntity
{
    private MenuAvailability() { }

    public MenuAvailability(
        Guid tenantId,
        Guid menuItemId,
        DayOfWeek dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime,
        bool isAvailable = true,
        Guid? restaurantBranchId = null)
    {
        SetTenant(tenantId);

        if (menuItemId == Guid.Empty)
            throw new DomainException("MenuItemId is required.");
        if (endTime <= startTime)
            throw new DomainException("End time must be after start time.");

        MenuItemId = menuItemId;
        DayOfWeek = dayOfWeek;
        StartTime = startTime;
        EndTime = endTime;
        IsAvailable = isAvailable;
        RestaurantBranchId = restaurantBranchId;
    }

    public Guid MenuItemId { get; private set; }
    public Guid? RestaurantBranchId { get; private set; }
    public DayOfWeek DayOfWeek { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public bool IsAvailable { get; private set; }

    public MenuItem? MenuItem { get; private set; }
    public RestaurantBranch? Branch { get; private set; }

    public void Update(DayOfWeek dayOfWeek, TimeOnly startTime, TimeOnly endTime, bool isAvailable, Guid? restaurantBranchId)
    {
        if (endTime <= startTime)
            throw new DomainException("End time must be after start time.");

        DayOfWeek = dayOfWeek;
        StartTime = startTime;
        EndTime = endTime;
        IsAvailable = isAvailable;
        RestaurantBranchId = restaurantBranchId;
        MarkUpdated();
    }
}
