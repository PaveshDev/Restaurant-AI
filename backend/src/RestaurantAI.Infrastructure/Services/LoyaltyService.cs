using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RestaurantAI.Application.Features.Customers;
using RestaurantAI.Application.Features.Notifications;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;
using RestaurantAI.Domain.Exceptions;
using RestaurantAI.Infrastructure.Messaging.Brevo;
using RestaurantAI.Infrastructure.Persistence.Context;

namespace RestaurantAI.Infrastructure.Services;

public sealed class LoyaltyService(ApplicationDbContext db, NotificationService messages, ITenantContext scope,
    IRewardCodeGenerator codes, IPhoneNumberNormalizer phones, IQrTenantResolver resolver,
    IPhoneVerification verification, IConfiguration config, RequestIdentity identity)
{
    Guid Actor => identity.Actor;
    string Site => (config["FRONTEND_URL"] ?? "http://localhost:5173").TrimEnd('/');
    CancellationToken Ct => identity.Cancellation;
    async Task<LoyaltyAccount> Account(Guid customer)
    {
        var person = await db.Customers.SingleOrDefaultAsync(x => x.Id == customer && !x.Anonymised, Ct)
            ?? throw new NotFoundException("Customer unavailable.");
        var account = await db.Set<LoyaltyAccount>().SingleOrDefaultAsync(x => x.CustomerId == customer, Ct);
        if (account != null) return account;
        account = new LoyaltyAccount(person);
        db.Add(account);
        return account;
    }

    CustomerReward Issue(Restaurant r, Guid customer, RewardType type, string name, int days)
    {
        var now = messages.Now;
        var reward = new CustomerReward(r.TenantId, customer, type, name, codes.GenerateCode(r.Slug), now, now.AddDays(days));
        db.Add(reward);
        return reward;
    }

    async Task Qualify(Restaurant r, LoyaltyAccount account)
    {
        if (account.ReferralToken == null)
        {
            account.ReferralToken = LoyaltyAccount.Token();
            foreach (var channel in Templates.Channels)
                await messages.Queue(account.CustomerId, account.Id, NotificationKind.ReferralInvitation,
                    channel, account.Id.ToString(), messages.Now, Ct);
        }
        var match = await db.Set<Referral>().SingleOrDefaultAsync(x => x.FriendId == account.CustomerId && x.QualifiedUtc == null, Ct);
        if (match == null) return;
        match.QualifiedUtc = messages.Now;
        if (!await db.Customers.AnyAsync(x => x.Id == match.ReferrerId && !x.Anonymised, Ct)) return;
        var reward = Issue(r, match.ReferrerId, RewardType.Referral, r.HostOffer, r.ReferralDays);
        db.Add(new ReferralReward(match, reward));
    }

    public record Search(string? Phone, string? Code);
    public async Task<object> Lookup(Search input)
    {
        var r = await messages.RestaurantAsync(Ct);
        var query = db.Customers.Where(c => !c.Anonymised);
        if (!string.IsNullOrWhiteSpace(input.Phone))
        {
            var phone = phones.NormalizeToE164(input.Phone, r.DefaultCountryCode);
            query = query.Where(c => c.Phone == phone);
        }
        else if (!string.IsNullOrWhiteSpace(input.Code))
        {
            var code = input.Code.Trim().ToUpperInvariant();
            query = query.Where(c => c.Rewards.Any(x => x.Code == code));
        }
        else throw new DomainException("Enter a phone or reward code.");
        var customer = await query.SingleOrDefaultAsync(Ct) ?? throw new NotFoundException("No matching customer.");
        var id = customer.Id;
        return new { id, customer.Name, balance = await db.Set<LoyaltyAccount>().Where(x => x.CustomerId == id).Select(x => x.Balance).SingleOrDefaultAsync(Ct),
            rewards = await Rewards(id, false), ledger = await db.Set<LoyaltyTransaction>().Where(x => x.CustomerId == id)
                .OrderByDescending(x => x.CreatedAtUtc).Take(50).ToListAsync(Ct) };
    }

    async Task<object> Rewards(Guid id, bool active)
    {
        var now = messages.Now;
        var list = await db.CustomerRewards.Where(x => x.CustomerId == id &&
            (!active || x.Status == RewardStatus.Active && x.ExpiresAtUtc > now)).OrderByDescending(x => x.IssuedAtUtc).ToListAsync(Ct);
        return list.Select(x => new { x.Id, x.Title, x.Code, x.ExpiresAtUtc,
            status = x.Status == RewardStatus.Active && x.ExpiresAtUtc <= now ? "Expired" : x.Status.ToString() });
    }

    internal async Task Credit(Order order, decimal eligible)
    {
        var id = order.Id;
        order.Pay(messages.Now);
        if (order.CustomerId is Guid member)
        {
            var person = await db.Customers.SingleAsync(x => x.Id == member && !x.Anonymised, Ct);
            person.RecordVisit(order.PaidUtc!.Value);
        }
        if (eligible > 0 && order.CustomerId is Guid customer && await db.Customers.AnyAsync(x => x.Id == customer && !x.Anonymised, Ct))
        {
            var account = await Account(customer);
            var r = await messages.RestaurantAsync(Ct);
            var points = decimal.Floor(eligible * r.PointsRate);
            if (points > int.MaxValue) throw new DomainException("Check the points rate.");
            if (points > 0)
            {
                db.Add(account.Post((int)points, "Earn", id, Actor, "Paid order"));
                foreach (var channel in Templates.Channels)
                    await messages.Queue(customer, id, NotificationKind.PointsEarned, channel, id.ToString(), messages.Now, Ct);
            }
            await Qualify(r, account);
        }
    }

    public record LinkOrder(Guid? CustomerId);
    public Task<object> Order(Guid id, string operation, LinkOrder request) => messages.Locked<object>(async () =>
    {
        if (!await db.Users.AnyAsync(x => x.Id == Actor && x.TenantId == scope.TenantId && x.IsActive &&
            (x.Role == UserRole.Cashier || (x.Role == UserRole.RestaurantStaff && x.CashierAccess) || x.Role == UserRole.RestaurantOwner || x.Role == UserRole.RestaurantManager), Ct))
            throw new TenantAccessException("Cashier access required.");
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == id, Ct) ?? throw new NotFoundException("Order unavailable.");
        if (order.PaidUtc != null)
        {
            if (operation != "paid" || request.CustomerId != null && request.CustomerId != order.CustomerId)
                throw new ConflictException("Order already paid.");
            return new { order.PaidUtc, order.CustomerId };
        }
        if (order.SeatingId is Guid seatingId)
        {
            var visit = await db.Set<Seating>().SingleAsync(x => x.Id == seatingId, Ct);
            var restaurant = await messages.RestaurantAsync(Ct);
            if (visit.WaiterId != null || visit.RequestedUtc != null || restaurant.ServicePercent != 0 ||
                restaurant.TaxPercent != 0 || await db.Orders.AnyAsync(x => x.SeatingId == seatingId &&
                    x.Id != id && x.Status != OrderStatus.Cancelled, Ct) ||
                await db.Set<TillShift>().AnyAsync(x => x.ClosedUtc == null, Ct))
                throw new ConflictException("Use the cashier for this table.");
            if (operation == "paid") visit.ClosedUtc = messages.Now;
        }
        if (request.CustomerId is Guid link && link != order.CustomerId)
        {
            if (!await db.Customers.AnyAsync(x => x.Id == link && !x.Anonymised, Ct)) throw new NotFoundException("Customer unavailable.");
            order.Attach(link);
            order.LinkedBy = Actor;
        }
        if (operation == "attach" && request.CustomerId == null) throw new DomainException("Select a customer.");
        if (operation == "paid")
        {
            await Credit(order, order.Total);
        }
        return new { order.PaidUtc, order.CustomerId };
    }, Ct);

    public record RedeemRequest(Guid? OrderId, Guid? BranchId);
    public Task<object> Redeem(Guid id, RedeemRequest input) => messages.Locked(() => ApplyReward(id, input), Ct);

    internal async Task<object> ApplyReward(Guid id, RedeemRequest input)
    {
        var reward = await db.CustomerRewards.SingleOrDefaultAsync(x => x.Id == id, Ct) ?? throw new NotFoundException("Reward unavailable.");
        var branch = input.BranchId;
        if (input.OrderId is Guid orderId)
        {
            var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId, Ct) ?? throw new NotFoundException("Order unavailable.");
            if (order.Status == OrderStatus.Cancelled || order.CustomerId != reward.CustomerId || branch != null && branch != order.BranchId)
                throw new DomainException("Check the order customer and branch.");
            branch = order.BranchId;
        }
        if (branch != null && !await db.RestaurantBranches.AnyAsync(x => x.Id == branch && x.IsActive, Ct))
            throw new NotFoundException("Branch unavailable.");
        reward.Redeem(messages.Now);
        db.Add(new RewardRedemption(reward, Actor, input.OrderId, branch));
        await CancelPending(db.Notifications.Where(x => x.ReferenceId == id && x.Kind == NotificationKind.Expiry));
        var account = await Account(reward.CustomerId);
        var r = await messages.RestaurantAsync(Ct);
        if (r.RedemptionBonus > 0) db.Add(account.Post(r.RedemptionBonus, "Bonus", id, Actor, "Reward redeemed"));
        await Qualify(r, account);
        return new { reward.RedeemedAtUtc, account.Balance };
    }

    async Task CancelPending(IQueryable<Notification> query)
    {
        var pending = query.Where(n => !n.Finished);
        var logs = await db.NotificationLogs.Where(l => l.State == NotificationState.Queued && pending.Any(n => n.Id == l.NotificationId)).ToListAsync(Ct);
        foreach (var log in logs) log.Outcome(NotificationState.Skipped, "cancelled");
        foreach (var item in await pending.ToListAsync(Ct)) item.Finish();
    }

    public record Change(string Reason, int Points = 0);
    static string Reason(Change request) => !string.IsNullOrWhiteSpace(request.Reason) && request.Reason.Length <= 300
        ? request.Reason.Trim() : throw new DomainException("Give a reason of up to 300 characters.");

    internal async Task ReverseEntry(LoyaltyTransaction entry, string reason)
    {
        if (entry.Kind == "Reverse" || await db.Set<LoyaltyTransaction>().AnyAsync(x => x.Kind == "Reverse" && x.Reference == entry.Id, Ct))
            throw new ConflictException("This entry cannot be reversed again.");
        if (entry.Kind == "Redeem")
        {
            var reward = await db.CustomerRewards.SingleAsync(x => x.Id == entry.Reference, Ct);
            if (reward.Status == RewardStatus.Redeemed) throw new ConflictException("Reward already used.");
            reward.Cancel();
        }
        var account = await Account(entry.CustomerId);
        db.Add(account.Post(-entry.Delta, "Reverse", entry.Id, Actor, reason));
    }

    public Task<bool> Void(Guid id, Change input) => messages.Locked(async () =>
    {
        var reason = Reason(input);
        var reward = await db.CustomerRewards.SingleOrDefaultAsync(x => x.Id == id && x.Status == RewardStatus.Redeemed, Ct)
            ?? throw new NotFoundException("Redeemed reward unavailable.");
        var bonus = await db.Set<LoyaltyTransaction>().SingleOrDefaultAsync(x => x.Kind == "Bonus" && x.Reference == id, Ct);
        if (bonus != null) await ReverseEntry(bonus, reason);
        reward.Cancel();
        db.Add(new RewardRedemption(reward, Actor, null, null, reason));
        return true;
    }, Ct);

    public Task<bool> Adjust(Guid id, Change input) => messages.Locked(async () =>
    {
        db.Add((await Account(id)).Post(input.Points, "Adjust", Guid.NewGuid(), Actor, Reason(input)));
        return true;
    }, Ct);

    public Task<bool> Reverse(Guid id, Change input) => messages.Locked(async () =>
    {
        var entry = await db.Set<LoyaltyTransaction>().SingleOrDefaultAsync(x => x.Id == id && x.Kind != "Bonus", Ct)
            ?? throw new NotFoundException("Use a manager void for redemption bonuses.");
        await ReverseEntry(entry, Reason(input));
        return true;
    }, Ct);

    public record Rules(decimal PointsRate, int RedemptionBonus, int ReferralLimit, int ReferralDays, string FriendOffer, string HostOffer, int AttributionDays, int SignupBonus = 0);
    public async Task<object> Settings()
    {
        var r = await messages.RestaurantAsync(Ct);
        return new { rules = new Rules(r.PointsRate,r.RedemptionBonus,r.ReferralLimit,r.ReferralDays,r.FriendOffer,r.HostOffer,r.AttributionDays,r.SignupBonus),
            catalogue = await db.Set<LoyaltyReward>().ToListAsync(Ct),
            branches = await db.RestaurantBranches.Where(x => x.IsActive).Select(x => new { x.Id, x.Name }).ToListAsync(Ct) };
    }

    public async Task<bool> Configure(Rules input)
    {
        if (input.SignupBonus is < 0 or > 1000000 || input.PointsRate is < 0 or > 10000 || input.RedemptionBonus is < 0 or > 1000000 || input.ReferralLimit is < 0 or > 10000 ||
            input.ReferralDays is < 1 or > 365 || input.AttributionDays is < 1 or > 365 ||
            new[] {input.HostOffer,input.FriendOffer}.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 160))
            throw new DomainException("Check the loyalty program limits and offer titles.");
        var restaurant = await messages.RestaurantAsync(Ct);
        db.Entry(restaurant).CurrentValues.SetValues(input);
        await db.SaveChangesAsync(Ct);
        return true;
    }

    public record CatalogueItem(Guid? Id, string Name, int Cost, int Days, bool Active);
    public async Task<Guid> Save(CatalogueItem item)
    {
        if (item.Cost <= 0 || item.Days is < 1 or > 365 || string.IsNullOrWhiteSpace(item.Name) || item.Name.Length > 160)
            throw new DomainException("Check name, points cost and validity.");
        var reward = item.Id == null ? new LoyaltyReward(scope.TenantId!.Value) :
            await db.Set<LoyaltyReward>().SingleOrDefaultAsync(x => x.Id == item.Id, Ct) ?? throw new NotFoundException("Item unavailable.");
        reward.Name = item.Name.Trim();
        reward.Cost = item.Cost;
        reward.Days = item.Days;
        reward.Active = item.Active;
        if (item.Id == null) db.Add(reward);
        await db.SaveChangesAsync(Ct);
        return reward.Id;
    }

    public Task<object> Exchange(Guid id, Guid item) => messages.Locked<object>(async () =>
    {
        var account = await Account(id);
        var offer = await db.Set<LoyaltyReward>().SingleOrDefaultAsync(x => x.Id == item && x.Active, Ct)
            ?? throw new NotFoundException("Item unavailable.");
        var reward = Issue(await messages.RestaurantAsync(Ct), id, RewardType.Loyalty, offer.Name, offer.Days);
        db.Add(account.Post(-offer.Cost, "Redeem", reward.Id, Actor, offer.Name));
        return new { reward.Code, account.Balance };
    }, Ct);

    public Task<object> WalletLink(Guid id, bool revoke) => messages.Locked<object>(async () =>
    {
        var account = await Account(id);
        account.Wallet = revoke ? null : LoyaltyAccount.Token();
        return new { url = account.Wallet == null ? null : Site + "/wallet/" + account.Wallet };
    }, Ct);

    async Task<LoyaltyAccount> Resolve(string token, bool wallet)
    {
        if (token.Length != 64) throw new NotFoundException("Link unavailable.");
        var account = await db.Set<LoyaltyAccount>().IgnoreQueryFilters().SingleOrDefaultAsync(x =>
            (wallet ? x.Wallet == token : x.ReferralToken == token) && db.Tenants.Any(t => t.Id == x.TenantId &&
                (t.Status == TenantStatus.Active || t.Status == TenantStatus.Trial)), Ct)
            ?? throw new NotFoundException("Link unavailable.");
        scope.SetTenant(account.TenantId);
        return account;
    }

    public async Task<object> Wallet(string token)
    {
        var account = await Resolve(token, true);
        return new { account.Balance, rewards = await Rewards(account.CustomerId, true),
            referral = account.ReferralToken == null ? null : Site + "/refer/" + account.ReferralToken };
    }

    async Task<QrResolvedTable> Table()
    {
        var token = await db.RestaurantTables.Where(t => t.IsActive).OrderBy(t => t.Id).Select(t => t.QrToken).FirstOrDefaultAsync(Ct);
        return token == null ? throw new DomainException("Verification unavailable.") :
            await resolver.ResolveByTokenAsync(token, Ct) ?? throw new DomainException("Verification unavailable.");
    }

    public async Task<object> Offer(string token)
    {
        await Resolve(token, false);
        var r = await messages.RestaurantAsync(Ct);
        return new { r.Name, r.FriendOffer, r.ReferralDays, r.RequirePhoneVerification, ConsentTexts.MarketingEmailText,
            ConsentTexts.MarketingSmsText, ConsentTexts.TransactionalText };
    }

    public record OtpRequest(string Phone, bool Consent);
    public async Task<bool> Otp(string token, OtpRequest input)
    {
        await Resolve(token, false);
        var table = await db.RestaurantTables.Where(t => t.IsActive).OrderBy(t => t.Id).FirstOrDefaultAsync(Ct)
            ?? throw new DomainException("Verification unavailable.");
        await verification.Request(table.QrToken, input.Phone, input.Consent, Ct);
        return true;
    }

    public async Task<object> Join(string token, PublicSignupRequest input)
    {
        var account = await Resolve(token, false);
        var r = await messages.RestaurantAsync(Ct);
        var now = messages.Now;
        var (name, phone, email, birthday) = PublicSignupValidator.ValidateAndNormalize(input, phones, DateOnly.FromDateTime(now), r.DefaultCountryCode);
        if (r.RequirePhoneVerification && !await verification.Verify(await Table(), phone, input.VerificationCode, Ct))
            throw new DomainException("Enter a valid verification code.");
        return await messages.Locked<object>(async () =>
        {
            await db.Entry(account).ReloadAsync(Ct);
            if (account.ReferralToken != token || await db.Customers.AnyAsync(x => x.Phone == phone || x.Email == email, Ct))
                throw new DomainException("Offer available to new guests only.");
            var local = NotificationService.Local(r,now);
            var start = TimeZoneInfo.ConvertTimeToUtc(new DateTime(local.Year,local.Month,1), TimeZoneInfo.FindSystemTimeZoneById(r.TimeZoneId));
            if (await db.Set<Referral>().CountAsync(x => x.ReferrerId == account.CustomerId && x.CreatedAtUtc >= start, Ct) >= r.ReferralLimit)
                throw new DomainException("Monthly referral limit reached.");
            var guest = new Customer(r.TenantId,name,phone,email,birthday,CustomerSource.Referral,now);
            db.Add(guest);
            void Consent(ConsentType type, bool granted, string text) => db.Add(new CustomerConsent(r.TenantId,guest.Id,type,granted,now,
                ConsentTexts.Version,text,"Referral",identity.IpAddress));
            Consent(ConsentType.MarketingEmail,input.MarketingEmailOptIn,ConsentTexts.MarketingEmailText);
            Consent(ConsentType.MarketingSms,input.MarketingSmsOptIn,ConsentTexts.MarketingSmsText);
            Consent(ConsentType.TransactionalMessages,true,ConsentTexts.TransactionalText);
            if (r.SignupBonus > 0)
            {
                var member = new LoyaltyAccount(guest);
                db.Add(member);
                db.Add(member.Post(r.SignupBonus, "Signup", guest.Id, Guid.Empty, "New member"));
            }
            var referral = new Referral(account, guest.Id);
            db.Add(referral);
            var reward = Issue(r,guest.Id,RewardType.Referral,r.FriendOffer,r.ReferralDays);
            db.Add(new ReferralReward(referral,reward));
            return new { reward.Title, reward.Code, reward.ExpiresAtUtc };
        }, Ct);
    }
}

public record RequestIdentity(Guid Actor, string? IpAddress, CancellationToken Cancellation);
