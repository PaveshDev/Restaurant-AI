using RestaurantAI.Application.Features.Menu;
using RestaurantAI.Application.Features.Orders;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.UnitTests;

public class OrderTests
{
    private static Order Create() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        "Table", null, 1, "USD", null, Guid.NewGuid());

    [Fact]
    public void SnapshotUsesAvailableMenuAndEnforcesLimits()
    {
        var order = Create();
        var id = Guid.NewGuid();
        PublicMenuItemDto dish = new(id, "Soup", null, 4.25m, "USD", null, [], []);
        Assert.Throws<DomainException>(() => OrderService.AddItems(order, [new(id, 1, null)], []));
        Assert.Throws<DomainException>(() => OrderService.AddItems(order, [new(id, 11, null)], [dish]));
        Assert.Throws<DomainException>(() => OrderService.AddItems(order, [new(id, 1, new string('a', 501))], [dish]));
        OrderService.AddItems(order, [new(id, 3, "Hot")], [dish]);
        Assert.Equal(12.75m, order.Total);
        Assert.Equal("Soup", order.Items.Single().Name);
        Assert.Throws<DomainException>(() => OrderService.AddItems(order, [], [dish]));
    }

    [Fact]
    public void ReviewUrlRestrictsSchemeAndHost()
    {
        Assert.Throws<DomainException>(() => Restaurant.ReviewLink("http://google.com/maps"));
        Assert.Throws<DomainException>(() => Restaurant.ReviewLink("https://google.com.example.org/"));
        Assert.Equal("https://g.page/r/example/review", Restaurant.ReviewLink("https://g.page/r/example/review"));
    }

    [Fact]
    public void CancellationChecksRoleAndReason()
    {
        var order = Create();
        var staff = Guid.NewGuid();
        Assert.Throws<DomainException>(() => order.Change(OrderStatus.Ready, staff));
        order.Change(OrderStatus.Accepted, staff);
        Assert.Throws<DomainException>(() => order.Change(OrderStatus.Cancelled, null));
        Assert.Throws<DomainException>(() => order.Change(OrderStatus.Cancelled, staff));
        order.Change(OrderStatus.Cancelled, staff, "Sold out");
        Assert.Throws<DomainException>(() => order.Change(OrderStatus.Preparing, staff));
        var fresh = Create();
        fresh.Change(OrderStatus.Cancelled, null);
        Assert.Equal(OrderStatus.Cancelled, fresh.Status);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void ServedOrdersAllowOneRatingAndTheSameInvitationForEveryone(int rating)
    {
        var order = Create();
        Assert.Throws<DomainException>(() => order.Rate(5, null));
        Assert.Throws<DomainException>(() => order.Invite(false));
        foreach (var next in new[] { OrderStatus.Accepted, OrderStatus.Preparing, OrderStatus.Ready, OrderStatus.Served })
            order.Change(next, Guid.NewGuid());
        Assert.Throws<DomainException>(() => order.Rate(0, null));
        Assert.Throws<DomainException>(() => order.Rate(6, null));
        order.Rate(rating, null);
        Assert.Throws<ConflictException>(() => order.Rate(4, null));
        order.Invite(false);
        var shown = order.Invitation!.ShownAtUtc;
        order.Invite(true);
        Assert.Equal(shown, order.Invitation.ShownAtUtc);
        Assert.NotNull(order.Invitation.ClickedAtUtc);
        order.Change(OrderStatus.Completed, Guid.NewGuid());
        Assert.Throws<DomainException>(() => order.Change(OrderStatus.Cancelled, Guid.NewGuid(), "Late"));
    }
}
