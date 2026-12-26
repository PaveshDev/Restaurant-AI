using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Infrastructure.Persistence.Configurations;

public sealed class CustomerConsentConfiguration : IEntityTypeConfiguration<CustomerConsent>
{
    public void Configure(EntityTypeBuilder<CustomerConsent> builder)
    {
        builder.ToTable("customer_consents");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ConsentTextVersion).HasMaxLength(32).IsRequired();
        builder.Property(x => x.ConsentTextShown).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Source).HasMaxLength(40).IsRequired();
        builder.Property(x => x.IpAddress).HasMaxLength(64);

        builder.HasIndex(x => new { x.TenantId, x.CustomerId, x.ConsentType, x.ConsentedAtUtc });

        builder.HasOne(x => x.Customer)
            .WithMany(c => c.Consents)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
