using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Infrastructure.Persistence.Configurations;

public sealed class RestaurantKnowledgeConfiguration : IEntityTypeConfiguration<RestaurantKnowledge>
{
    public void Configure(EntityTypeBuilder<RestaurantKnowledge> builder)
    {
        builder.ToTable("restaurant_knowledge");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Title).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Content).HasMaxLength(1500).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.RestaurantId, x.IsActive });

        builder.HasOne(x => x.Restaurant)
            .WithMany()
            .HasForeignKey(x => x.RestaurantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
