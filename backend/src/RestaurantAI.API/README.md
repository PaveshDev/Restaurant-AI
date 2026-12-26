# RestaurantAI.API

ASP.NET Core 8 Web API entry point following Clean Architecture.

## Dependency Direction

- `API` -> `Application` -> `Domain`
- `Infrastructure` -> `Application` + `Domain`
- `API` references `Infrastructure` strictly in `Extensions/ServiceCollectionExtensions.cs` as the DI composition root.

## Multi-Tenancy & Security

- `Middleware/TenantResolutionMiddleware.cs` extracts tenant identity from verified JWT claims (`tenant_id`) for authenticated users, never trusting client headers over verified claims.
- Secrets (`DATABASE_URL`, `JWT_SECRET`, `GEMINI_API_KEY`, `BREVO_API_KEY`) must be injected via environment variables or user-secrets, never committed in `appsettings.json`.
