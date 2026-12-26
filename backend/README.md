# RestaurantAI Backend

See [Part 6](../docs/development/part6.md) for sandbox preparation, local SuperAdmin provisioning, EF migration review, the PostgreSQL journey and backup checks.

ASP.NET Core 8 Web API structured with **Clean Architecture** and strict **multi-tenant isolation**.

## Solution Structure

- `src/RestaurantAI.Domain`: Enterprise entities, value objects, enums (`UserRole`), domain events, and `ITenantEntity` contract. Zero project dependencies.
- `src/RestaurantAI.Application`: Use-case feature slices, DTOs, FluentValidation/validators, `ITenantContext`, and `IApplicationDbContext`. Depends only on `Domain`.
- `src/RestaurantAI.Infrastructure`: EF Core (`Npgsql` for PostgreSQL/Neon), global query filters, JWT/RBAC identity, Hangfire background jobs, Brevo SMS/Email adapters, Gemini/RAG clients. Depends on `Application` and `Domain`.
- `src/RestaurantAI.API`: Controllers, SignalR hubs, `TenantResolutionMiddleware`, Swagger/OpenAPI, and composition root.
- `tests/`: Unit, Integration, and Clean Architecture boundary tests.

## Commands

```bash
dotnet restore RestaurantAI.sln
dotnet build RestaurantAI.sln
dotnet run --project src/RestaurantAI.API/RestaurantAI.API.csproj
dotnet test RestaurantAI.sln
```

## Part 4

Set DATABASE_URL to an Npgsql connection string and supply JWT_SECRET, AI_SERVICE_URL and AI_SERVICE_API_KEY via the environment. Run from backend after reviewing the target database.

```powershell
dotnet ef database update Part4_OrdersFeedback --project src/RestaurantAI.Infrastructure --startup-project src/RestaurantAI.API
dotnet run --project src/RestaurantAI.API --urls http://localhost:5000
```

Development seeds sample orders only for the Olive & Vine demo restaurant with an empty order history. The application leaves migrations to the operator.

## Part 5 - Messaging API

See [local setup](../docs/development/local-messaging.md) for Development user-secrets, manual migrations, Hangfire and the manual-only smoke test. The scheduler persists work in the application database. Set BREVO_ENABLED=true after migration to run the server in dry-run. Real sends additionally require Notifications:DryRun=false and valid sender configuration.

Owner and manager JWTs authorize GET/PUT /api/notifications/settings, GET /api/notifications/usage and GET /api/notifications with page (one-based, 30 rows), type, channel, status and date (UTC). GET /api/notification-templates lists defaults and overrides. PUT saves one template. POST to its /preview or /test-send subpath for a sample or a rate-limited allowlisted test. Verification uses QR signup only.

POST /api/public/scan/{qrToken}/otp accepts phone and explicit consent. When enabled, scan info adds requirePhoneVerification and signup requires verificationCode. The flag is omitted when false. GET/POST /api/public/unsubscribe/{token} handles confirmation. POST /api/webhooks/brevo authenticates a separate bearer secret. See [Brevo integration](../docs/integrations/brevo-integration.md).
