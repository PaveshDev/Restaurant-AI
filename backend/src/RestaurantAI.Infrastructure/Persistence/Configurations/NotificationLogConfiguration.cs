using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Infrastructure.Persistence.Configurations;

public sealed class NotificationLogConfiguration : IEntityTypeConfiguration<NotificationLog>
{
    public void Configure(EntityTypeBuilder<NotificationLog> builder)
    {
        builder.ToTable("notification_logs");
        builder.HasIndex(n => new { n.TenantId, n.CustomerId, n.Kind, n.Occurrence, n.Channel }).IsUnique();
        builder.HasIndex(n => n.UnsubscribeToken).IsUnique();
        builder.Property(n => n.State).IsConcurrencyToken().HasConversion<string>();
        builder.Property(n => n.Kind).HasConversion<string>();
        builder.Property(n => n.Channel).HasConversion<string>();
        builder.HasOne<Customer>().WithMany().HasForeignKey(n => n.CustomerId);
    }
}
