using RestaurantAI.Application.Features.Customers;
using RestaurantAI.Application.Features.Menu;
using RestaurantAI.Application.Features.Rewards;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;
using RestaurantAI.Infrastructure.Identity;
using RestaurantAI.Infrastructure.Services;

namespace RestaurantAI.UnitTests;

public sealed class PublicScanServiceTests
{
    [Fact]
    public async Task SignupAsync_NewCustomer_CreatesCustomerConsentsVisitAndWelcomeReward()
    {
        var harness = CreateHarness(validDays: 14);
        var request = new PublicSignupRequest(
            Name: "Mary Johnson",
            Phone: "077 123 4567",
            Email: "Mary@Example.com",
            Birthday: new DateOnly(1995, 5, 10),
            MarketingSmsOptIn: true,
            MarketingEmailOptIn: false);

        var result = await harness.Service.SignupAsync(harness.Token, request, "203.0.113.10");

        Assert.True(result.RewardIssued);
        Assert.False(result.AlreadyClaimed);
        Assert.Equal("Free Appetizer on Your Next Visit", result.RewardTitle);
        Assert.Equal(RewardStatus.Active, result.Status);
        Assert.Equal(result.IssuedAtUtc.AddDays(14), result.ExpiresAtUtc);

        var customer = Assert.Single(harness.CustomerRepo.Customers);
        Assert.Equal("+94771234567", customer.Phone);
        Assert.Equal("mary@example.com", customer.Email);
        Assert.Single(harness.CustomerRepo.Visits);
        Assert.Equal(3, harness.CustomerRepo.Consents.Count);

        var smsConsent = harness.CustomerRepo.Consents.Single(c => c.ConsentType == ConsentType.MarketingSms);
        var emailConsent = harness.CustomerRepo.Consents.Single(c => c.ConsentType == ConsentType.MarketingEmail);
        var txConsent = harness.CustomerRepo.Consents.Single(c => c.ConsentType == ConsentType.TransactionalMessages);

        Assert.True(smsConsent.Granted);
        Assert.False(emailConsent.Granted);
        Assert.True(txConsent.Granted);
        Assert.Equal(ConsentTexts.Version, smsConsent.ConsentTextVersion);
        Assert.Equal("203.0.113.10", smsConsent.IpAddress);
        Assert.Single(harness.RewardRepo.Rewards);
        Assert.Equal(1, harness.NotificationScheduler.CallCount);
    }

    [Fact]
    public async Task SignupAsync_DuplicateContact_DoesNotOverwriteProfileOrIssueRewards()
    {
        var harness = CreateHarness(validDays: 21);
        var first = await harness.Service.SignupAsync(
            harness.Token,
            new PublicSignupRequest("Mary J", "+94771234567", "mary@example.com", new DateOnly(1995, 5, 10), false, false),
            "198.51.100.1");

        Assert.True(first.RewardIssued);
        foreach (var (phone,email) in new[] { ("077-123-4567","mary.new@example.com"), ("0771234568","MARY@example.com") })
            await Assert.ThrowsAsync<ConflictException>(() => harness.Service.SignupAsync(harness.Token,
                new PublicSignupRequest("Changed", phone, email, new DateOnly(1995, 5, 10), true, true), "198.51.100.2"));
        var customer = Assert.Single(harness.CustomerRepo.Customers);
        Assert.Equal("Mary J", customer.Name);
        Assert.Equal("mary@example.com", customer.Email);
        Assert.Single(harness.CustomerRepo.Visits);
        Assert.Equal(3, harness.CustomerRepo.Consents.Count);
        Assert.Single(harness.RewardRepo.Rewards);
        Assert.Equal(1, harness.NotificationScheduler.CallCount);
    }

    [Fact]
    public async Task GetScanInfoAsync_UnknownToken_ThrowsNotFoundException()
    {
        var harness = CreateHarness();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            harness.Service.GetScanInfoAsync("nonexistent-token"));
    }

    [Fact]
    public async Task SignupAsync_FutureBirthday_ThrowsDomainException()
    {
        var harness = CreateHarness();
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));

        await Assert.ThrowsAsync<DomainException>(() =>
            harness.Service.SignupAsync(
                harness.Token,
                new PublicSignupRequest("Mary", "+14155550142", "mary@example.com", tomorrow, false, false),
                null));
    }

    private static TestHarness CreateHarness(int validDays = 14)
    {
        var tenantId = Guid.NewGuid();
        var resolved = new QrResolvedTable(
            tenantId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Table 4",
            "Olive & Vine",
            "olive-vine",
            "Mediterranean Bistro",
            "Mediterranean",
            null,
            "Free Appetizer on Your Next Visit",
            validDays,
            "USD",
            "UTC");

        var token = "valid-high-entropy-token-123456";
        var resolver = new FakeQrTenantResolver(token, resolved);
        var tenantContext = new TenantContext();
        var customerRepo = new InMemoryCustomerRepository();
        var rewardRepo = new InMemoryRewardRepository();
        var rewardService = new WelcomeRewardService(rewardRepo, new RewardCodeGenerator());
        var menuService = new StubMenuService();
        var scheduler = new SpyNotificationScheduler();

        var service = new PublicScanService(
            resolver,
            tenantContext,
            customerRepo,
            new LibPhoneNumberNormalizer(),
            rewardService,
            menuService,
            scheduler);

        return new TestHarness(token, service, customerRepo, rewardRepo, scheduler);
    }

    private sealed record TestHarness(
        string Token,
        PublicScanService Service,
        InMemoryCustomerRepository CustomerRepo,
        InMemoryRewardRepository RewardRepo,
        SpyNotificationScheduler NotificationScheduler);

    private sealed class FakeQrTenantResolver(string validToken, QrResolvedTable resolved) : IQrTenantResolver
    {
        public Task<QrResolvedTable?> ResolveByTokenAsync(string qrToken, CancellationToken cancellationToken = default) =>
            Task.FromResult(qrToken == validToken ? resolved : null);
    }

    private sealed class SpyNotificationScheduler : INotificationScheduler
    {
        public int CallCount { get; private set; }
        public Task ScheduleReviewAsync(Guid tenantId, Guid orderId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ScheduleWelcomeOfferAsync(Guid tenantId, Guid customerId, Guid rewardId, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class StubMenuService : IMenuService
    {
        public Task<IReadOnlyList<MenuCategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<MenuCategoryDto> CreateCategoryAsync(CreateMenuCategoryRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<MenuCategoryDto> UpdateCategoryAsync(Guid id, UpdateMenuCategoryRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task DeleteCategoryAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<MenuItemDto>> ListItemsAsync(Guid? categoryId = null, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<MenuItemDto> GetItemAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<MenuItemDto> CreateItemAsync(CreateMenuItemRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<MenuItemDto> UpdateItemAsync(Guid id, UpdateMenuItemRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<MenuItemDto> ToggleItemAvailabilityAsync(Guid id, bool isAvailable, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<MenuItemDto> SetAllergenVerificationAsync(Guid id, bool verified, Guid? verifiedByUserId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task DeleteItemAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<MenuIngredientDto> AddIngredientAsync(Guid itemId, UpsertMenuIngredientRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<MenuIngredientDto> UpdateIngredientAsync(Guid itemId, Guid ingredientId, UpsertMenuIngredientRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task DeleteIngredientAsync(Guid itemId, Guid ingredientId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<MenuAllergenDto> AddAllergenAsync(Guid itemId, UpsertMenuAllergenRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<MenuAllergenDto> UpdateAllergenAsync(Guid itemId, Guid allergenId, UpsertMenuAllergenRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task DeleteAllergenAsync(Guid itemId, Guid allergenId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<MenuAvailabilityDto> AddAvailabilityAsync(Guid itemId, CreateMenuAvailabilityRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task DeleteAvailabilityAsync(Guid itemId, Guid availabilityId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<PublicMenuDto> GetPublicMenuAsync(QrResolvedTable table, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PublicMenuDto(table.RestaurantName, table.Currency, "Disclaimer", []));
    }

    private sealed class InMemoryCustomerRepository : ICustomerRepository
    {
        public Task<ILookup<Guid, CustomerVisitDto>> PaidVisitsAsync(Guid[] ids, CancellationToken cancellationToken) => Task.FromResult(Array.Empty<CustomerVisitDto>().ToLookup(v => v.Id));
        public void AddSignupCredit(Customer customer, int bonus) => throw new InvalidOperationException("Unexpected bonus.");
        public List<Customer> Customers { get; } = [];
        public List<CustomerConsent> Consents { get; } = [];
        public List<CustomerVisit> Visits { get; } = [];

        public Task<(IReadOnlyList<Customer> Items, int TotalCount)> SearchPagedAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult<(IReadOnlyList<Customer>, int)>((Customers, Customers.Count));

        public Task<Customer?> GetByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Customers.FirstOrDefault(c => c.Id == id));

        public Task<bool> IsRegisteredAsync(string normalizedPhone, string normalizedEmail, CancellationToken cancellationToken = default) =>
            Task.FromResult(Customers.Any(c => c.Phone == normalizedPhone || c.Email == normalizedEmail));

        public Task AddCustomerAsync(Customer customer, CancellationToken cancellationToken = default)
        {
            Customers.Add(customer);
            return Task.CompletedTask;
        }

        public Task AddConsentsAsync(IEnumerable<CustomerConsent> consents, CancellationToken cancellationToken = default)
        {
            Consents.AddRange(consents);
            return Task.CompletedTask;
        }

        public Task AddVisitAsync(CustomerVisit visit, CancellationToken cancellationToken = default)
        {
            Visits.Add(visit);
            return Task.CompletedTask;
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class InMemoryRewardRepository : IRewardRepository
    {
        public List<CustomerReward> Rewards { get; } = [];

        public Task<CustomerReward?> GetLatestByCustomerAndTypeAsync(Guid customerId, RewardType rewardType, CancellationToken cancellationToken = default) =>
            Task.FromResult(Rewards.FirstOrDefault(r => r.CustomerId == customerId && r.RewardType == rewardType));

        public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken = default) =>
            Task.FromResult(Rewards.Any(r => r.Code == code));

        public Task AddAsync(CustomerReward reward, CancellationToken cancellationToken = default)
        {
            Rewards.Add(reward);
            return Task.CompletedTask;
        }

        public Task<bool> TrySaveUniqueRewardAsync(CustomerReward reward, CancellationToken cancellationToken = default)
        {
            if (Rewards.Any(r => r.TenantId == reward.TenantId && r.Code == reward.Code))
                return Task.FromResult(false);

            Rewards.Add(reward);
            return Task.FromResult(true);
        }
    }
}
