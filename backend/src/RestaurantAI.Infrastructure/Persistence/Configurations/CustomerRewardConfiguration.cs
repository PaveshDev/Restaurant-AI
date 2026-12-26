using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Infrastructure.Persistence.Configurations;

public sealed class CustomerRewardConfiguration : IEntityTypeConfiguration<CustomerReward>
{
    public void Configure(EntityTypeBuilder<CustomerReward> builder)
    {
        builder.ToTable("customer_rewards");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.CustomerId, x.RewardType });

        builder.HasOne(x => x.Customer)
            .WithMany(c => c.Rewards)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
