using System.Security.Cryptography;
using System.Text.Json.Serialization;
using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Domain.Entities;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OrderStatus { Placed, Accepted, Preparing, Ready, Served, Completed, Cancelled }

public enum PaymentStatus { Unpaid, Paid }

public sealed class Order : TenantBaseEntity
{
    private Order() { }
    public Guid RestaurantId { get; private set; }
    public Guid BranchId { get; private set; }
    public Guid TableId { get; private set; }
    public Guid? SeatingId { get; set; }
    public Guid? EnteredBy { get; set; }
    public Guid? LinkedBy { get; set; }
    public Guid? CollectedBy { get; set; }
    public DateTime? AcknowledgedUtc { get; set; }
    public DateTime? RefundedUtc { get; set; }
    public Guid? CustomerId { get; private set; }
    public string TableLabel { get; private set; } = "";
    public int OrderNumber { get; private set; }
    public DateOnly OrderDay { get; private set; }
    public string TrackingToken { get; private set; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public Guid RequestId { get; private set; }
    public string? Instructions { get; private set; }
    public string Currency { get; private set; } = "";
    public decimal Subtotal { get; private set; }
    public decimal Total { get; private set; }
    public PaymentStatus PaymentStatus { get; private set; } = PaymentStatus.Unpaid;
    public OrderStatus Status { get; private set; }
    public List<OrderItem> Items { get; } = [];
    public List<OrderStatusHistory> History { get; } = [];
    public CustomerFeedback? Feedback { get; private set; }
    public ReviewInvitation? Invitation { get; private set; }

    public Order(Guid tenant, Guid restaurant, Guid branch, Guid table, string label, Guid? customer,
        int number, string currency, string? instructions, Guid requestId)
    {
        SetTenant(tenant);
        RestaurantId = restaurant;
        BranchId = branch;
        TableId = table;
        CustomerId = customer;
        TableLabel = label;
        OrderNumber = number;
        OrderDay = DateOnly.FromDateTime(CreatedAtUtc);
        Currency = currency;
        Instructions = CheckNote(instructions);
        RequestId = requestId;
        History.Add(new(this, null, null, null));
    }

    internal static string? CheckNote(string? text)
    {
        if (text?.Length > 500) throw new DomainException("Notes must be at most 500 characters.");
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    public DateTime? PaidUtc { get; private set; }
    public void Attach(Guid customer)
    {
        if (PaidUtc != null || CustomerId != null || Status == OrderStatus.Cancelled)
            throw new DomainException("Only unpaid anonymous orders can be linked.");
        CustomerId = customer;
    }
    public void Pay(DateTime now)
    {
        if (Status == OrderStatus.Cancelled) throw new DomainException("Order cancelled.");
        PaymentStatus = PaymentStatus.Paid;
        PaidUtc ??= now;
    }

    public void Add(Guid id, string name, string currency, decimal price, int quantity, string? notes)
    {
        if (quantity is < 1 or > 10 || Items.Sum(i => i.Quantity) + quantity > 30 ||
            Items.Any(i => i.MenuItemId == id) || currency != Currency || price < 0)
            throw new DomainException("Check item quantities, duplicate lines and currency.");
        Items.Add(new(this, id, name, price, quantity, CheckNote(notes)));
        Subtotal += price * quantity;
        Total = Subtotal;
    }

    public void Change(OrderStatus next, Guid? staff, string? reason = null)
    {
        if (next == OrderStatus.Cancelled && PaidUtc != null)
            throw new DomainException("Paid orders cannot be cancelled.");
        if (staff is null && (Status != OrderStatus.Placed || next != OrderStatus.Cancelled))
            throw new DomainException("Only a newly placed order can be cancelled by a diner.");
        reason = CheckNote(reason);
        if (next == OrderStatus.Cancelled && staff.HasValue && reason == null)
            throw new DomainException("Enter a cancellation reason.");
        var valid = next == OrderStatus.Cancelled
            ? Status is OrderStatus.Placed or OrderStatus.Accepted or OrderStatus.Preparing or OrderStatus.Ready
            : (Status, next) is (OrderStatus.Placed, OrderStatus.Accepted)
                or (OrderStatus.Accepted, OrderStatus.Preparing) or (OrderStatus.Preparing, OrderStatus.Ready)
                or (OrderStatus.Ready, OrderStatus.Served) or (OrderStatus.Served, OrderStatus.Completed);
        if (!valid) throw new DomainException("Invalid order transition.");
        var previous = Status;
        Status = next;
        MarkUpdated();
        History.Add(new(this, previous, staff, reason));
    }

    public void Rate(int rating, string? comment)
    {
        RequireServed();
        if (Feedback != null) throw new ConflictException("Feedback already submitted.");
        if (rating is < 1 or > 5) throw new DomainException("Choose a rating from 1 to 5.");
        Feedback = new(this, rating, CheckNote(comment));
    }

    public void Invite(bool click)
    {
        RequireServed();
        Invitation ??= new(this);
        if (click) Invitation.Click();
    }

    private void RequireServed()
    {
        if (Status is not (OrderStatus.Served or OrderStatus.Completed))
            throw new DomainException("Feedback opens once the order is served.");
    }
}

public sealed class OrderItem : TenantBaseEntity
{
    private OrderItem() { }
    public Guid OrderId { get; private set; }
    public Guid MenuItemId { get; private set; }
    public string Name { get; private set; } = "";
    public decimal UnitPrice { get; private set; }
    public int Quantity { get; private set; }
    public string? Notes { get; private set; }
    internal OrderItem(Order order, Guid item, string name, decimal price, int quantity, string? notes)
    {
        SetTenant(order.TenantId);
        OrderId = order.Id;
        MenuItemId = item;
        Name = name;
        UnitPrice = price;
        Quantity = quantity;
        Notes = notes;
    }
}

public sealed class OrderStatusHistory : TenantBaseEntity
{
    private OrderStatusHistory() { }
    public Guid OrderId { get; private set; }
    public OrderStatus? From { get; private set; }
    public OrderStatus To { get; private set; }
    public Guid? StaffId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public string? Reason { get; private set; }
    internal OrderStatusHistory(Order order, OrderStatus? previous, Guid? staff, string? reason)
    {
        SetTenant(order.TenantId);
        OrderId = order.Id;
        From = previous;
        To = order.Status;
        StaffId = staff;
        CustomerId = staff == null ? order.CustomerId : null;
        Reason = reason;
    }
}

public sealed class CustomerFeedback : TenantBaseEntity
{
    private CustomerFeedback() { }
    public Guid OrderId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public int Rating { get; private set; }
    public string? Comment { get; private set; }
    internal CustomerFeedback(Order order, int rating, string? comment)
    {
        SetTenant(order.TenantId);
        OrderId = order.Id;
        CustomerId = order.CustomerId;
        Rating = rating;
        Comment = comment;
    }
}

public sealed class ReviewInvitation : TenantBaseEntity
{
    private ReviewInvitation() { }
    public Guid OrderId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public string Token { get; private set; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public DateTime ShownAtUtc { get; private set; } = DateTime.UtcNow;
    public DateTime? ClickedAtUtc { get; private set; }
    internal ReviewInvitation(Order order)
    {
        SetTenant(order.TenantId);
        OrderId = order.Id;
        CustomerId = order.CustomerId;
    }
    internal void Click() => ClickedAtUtc ??= DateTime.UtcNow;
}
