using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.UnitTests;

public sealed class TenantEntityTests
{
    [Fact]
    public void Restaurant_DefaultsToFourteenDayWelcomeDealAndSevenDayReminders()
    {
        var tenantId = Guid.NewGuid();
        var restaurant = new Restaurant(tenantId, "Bella Vista", "bella-vista", "Italian");

        Assert.Equal(tenantId, restaurant.TenantId);
        Assert.Equal("Free Appetizer on Your Next Visit", restaurant.WelcomeDealTitle);
        Assert.Equal(14, restaurant.WelcomeDealValidDays);
        Assert.Equal(7, restaurant.BirthdayLeadDays);
        Assert.Equal(7, restaurant.RewardReminderDaysBeforeExpiry);
        Assert.True(restaurant.IsActive);
    }

    [Fact]
    public void NonSuperAdminUser_WithoutTenant_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() =>
            new User(null, "owner@bistro.com", "hash", "Alex", "Rivera", UserRole.RestaurantOwner));
    }

    [Fact]
    public void SuperAdminUser_HasNullTenantId()
    {
        var admin = new User(Guid.NewGuid(), "admin@restaurantai.io", "hash", "SaaS", "Admin", UserRole.SuperAdmin);

        Assert.Null(admin.TenantId);
    }
}
