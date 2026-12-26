# RestaurantAI.Domain

Core domain layer with zero external or project dependencies.

## Structure

- `Common/`: `BaseEntity`, `ITenantEntity`, `TenantBaseEntity` for multi-tenant ownership enforcement.
- `Entities/`: Domain entities grouped by module (Identity, SaaS, Customer, Menu, Ordering, Loyalty, Referral, Marketing, Communication, Reviews, AI, Analytics).
- `Enums/`: Domain enumerations including `UserRole`.
- `ValueObjects/`: Immutable domain value types.
- `Events/`: Domain events raised by aggregate roots.
- `Exceptions/`: `DomainException`, `TenantAccessException`, and module-specific exceptions.
