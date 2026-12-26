# RestaurantAI.Application

Application business logic layer depending strictly on `RestaurantAI.Domain`.

## Structure

- `Interfaces/`: Abstractions for persistence (`IApplicationDbContext`), tenant context (`ITenantContext`), AI, messaging, and storage.
- `DTOs/`: Request and response contracts shared across endpoints.
- `Features/`: Vertical feature modules (Authentication, Restaurants, Customers, Menu, AI, Orders, Loyalty, Rewards, Referrals, Campaigns, Notifications, Reviews, Analytics, Subscriptions).
- `Validators/`: Input validation rules.
- `Common/`: Cross-cutting application helpers and DI registration.
