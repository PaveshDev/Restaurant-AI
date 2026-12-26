using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Infrastructure.Persistence.Configurations;

public sealed class MenuIngredientConfiguration : IEntityTypeConfiguration<MenuIngredient>
{
    public void Configure(EntityTypeBuilder<MenuIngredient> builder)
    {
        builder.ToTable("menu_ingredients");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.MenuItemId });

        builder.HasOne(x => x.MenuItem)
            .WithMany(i => i.Ingredients)
            .HasForeignKey(x => x.MenuItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
