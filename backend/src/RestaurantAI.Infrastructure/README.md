# RestaurantAI.Infrastructure

Infrastructure implementations for `RestaurantAI.Application` interfaces and external integrations.

## Structure

- `Persistence/`: EF Core `ApplicationDbContext` (PostgreSQL / Neon), entity configurations, migrations, and seeders.
- `Identity/`: `TenantContext`, JWT authentication, and RBAC authorization handlers.
- `AI/`: Google Gemini client, agent bridge, RAG knowledge indexer, and prompt management.
- `Messaging/Brevo/`: Brevo Transactional SMS, Email, and Marketing integration.
- `BackgroundJobs/`: Hangfire recurring and scheduled tenant-aware jobs (birthdays, reward expiration, notifications).
- `Repositories/` & `Services/`: Data access and infrastructure service implementations.
- `QRCode/`, `Payments/`, `Storage/`: Specialized adapters.
