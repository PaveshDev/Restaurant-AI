using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Infrastructure.Persistence.Configurations;

public sealed class MenuAvailabilityConfiguration : IEntityTypeConfiguration<MenuAvailability>
{
    public void Configure(EntityTypeBuilder<MenuAvailability> builder)
    {
        builder.ToTable("menu_availabilities");
        builder.HasKey(x => x.Id);

        builder.HasIndex(x => new { x.TenantId, x.MenuItemId, x.RestaurantBranchId });

        builder.HasOne(x => x.MenuItem)
            .WithMany(i => i.Availabilities)
            .HasForeignKey(x => x.MenuItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Branch)
            .WithMany()
            .HasForeignKey(x => x.RestaurantBranchId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
