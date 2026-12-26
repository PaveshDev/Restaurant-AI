using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Infrastructure.Persistence.Configurations;

public sealed class CustomerVisitConfiguration : IEntityTypeConfiguration<CustomerVisit>
{
    public void Configure(EntityTypeBuilder<CustomerVisit> builder)
    {
        builder.ToTable("customer_visits");
        builder.HasKey(x => x.Id);

        builder.HasIndex(x => new { x.TenantId, x.CustomerId, x.VisitedAtUtc });

        builder.HasOne(x => x.Customer)
            .WithMany(c => c.Visits)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Branch)
            .WithMany()
            .HasForeignKey(x => x.RestaurantBranchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Table)
            .WithMany()
            .HasForeignKey(x => x.RestaurantTableId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
