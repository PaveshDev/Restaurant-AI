using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Common;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.Infrastructure.Persistence.Context;

/// <summary>
/// Primary PostgreSQL/Neon EF Core DbContext enforcing multi-tenant isolation via global query filters
/// and SaveChanges tenant validation.
/// </summary>
public class ApplicationDbContext : DbContext, IApplicationDbContext
{
    private readonly ITenantContext _tenantContext;
    public string? WaiterArea { get; set; }

    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options,
        ITenantContext tenantContext)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<RestaurantBranch> RestaurantBranches => Set<RestaurantBranch>();
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<RestaurantTable> RestaurantTables => Set<RestaurantTable>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerConsent> CustomerConsents => Set<CustomerConsent>();
    public DbSet<CustomerVisit> CustomerVisits => Set<CustomerVisit>();
    public DbSet<CustomerReward> CustomerRewards => Set<CustomerReward>();
    public DbSet<MenuCategory> MenuCategories => Set<MenuCategory>();
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<MenuIngredient> MenuIngredients => Set<MenuIngredient>();
    public DbSet<MenuAllergen> MenuAllergens => Set<MenuAllergen>();
    public DbSet<MenuAvailability> MenuAvailabilities => Set<MenuAvailability>();

    public DbSet<AIConversation> AIConversations => Set<AIConversation>();
    public DbSet<AIMessage> AIMessages => Set<AIMessage>();
    public DbSet<AIUsageLog> AIUsageLogs => Set<AIUsageLog>();
    public DbSet<RestaurantKnowledge> RestaurantKnowledges => Set<RestaurantKnowledge>();

    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationTemplate> NotificationTemplates => Set<NotificationTemplate>();
    public DbSet<PhoneChallenge> PhoneChallenges => Set<PhoneChallenge>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistory => Set<OrderStatusHistory>();
    public DbSet<CustomerFeedback> CustomerFeedback => Set<CustomerFeedback>();
    public DbSet<ReviewInvitation> ReviewInvitations => Set<ReviewInvitation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
        modelBuilder.Entity<Notification>().HasIndex(n => new { n.TenantId, n.IdempotencyKey }).IsUnique();
        modelBuilder.Entity<Notification>().HasIndex(n => new { n.TenantId, n.Finished, n.ScheduledUtc });
        modelBuilder.Entity<NotificationTemplate>().HasIndex(n => new { n.TenantId, n.RestaurantId, n.Channel, n.Kind }).IsUnique();
        modelBuilder.Entity<PhoneChallenge>().HasIndex(n => new { n.TenantId, n.PhoneHash, n.CreatedAtUtc });
        modelBuilder.Entity<PhoneChallenge>().Property(n => n.Attempts).IsConcurrencyToken();
        modelBuilder.Entity<CustomerReward>().HasIndex(n => new { n.TenantId, n.CustomerId, n.BirthdayYear }).IsUnique();
        modelBuilder.Entity<NotificationLog>().HasIndex(n => n.NotificationId).IsUnique();
        modelBuilder.Entity<NotificationLog>().HasIndex(n => n.ProviderMessageId);
        modelBuilder.Entity<SubscriptionPlan>().Property(p => p.MonthlyEmailLimit).HasDefaultValue(5000);
        modelBuilder.Entity<Order>().Property(x => x.PaidUtc).IsConcurrencyToken();
        modelBuilder.Entity<Order>().HasIndex(x => new { x.TenantId, x.PaidUtc });
        modelBuilder.Entity<CustomerReward>().Property(x => x.Status).IsConcurrencyToken();
        modelBuilder.Entity<CustomerReward>().HasIndex(x => new { x.TenantId, x.IssuedAtUtc });
        modelBuilder.Entity<Customer>().HasIndex(x => new { x.TenantId, x.FirstSeenAtUtc });
        modelBuilder.Entity<LoyaltyAccount>().HasIndex(x => new { x.TenantId, x.CustomerId }).IsUnique();
        modelBuilder.Entity<LoyaltyAccount>().HasIndex(x => x.Wallet).IsUnique();
        modelBuilder.Entity<LoyaltyAccount>().HasIndex(x => x.ReferralToken).IsUnique();
        modelBuilder.Entity<LoyaltyAccount>().Property(x => x.Balance).IsConcurrencyToken();
        modelBuilder.Entity<LoyaltyAccount>().ToTable(t => t.HasCheckConstraint("NonNegativeBalance", "\"Balance\" >= 0"));
        modelBuilder.Entity<LoyaltyTransaction>().HasIndex(x => new { x.TenantId, x.Kind, x.Reference }).IsUnique();
        modelBuilder.Entity<LoyaltyTransaction>().HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
        modelBuilder.Entity<LoyaltyReward>().HasIndex(x => x.TenantId);
        modelBuilder.Entity<RewardRedemption>().HasIndex(x => new { x.TenantId, x.RewardId, x.IsVoid }).IsUnique();
        modelBuilder.Entity<RewardRedemption>().HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
        modelBuilder.Entity<Referral>().HasIndex(x => new { x.TenantId, x.FriendId }).IsUnique();
        modelBuilder.Entity<Referral>().HasIndex(x => new { x.TenantId, x.ReferrerId, x.CreatedAtUtc });
        modelBuilder.Entity<ReferralReward>().HasIndex(x => new { x.ReferralId, x.CustomerId }).IsUnique();
        modelBuilder.Entity<AccessLink>().HasIndex(x => x.Digest).IsUnique();
        modelBuilder.Entity<AccessLink>().Property(x => x.Used).IsConcurrencyToken();
        modelBuilder.Entity<AdminAction>();
        modelBuilder.Entity<Seating>().HasIndex(x => new { x.TenantId, x.BillCode })
            .IsUnique().HasFilter("\"ClosedUtc\" IS NULL AND \"BillCode\" IS NOT NULL");
        modelBuilder.Entity<Seating>().HasIndex(x => new { x.TenantId, x.TableId }).IsUnique().HasFilter("\"ClosedUtc\" IS NULL");
        modelBuilder.Entity<TillShift>().HasIndex(x => x.TenantId).IsUnique().HasFilter("\"ClosedUtc\" IS NULL");
        modelBuilder.Entity<Bill>().HasIndex(x => new { x.TenantId, x.SeatingId }).IsUnique();
        modelBuilder.Entity<Benefit>().HasIndex(x => new { x.TenantId, x.Title }).IsUnique();
        modelBuilder.Entity<Order>().HasIndex(x => new { x.TenantId, x.SeatingId });
        modelBuilder.Entity<CustomerVisit>().HasIndex(x => new { x.TenantId, x.PairCode });
        ApplyTenantQueryFilters(modelBuilder);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (ChangeTracker.Entries().Any(e => e.State is EntityState.Modified or EntityState.Deleted &&
            e.Entity is LoyaltyTransaction or RewardRedemption or AdminAction))
            throw new InvalidOperationException("Audit records are append-only.");
        ValidateTenantBoundaries();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void ValidateTenantBoundaries()
    {
        if (_tenantContext.IsSuperAdmin)
        {
            return;
        }

        foreach (var entry in ChangeTracker.Entries<ITenantEntity>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            // During initial restaurant onboarding before a JWT exists, TenantContext may be explicitly scoped
            // by the onboarding handler. Any mismatch against a resolved TenantContext is rejected.
            if (_tenantContext.TenantId.HasValue && entry.Entity.TenantId != _tenantContext.TenantId.Value)
            {
                throw new TenantAccessException(
                    $"Cross-tenant write blocked for {entry.Entity.GetType().Name}.");
            }
        }
    }

    private void ApplyTenantQueryFilters(ModelBuilder modelBuilder)
    {
        // Keep table lookups, bill visits and direct ticket operations within the same floor.
        modelBuilder.Entity<RestaurantTable>().HasQueryFilter(t =>
            (IsSuperAdminContext() || (GetCurrentTenantId() != Guid.Empty && t.TenantId == GetCurrentTenantId())) &&
            (WaiterArea == null || t.ServiceArea == WaiterArea));
        modelBuilder.Entity<Order>().HasQueryFilter(o =>
            (IsSuperAdminContext() || (GetCurrentTenantId() != Guid.Empty && o.TenantId == GetCurrentTenantId())) &&
            (WaiterArea == null || RestaurantTables.Any(t => t.Id == o.TableId)));
        modelBuilder.Entity<Seating>().HasQueryFilter(s =>
            (IsSuperAdminContext() || (GetCurrentTenantId() != Guid.Empty && s.TenantId == GetCurrentTenantId())) &&
            (WaiterArea == null || RestaurantTables.Any(t => t.Id == s.TableId)));
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (entityType.ClrType == typeof(RestaurantTable) || entityType.ClrType == typeof(Order) ||
                entityType.ClrType == typeof(Seating)) continue;
            if (!typeof(ITenantEntity).IsAssignableFrom(entityType.ClrType))
            {
                continue;
            }

            var parameter = Expression.Parameter(entityType.ClrType, "entity");
            var tenantIdProperty = Expression.Property(parameter, nameof(ITenantEntity.TenantId));
            var contextExpression = Expression.Constant(this);

            var currentTenantId = Expression.Call(
                contextExpression,
                typeof(ApplicationDbContext).GetMethod(nameof(GetCurrentTenantId), BindingFlags.NonPublic | BindingFlags.Instance)!);
            var isSuperAdmin = Expression.Call(
                contextExpression,
                typeof(ApplicationDbContext).GetMethod(nameof(IsSuperAdminContext), BindingFlags.NonPublic | BindingFlags.Instance)!);

            var tenantMatches = Expression.AndAlso(
                Expression.NotEqual(currentTenantId, Expression.Constant(Guid.Empty)),
                Expression.Equal(tenantIdProperty, currentTenantId));

            var filterBody = Expression.OrElse(isSuperAdmin, tenantMatches);
            var lambda = Expression.Lambda(filterBody, parameter);

            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(lambda);
        }
    }

    private Guid GetCurrentTenantId() => _tenantContext.TenantId ?? Guid.Empty;

    private bool IsSuperAdminContext() => _tenantContext.IsSuperAdmin;
}
