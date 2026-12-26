using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Infrastructure.Persistence.Configurations;

public sealed class MenuAllergenConfiguration : IEntityTypeConfiguration<MenuAllergen>
{
    public void Configure(EntityTypeBuilder<MenuAllergen> builder)
    {
        builder.ToTable("menu_allergens");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Notes).HasMaxLength(250);

        builder.HasIndex(x => new { x.TenantId, x.MenuItemId, x.Allergen }).IsUnique();

        builder.HasOne(x => x.MenuItem)
            .WithMany(i => i.Allergens)
            .HasForeignKey(x => x.MenuItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
