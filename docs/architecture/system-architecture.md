# System Architecture

## Part 6

The API delegates redemption, loyalty, reporting, staff and platform operations to scoped services. Mutating loyalty workflows share the existing PostgreSQL tenant transaction lock with orders and notification jobs. Referral invites enter the notification queue in that transaction. The public wallet and referral resolvers scope the request using independent random tokens. Role and tenant activity checks run against current database state. The [sandbox guide](../development/part6.md) covers the rehearsal topology.

## 1. Overall Architecture

RestaurantAI is designed as a modular, multi-tenant SaaS platform composed of three runtime tiers backed by a shared PostgreSQL/Neon database and external SaaS integrations:

1. **Frontend SPA (`frontend/`)**: React + TypeScript + Vite serving three distinct experiences behind role-aware routing:
   - **Customer QR App**: Menu browsing, AI menu assistant chat, cart/ordering, loyalty wallet, referrals, and feedback.
   - **Restaurant Portal**: Tenant-scoped dashboard for `RestaurantOwner`, `RestaurantManager`, and `RestaurantStaff`.
   - **SaaS Admin Console**: Platform-wide tenant onboarding, subscription billing oversight, and usage telemetry for `SuperAdmin`.
2. **Core API & Background Engine (`backend/`)**: ASP.NET Core 8 Web API structured with **Clean Architecture**:
   - `RestaurantAI.Domain`: Entities, enums, value objects, domain events, and `ITenantEntity` isolation contract (zero external dependencies).
   - `RestaurantAI.Application`: Feature use cases, DTOs, validators, `ITenantContext`, and `IApplicationDbContext` (depends only on `Domain`).
   - `RestaurantAI.Infrastructure`: EF Core (`Npgsql`), global query filters, JWT/RBAC, Hangfire recurring/scheduled jobs, Brevo messaging clients, and AI service adapters (depends on `Application` + `Domain`).
   - `RestaurantAI.API`: REST controllers, SignalR hubs, `TenantResolutionMiddleware`, and DI composition root (`API` -> `Application` -> `Domain`, plus `Infrastructure` wired at composition root).
3. **AI Agents Service (`ai-services/restaurant-ai-agents/`)**: Python service orchestrating Google Gemini API calls, LangGraph workflows, and tenant-scoped RAG over restaurant menu knowledge.

---

## 2. Frontend / Backend Communication

- **REST over HTTPS**: Axios client (`frontend/src/api/client.ts`) paired with TanStack Query for caching, optimistic updates, and invalidation.
- **Authentication**: JWT Bearer access tokens + refresh token rotation. Claims carry `sub`, `role`, and `tenant_id`.
- **Real-Time Updates**: ASP.NET Core SignalR (`/hubs/orders`) pushes live order status transitions, and kitchen notifications to tenant-isolated SignalR groups.

---

## 3. AI Integration

- **Core API as Gateway**: Client applications communicate with `RestaurantAI.API`, which authenticates the user/customer, enforces tenant boundaries and rate/quota limits, logs `AIConversation` / `AIMessage` / `AIUsageLog`, and forwards scoped requests to `restaurant-ai-agents` (or directly invokes Gemini adapters where synchronous).
- **Grounded Menu Knowledge**: Every AI request includes the verified `TenantId` and `RestaurantId` so LangGraph tools and RAG retrievers never cross tenant boundaries.

---

## 4. Multi-Tenant Architecture

Tenant isolation is enforced at **five independent layers** (never trusting frontend headers alone):

1. **Tenant Identification Middleware (`TenantResolutionMiddleware`)**:
   - For authenticated requests, `TenantId` and `IsSuperAdmin` are extracted strictly from verified JWT claims (`tenant_id`, `role`). Client headers cannot override JWT tenant claims.
   - For anonymous public QR routes (`/api/public/scan/{qrToken}...`), `IQrTenantResolver` resolves the active `RestaurantTable`, `Restaurant`, `RestaurantBranch`, and `Tenant` server-side solely from the high-entropy `qrToken` (invalid or inactive tokens yield a generic 404). Client headers, query parameters, and request bodies are never trusted for tenant identity.
2. **Scoped `ITenantContext`**: Holds `TenantId`, `RestaurantId`, `IsSuperAdmin`, and `IsResolved` per request or background job scope.
3. **EF Core Global Query Filters**: `ApplicationDbContext.OnModelCreating` automatically applies a query filter to every entity implementing `ITenantEntity`, restricting queries to `entity.TenantId == currentTenantId` (bypassed only when `IsSuperAdmin` is explicitly true).
4. **Authorization & RBAC Checks**: Role policies (`SuperAdmin`, `RestaurantOwner`, `RestaurantManager`, `RestaurantStaff`, `Customer`) validate both role permission and tenant ownership before mutations.
5. **Public QR Flow & Abuse Controls**:
   - `GET /api/public/scan/{qrToken}` returns non-sensitive restaurant branding, table label, welcome deal title/validity, and consent text version.
   - `POST /api/public/scan/{qrToken}/signup` is protected by ASP.NET Core `AddRateLimiter` chained fixed-window limiters keyed independently by client IP and by `qrToken`. It normalizes phones to E.164, enforces idempotency per `(TenantId, Phone)` so repeat submissions never issue a second welcome reward, logs `CustomerVisit` and immutable per-channel `CustomerConsent` records, and issues a cryptographically random `CustomerReward` code.
   - `GET /api/public/scan/{qrToken}/menu` returns available categories, dishes, ingredients, and `Contains`/`MayContain` allergen tags (reusable by Part 3 AI menu chat).
   - Outbound SMS/email scheduling is abstracted behind `INotificationScheduler`, implemented by `LifecycleScheduler`.
   - `POST /api/public/scan/{qrToken}/chat` and `GET /api/public/scan/{qrToken}/chat/{conversationId}` provide the AI menu assistant flow, protected by forwarded-header IP + per-token rate limiting, per-tenant daily budgets, deterministic allergen tools, `MenuSafetyGuard`, and `AIUsageLog` tracking. The Python `restaurant-ai-agents` service runs on an internal-only Docker network (`internal_ai`) with zero database access, authenticated via `X-Api-Key`.
6. **Tenant-Aware Background Jobs**: Every tenant-specific Hangfire job accepts `tenantId` in its job payload and initializes `ITenantContext` inside a dedicated DI scope before executing database queries or sending communications.

---

## 5. Background Job Architecture

The API hosts Hangfire backed by PostgreSQL. The lifecycle messaging section below covers central tenant discovery, per-tenant jobs and safe recovery.

The API and the Gemini worker share a private Compose network. The worker has a separate outbound network for Google AI Studio, no published host port and no database network membership. Only the worker receives the Gemini API key.

## Part 4 ordering and live updates

The QR resolver supplies the tenant, restaurant, branch and table. Checkout uses a current public menu query inside a tenant-serialized transaction, validates quantities and records immutable prices. An optional four-hour visit cookie and matching tab session link a signup from the same table. Anonymous checkout follows the same pricing path. The diner keeps the opaque tracking link.

After commit, IOrderNotifier publishes NewOrderPlaced to tenant-{tenantId}. OrderStatusChanged and OrderCancelled reach that tenant group and order-{orderId}. The API sends only the order ID, number and status. Clients refetch authorized data. The hub takes staff identity exclusively from the validated JWT. WebSocket access_token extraction is confined to /hubs/orders. Anonymous Track calls resolve a single order from the tracking token. The configured frontend origin is allowed for CORS and WebSocket connections. Suppress request URL logging on reverse proxies.

Clients automatically reconnect and rejoin. Polling runs every five seconds during disconnection and every thirty seconds while connected. Scale-out requires a Redis backplane or Azure SignalR.

### Review policy

Every served or completed order with a configured review URL gets the same Google invitation, including diners who skip the private rating or give a low score. A rating of one to three also receives a private acknowledgment and staff attention. This prevents selective solicitation of positive public reviews. The restaurant receives no Google review content through this flow.

## Lifecycle messaging (Part 5)

Signup and served/completed order transitions schedule work after saving. The scheduler stores one notification and log per channel, then asks Hangfire to deliver immediately or after the configured review delay. Only opaque tenant and notification IDs go into delivery jobs. A failed Hangfire enqueue is recoverable from persisted rows. A process crash between the business commit and queue creation still needs reconciliation.

With BREVO_ENABLED=true the API registers one recurring restaurant-notifications scan every ten minutes by stable ID. The scanner enumerates active/trial tenant IDs only. Hangfire creates a scope per invocation. RunTenant and Deliver initialize ITenantContext before querying scoped records. Once per local date at or after SendHour the tenant job expires rewards, issues birthday rewards and schedules exact-date expiry reminders. February 29 maps to February 28 in non-leap years. A daily checkpoint follows success. Each scan recovers up to 500 due rows. No automatic backfill of missed calendar days occurs. Usage rolls over by local month without a counter reset.

PostgreSQL transaction advisory locks serialize per-tenant queue insertion and quota reservation. Unique indexes guard concurrent scans and birthday issuance. Dispatch rechecks consent, suppression, eligibility, feedback, quiet hours, weekly frequency and plan quota before committing Sending. HTTP runs outside the transaction. An abandoned reservation older than five minutes becomes Unknown. Test doubles use SQLite and Hangfire.InMemory. [Provider policy and limitations](../integrations/brevo-integration.md) describe recovery.

The restaurant_jobs schema isolates Hangfire. Queue and schedule polling default to 60 seconds with 30 minutes of invisibility. Configure Hangfire:PollSeconds and Hangfire:InvisibilityMinutes. Polls and heartbeats can prevent Neon autosuspend. Disable the worker when idle if delayed processing is acceptable. To split out a worker, keep storage and client registration in the API, move AddHangfireServer and recurring registration to a separately deployed host with the same DI registrations, database, keys, tenant filters and job assembly versions. Keep producer and consumer dry-run settings consistent.

The /admin/hangfire dashboard requires an authenticated SuperAdmin bearer principal on every request. Development additionally requires loopback. Production requires HANGFIRE_DASHBOARD_ENABLED=true. Keep behind restricted ingress with authenticated header forwarding, never URL tokens. The dashboard is absent when jobs are disabled.
