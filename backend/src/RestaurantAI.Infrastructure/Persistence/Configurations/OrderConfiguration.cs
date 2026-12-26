using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Infrastructure.Persistence.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>, IEntityTypeConfiguration<OrderItem>,
    IEntityTypeConfiguration<OrderStatusHistory>, IEntityTypeConfiguration<CustomerFeedback>, IEntityTypeConfiguration<ReviewInvitation>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.HasIndex(o => new { o.TenantId, o.OrderDay, o.OrderNumber }).IsUnique();
        b.HasIndex(o => new { o.TenantId, o.TableId, o.RequestId }).IsUnique();
        b.HasIndex(o => o.TrackingToken).IsUnique();
        b.HasIndex(o => new { o.TenantId, o.Status, o.CreatedAtUtc });
        b.Property(o => o.Status).IsConcurrencyToken();
        b.Property(o => o.Subtotal).HasPrecision(18, 2);
        b.Property(o => o.Total).HasPrecision(18, 2);
        b.HasMany(o => o.Items).WithOne().HasForeignKey(i => i.OrderId);
        b.HasMany(o => o.History).WithOne().HasForeignKey(i => i.OrderId);
        b.HasOne(o => o.Feedback).WithOne().HasForeignKey<CustomerFeedback>(f => f.OrderId);
        b.HasOne(o => o.Invitation).WithOne().HasForeignKey<ReviewInvitation>(i => i.OrderId);
        b.HasOne<RestaurantTable>().WithMany().HasForeignKey(o => o.TableId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<RestaurantBranch>().WithMany().HasForeignKey(o => o.BranchId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Customer>().WithMany().HasForeignKey(o => o.CustomerId).OnDelete(DeleteBehavior.SetNull);
    }
    public void Configure(EntityTypeBuilder<OrderItem> b)
    {
        b.Property(i => i.UnitPrice).HasPrecision(18, 2);
        b.HasIndex(i => i.MenuItemId);
    }
    public void Configure(EntityTypeBuilder<OrderStatusHistory> b) => b.Property(h => h.Id).ValueGeneratedNever();
    public void Configure(EntityTypeBuilder<CustomerFeedback> b)
    {
        b.Property(f => f.Id).ValueGeneratedNever();
        b.HasIndex(f => new { f.TenantId, f.Rating, f.CreatedAtUtc });
    }
    public void Configure(EntityTypeBuilder<ReviewInvitation> b)
    {
        b.Property(i => i.Id).ValueGeneratedNever();
        b.HasIndex(i => i.Token).IsUnique();
    }
}
