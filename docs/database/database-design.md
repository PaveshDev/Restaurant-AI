# Database Design

## Part 6

LoyaltyAccount has one balance per tenant and customer, with a nonnegative database check. LoyaltyTransaction enforces uniqueness by tenant, entry kind and reference. A reversal references the original transaction. RewardRedemption permits one redemption and one subsequent void per code. Referral has a unique friend per tenant and ReferralReward records each side of the offer. AccessLink stores a digest, expiry and single-use flag. AdminAction records platform changes. PaidUtc and reward status use concurrency checks. See [migration review](../development/part6.md).

RestaurantAI uses **PostgreSQL** (hosted on **Neon PostgreSQL** in cloud environments) with `pgvector` support for menu knowledge embeddings and **Entity Framework Core** migrations.

---

## 1. Entity Modules Overview

### Identity
- `User`: Platform user credentials, profile, active status, optional `TenantId` (null for `SuperAdmin`).
- `Role`: Platform roles (`SuperAdmin`, `RestaurantOwner`, `RestaurantManager`, `RestaurantStaff`, `Customer`).
- `UserRole`: Many-to-many assignment between `User` and `Role`.
- `RefreshToken`: Rotating refresh tokens linked to `User` with expiry and revocation metadata.

### SaaS
- `Tenant`: Top-level commercial isolation boundary (billing identity, status, settings).
- `Restaurant`: Tenant-owned restaurant brand configuration, slug, currency (`LKR` default), `DefaultCountryCode` (`LK` default, ISO-2), `AiAssistantEnabled`, `AiGreeting`, `DailyAiMessageLimit`, QR branding, automation defaults.
- `RestaurantBranch`: Physical location(s) under a `Restaurant` (`TenantId`, address, timezone, operating hours).
- `RestaurantTable`: Physical dining table per branch (`TenantId`, `RestaurantId`, `RestaurantBranchId`, `Label`, unique high-entropy `QrToken`, `IsActive`).
- `SubscriptionPlan`: SaaS tiers (limits on branches, AI tokens, SMS/email quotas, features).
- `Subscription`: Active tenant subscription linking `Tenant` to `SubscriptionPlan` and billing status.

### Customer
- `Customer`: Tenant-scoped customer profile (`TenantId`, `Name`, normalized E.164 `Phone`, `Email`, `DateOnly? Birthday`, `Source`, `FirstSeenAtUtc`, `LastSeenAtUtc`). Unique composite index on `(TenantId, Phone)`.
- `CustomerConsent`: Immutable append-only opt-in/opt-out audit trail per channel (`MarketingSms`, `MarketingEmail`, `TransactionalMessages`) with `Granted`, `ConsentedAtUtc`, `ConsentTextVersion`, `ConsentTextShown`, `Source`, and `IpAddress`. Never overwrites prior rows.
- `CustomerPreference`: Dietary tags, spice level, favorite items, allergies (`TenantId`).
- `CustomerVisit`: QR scan / dine-in / order visit records (`TenantId`, `CustomerId`, `RestaurantBranchId`, nullable `RestaurantTableId`, `VisitedAtUtc`).
- `CustomerReward`: Issued reward instance (`TenantId`, `CustomerId`, `RewardType`, `Title` copied at issue time, unique `Code` per `(TenantId, Code)`, `IssuedAtUtc`, `ExpiresAtUtc`, `Status`, nullable `RedeemedAtUtc`).

### Menu
- `MenuCategory`: Ordered menu sections (`TenantId`, `RestaurantId`, `Name`, `Description`, `SortOrder`, `IsActive`).
- `MenuItem`: Dish details (`TenantId`, `RestaurantId`, `MenuCategoryId`, `Name`, `Description`, `decimal(18,2) Price`, `Currency` from restaurant, nullable `ImageUrl`, `IsAvailable`, `SortOrder`, `AllergenInfoVerified`, `AllergenVerifiedAtUtc`, `AllergenVerifiedByUserId`).
- `MenuIngredient`: Ingredient catalog entries linked to `MenuItem` (`TenantId`, `MenuItemId`, `Name`, `IsOptional`, `SortOrder`).
- `MenuAllergen`: Allergen declarations (`Allergen` enum + `AllergenSeverity` `Contains`/`MayContain` + `Notes`) linked to `MenuItem` with unique `(TenantId, MenuItemId, Allergen)` index.
- `MenuAvailability`: Optional branch-level day-of-week and time-of-day availability windows (`TenantId`, `MenuItemId`, nullable `RestaurantBranchId`, `DayOfWeek`, `StartTime`, `EndTime`, `IsAvailable`).

### Ordering
- `Order`: Customer order header (`TenantId`, `RestaurantBranchId`, `CustomerId`, status, totals, payment status).
- `OrderItem`: Line items referencing `MenuItem`, quantity, unit price, modifiers (`TenantId`).
- `OrderStatusHistory`: Immutable audit trail of order state transitions (`TenantId`, `OrderId`, timestamp, actor).

### Loyalty
- `LoyaltyAccount`: Customer points balance and tier per tenant (`TenantId`, `CustomerId`).
- `LoyaltyTransaction`: Immutable ledger of earned, redeemed, expired, or adjusted points (`TenantId`, `LoyaltyAccountId`).
- `LoyaltyReward`: Redeemable reward definitions (discount, free item, points cost, validity rules) (`TenantId`).
- `RewardRedemption`: Issued reward vouchers and redemption timestamps (`TenantId`, `LoyaltyRewardId`, `CustomerId`).

### Referral
- `Referral`: Inviter -> invitee referral tracking (`TenantId`, referrer/referee `CustomerId`, status).
- `ReferralReward`: Points or reward grants triggered upon qualified referral completion (`TenantId`, `ReferralId`).

### Marketing
- `CustomerSegment`: Static or dynamic customer groups based on visit frequency, spend, or preferences (`TenantId`).
- `Campaign`: Automated or one-off campaigns (birthday, win-back, expiration, promo) (`TenantId`, channel, schedule).
- `CampaignAudience`: Snapshot or rule mapping linking `Campaign` to `CustomerSegment` / customers (`TenantId`).
- `CampaignExecution`: Per-run execution metrics and status (`TenantId`, `CampaignId`).

### Communication
- `NotificationTemplate`: Channel-specific (`SMS`, `Email`) templates with variable placeholders (`TenantId`).
- `Notification`: Queued/scheduled outbound message intent (`TenantId`, `CustomerId`, channel).
- `NotificationLog`: Delivery status, Brevo message ID, HTTP status, and sanitized error category (`TenantId`, `NotificationId`).

### Reviews
- `ReviewInvitation`: In-browser Google review invitation (`TenantId`, `CustomerId`, `OrderId`).
- `CustomerFeedback`: Private order rating and optional comment (`TenantId`, `CustomerId`).

### AI
- `RestaurantKnowledge`: Staff-authored kitchen, allergen, and cross-contact notes (`TenantId`, `RestaurantId`, `Title`, `Content`, `IsActive`).
- `AIConversation`: Table-scoped anonymous/linked chat session (`TenantId`, `RestaurantId`, `RestaurantBranchId`, `RestaurantTableId`, nullable `CustomerId`/`CustomerVisitId`, `Status`, `StartedAtUtc`, `LastActivityAtUtc`).
- `AIMessage`: Individual user/assistant messages (`TenantId`, `AIConversationId`, `Role`, `Content`, JSON-serialized `ReferencedMenuItemIds`, `NeedsServerConfirmation`, `CreatedAtUtc`). Never stores customer PII.
- `AIUsageLog`: Model name, input/output tokens, latency (ms), success flag, and error category per tenant (`TenantId`, `AIConversationId`, `CreatedAtUtc`).

### Analytics
- `RestaurantAnalytics`: Daily/monthly aggregated retention rate, repeat visits, loyalty redemptions, campaign ROI, and revenue (`TenantId`, `RestaurantBranchId`).

---

## 2. Key Entity Relationships

- `Tenant` 1 -> N `Restaurant` 1 -> N `RestaurantBranch`
- `Tenant` 1 -> N `Subscription` N -> 1 `SubscriptionPlan`
- `Tenant` 1 -> N `Customer` 1 -> 1 `LoyaltyAccount` 1 -> N `LoyaltyTransaction`
- `Customer` 1 -> N `Order` 1 -> N `OrderItem` & `OrderStatusHistory`
- `MenuCategory` 1 -> N `MenuItem` <-> N `MenuIngredient` / `MenuAllergen`
- `Campaign` 1 -> N `CampaignExecution` -> N `Notification` -> N `NotificationLog`
- `Restaurant` 1 -> N `RestaurantKnowledge` (vector-indexed per tenant)

---

## 3. Tenant Isolation Strategy

1. Every restaurant-owned entity implements `ITenantEntity` (`TenantId` non-null `Guid`, indexed as the leading column in composite indexes `(TenantId, ...)`).
2. `ApplicationDbContext` enforces EF Core Global Query Filters on all `ITenantEntity` types using the scoped `ITenantContext`.
3. `SaveChangesAsync` validates that newly added `ITenantEntity` records carry the active `TenantId` and prevents cross-tenant `TenantId` mutations.
4. `RestaurantKnowledge` vector similarity queries in `pgvector` always filter by `WHERE tenant_id = @tenantId` prior to or alongside index scans.
Chat admission reserves an `AIUsageLog` row and saves the normalized user message in one transaction. PostgreSQL serializes admission per tenant with a transaction-scoped advisory lock. The lock is released before inference. Interrupted requests retain an incomplete usage record and consume one request from the daily budget.

## Part4_OrdersFeedback

Orders has unique indexes on TrackingToken, (TenantId, OrderDay, OrderNumber) and (TenantId, TableId, RequestId). OrderDay uses UTC. The board index covers tenant, status and creation time. OrderItems records the original menu ID, name, notes, quantity and decimal(18,2) unit price even after menu changes. Subtotal and total have the same precision. PaymentStatus starts at Unpaid.

OrderStatusHistory records placement, transitions, staff or customer identity when known, and cancellation reason. CustomerFeedback and ReviewInvitations each have a unique OrderId. The invitation stores its own random token, ShownAtUtc and first ClickedAtUtc. Tracking links are bearer credentials.

## Part5_LifecycleMessaging

Apply after Part4_OrdersFeedback and BrevoNotificationLog using the [manual commands](../development/local-messaging.md). No startup EF migration runs.

- Notifications stores tenant, customer/reference IDs, channel, kind, occurrence, due UTC, completion and a unique tenant/idempotency key. Occurrences are customer for welcome, order for review, target year for birthday and reward for reminder. No rendered body is persisted in the queue.
- NotificationTemplates stores active restaurant overrides, unique by tenant, restaurant, channel and kind. Built-ins remain in application code.
- notification_logs stores a single evolving delivery record with attempt count, timestamps, provider ID, mask, reason, encoding, segment count, opaque opt-out token and suppression state. CustomerId permits null for pre-signup challenges and staff tests. Denials are appended to customer consent history.
- PhoneChallenges stores phone digest, table, expiry, attempts, consumed state and PBKDF2 code digest salted by challenge ID. The phone digest is pseudonymous. Restrict database access and define retention before rollout.
- restaurants adds local hours, IANA zone, automation controls, daily checkpoint, birthday settings, sender and verification flag. customer_rewards adds nullable BirthdayYear with a tenant/customer/year unique index. subscription_plans adds MonthlyEmailLimit alongside MonthlySmsLimit. Quota is calculated from logs. Hangfire manages its own restaurant_jobs schema separately.
