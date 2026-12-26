using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Infrastructure.Persistence.Configurations;

public sealed class AIUsageLogConfiguration : IEntityTypeConfiguration<AIUsageLog>
{
    public void Configure(EntityTypeBuilder<AIUsageLog> builder)
    {
        builder.ToTable("ai_usage_logs");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ModelName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ErrorCategory).HasMaxLength(100);

        builder.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
    }
}
