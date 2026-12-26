using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RestaurantAI.Domain.Entities;

namespace RestaurantAI.Infrastructure.Persistence.Configurations;

public sealed class RestaurantConfiguration : IEntityTypeConfiguration<Restaurant>
{
    public void Configure(EntityTypeBuilder<Restaurant> builder)
    {
        builder.ToTable("restaurants");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.CuisineType).HasMaxLength(120);
        builder.Property(x => x.LogoUrl).HasMaxLength(512);
        builder.Property(x => x.GoogleReviewUrl).HasMaxLength(512);
        builder.Property(x => x.Currency).HasMaxLength(3).HasDefaultValue("LKR").IsRequired();
        builder.Property(x => x.DefaultCountryCode).HasMaxLength(8).HasDefaultValue("LK").IsRequired();
        builder.Property(x => x.AiAssistantEnabled).HasDefaultValue(true).IsRequired();
        builder.Property(x => x.AiGreeting).HasMaxLength(300);
        builder.Property(x => x.DailyAiMessageLimit).HasDefaultValue(200).IsRequired();
        builder.Property(x => x.WelcomeDealTitle).HasMaxLength(200).IsRequired();

        builder.Property(x => x.TimeZoneId).HasDefaultValue("UTC");
        builder.Property(x => x.WelcomeEnabled).HasDefaultValue(true);
        builder.Property(x => x.ReviewEnabled).HasDefaultValue(true);
        builder.Property(x => x.ReminderEnabled).HasDefaultValue(true);
        builder.Property(x => x.BirthdayEnabled).HasDefaultValue(true);
        builder.Property(x => x.SendHour).HasDefaultValue(10);
        builder.Property(x => x.QuietStart).HasDefaultValue(21);
        builder.Property(x => x.QuietEnd).HasDefaultValue(8);
        builder.Property(x => x.ReviewDelayMinutes).HasDefaultValue(30);
        builder.Property(x => x.WeeklyCap).HasDefaultValue(6);
        builder.Property(x => x.BirthdayRewardTitle).HasDefaultValue("Birthday treat");
        builder.Property(x => x.BirthdayRewardValidDays).HasDefaultValue(14);
        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => new { x.TenantId, x.Slug }).IsUnique();

        builder.HasOne(x => x.Tenant)
            .WithMany(t => t.Restaurants)
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
