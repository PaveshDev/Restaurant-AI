# Development Roadmap

Phased delivery plan for building RestaurantAI from skeleton to production multi-tenant SaaS.

---

## Phase 1: Core Multi-Tenant Foundation & Auth — **Completed**
**Dependencies**: PostgreSQL/Neon setup, EF Core baseline migrations.
- Implement SaaS & Identity entities (`Tenant`, `Restaurant`, `RestaurantBranch`, `User`, `Role`, `RefreshToken`, `SubscriptionPlan`, `Subscription`).
- Complete JWT authentication, refresh token rotation, and RBAC policies (`SuperAdmin`, `RestaurantOwner`, `RestaurantManager`, `RestaurantStaff`, `Customer`).
- Enforce `TenantResolutionMiddleware`, EF Core global query filters, and `ArchitectureTests` verifying layer boundaries.

## Phase 2: QR Table Entry, Pre-Menu Deal Capture & Digital Menu Management — **Completed**
**Dependencies**: Phase 1.
- Implement `RestaurantTable` with high-entropy QR tokens, rotation, and PNG/SVG QR generation (`QRCoder`) encoding `FRONTEND_URL + /scan/{qrToken}`.
- Implement `Customer`, append-only `CustomerConsent` per channel, `CustomerVisit`, and `CustomerReward` (`WelcomeOffer`) with cryptographically random unambiguous codes and idempotent phone deduplication.
- Implement `MenuCategory`, `MenuItem`, `MenuIngredient`, `MenuAllergen` (`Contains` / `MayContain`), and `MenuAvailability` CRUD plus public read-only menu query.
- Enforce server-side QR token tenant resolution, IP + token rate limiting on public signup, `Part2_CustomerMenuRewards` EF Core migration, and unit/integration/architecture tests.
- Build mobile-first `/scan/:qrToken` pre-menu deal & menu experience and staff portal pages (`/tables`, `/menu`, `/customers`).

## Phase 3: AI Menu Assistant (Gemini + LangGraph + RAG-Ready) — **Completed**
**Dependencies**: Phase 2 (`Menu`, `Customer`).
- Replaced hardcoded NANP phone normalization with `libphonenumber-csharp` and configurable per-restaurant `DefaultCountryCode` (`Part2_RestaurantDefaultCountryCode` migration).
- Added `MenuItem.AllergenInfoVerified`, `Restaurant` AI settings, `AIConversation`, `AIMessage`, `AIUsageLog`, and `RestaurantKnowledge` (`Part3_AiChatMenu` migration).
- Implemented `IMenuKnowledgeProvider` (short-TTL per-tenant cache + invalidation), `IMenuRetriever` (v1 full snapshot, ready for future `pgvector`), `MenuSafetyGuard`, and `ChatService`.
- Built stateless FastAPI + LangGraph + Gemini service (`ai-services/restaurant-ai-agents`) on internal Docker network (`X-Api-Key` auth, deterministic allergen tools, grounding check, prompt-injection defense).
- Built mobile-first AI Chat Menu (`/scan/:qrToken/chat`) with dish cards and staff AI Settings (`/ai-settings`) + allergen verification controls.

## Phase 4 - Ordering, kitchen updates and post-meal feedback - **Completed**

- QR carts and server-priced orders, status history, SignalR isolation, kitchen board and tracking with polling fallback.
- Private ratings and comments, staff feedback review and ungated Google invitations.
- Part4_OrdersFeedback is a manual migration. Settlement happens in the restaurant.

## Phase 5 - Automated lifecycle messaging - **Implemented**

- Welcome, delayed review, birthday rewards, expiry reminders and daily expiry.
- Consent, quotas, masked logs, templates, Brevo delivery events, Hangfire and optional SMS verification.
- [Manual deployment and live verification](local-messaging.md) remain operator steps.

## Phase 6 - Implemented for local testing

[Manual walkthrough and remaining release checks](part6.md)

- Staff redemption, loyalty points, referrals, analytics and SuperAdmin tooling.

## After Part 6 – Launch hardening and one-restaurant pilot

Allow five engineering days after Part 6 passes its acceptance tests, followed by a one-week pilot. Treat these as estimates. Start the pilot only when every pre-pilot check passes. Record the release version, test results, issues and responsible person for each check.

### Before the first live diner

- [ ] **Day 1 – PostgreSQL rehearsal.** Use a disposable Neon branch with synthetic data for two restaurants. Rehearse a clean installation and an upgrade from Part 5. Scan a QR code, sign up with a local Sri Lankan number, confirm its +94 equivalent finds the same customer, order, mark paid, redeem, check the wallet and refer a friend. Verify the referrer receives a reward only after the friend qualifies. Race two redemptions and retry payment confirmation. Confirm one redemption, one points credit and no cross-tenant access. Reconcile analytics and CSV totals against the ledger. Keep notifications in dry-run.
- [ ] **Day 2 – Docker and deployment.** Build from a clean checkout and deploy the release to staging with production settings and runtime secrets. Verify HTTPS, QR links, staff login, kitchen updates, AI responses and scheduled jobs. Run a simulated busy service, restart containers and roll back the release. Record response times, errors and any lost or duplicate orders.
- [ ] **Day 3 – Backups and monitoring.** Agree on acceptable data loss and recovery time with the restaurant. Schedule backups, restore one into an isolated database and compare orders, balances and consent history. Time the restore. Trigger a test API error and failed background job, confirm the on-call person receives both alerts and check logs for exposed credentials or customer details.
- [ ] **Day 4 – Staff password reset.** Implement the missing recovery flow. Return the same response for known and unknown addresses, rate-limit requests and issue short-lived, single-use links. Test expiry, reuse, refresh-token revocation and login with the new password through a test mailbox.
- [ ] **Day 5 – Privacy and consent.** Compare the published notice and signup screen with [the consent text](../../backend/src/RestaurantAI.Application/Features/Customers/PublicScanDtos.cs) and actual data flows. Explain reward contact storage, birthday use, separate SMS and email choices, providers, retention and where to request export or deletion. Verify that declining marketing still allows reward signup. Test SMS STOP and email unsubscribe independently, including queued reminders. Confirm the restaurant approves the notice before collecting live data.

### One-week pilot

- [ ] Start with one restaurant and one staffed shift. Train a manager and a server on the till discount, reward lookup, duplicate prevention and manual order fallback. Name a support contact and rehearse pausing QR orders and outbound messages.
- [ ] At each close, compare orders with till receipts, reconcile points and redemptions, review failed jobs and opt-outs, and collect staff feedback. Pause the affected flow immediately for missing orders, duplicate rewards, tenant data exposure or messages sent after opt-out. Retest the fix before resuming.
- [ ] Expand only after seven days of reconciled service, resolution of critical incidents and sign-off from the restaurant manager and engineering lead. If a check fails, extend the pilot and record the next review date.
