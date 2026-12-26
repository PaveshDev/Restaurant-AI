# RestaurantAI Frontend

Staff use /loyalty, /insights and /staff. The platform console is /platform. Guest links use /refer/:token, /wallet/:token and /access/:token. Password recovery starts at /reset. See the [manual walkthrough](../docs/development/part6.md).

React + TypeScript + Vite single-page application serving:

- **Customer Experience**: QR-code menu discovery, AI conversational menu assistant, ordering, loyalty wallet, and feedback submission.
- **Restaurant Portal**: Multi-tenant dashboard for owners, managers, and staff to manage menus, orders, customers, loyalty programs, campaigns, and analytics.
- **SaaS Admin Console**: Central administration for tenants, subscriptions, and platform monitoring.

## Stack

- React 19 + TypeScript
- Vite 6
- Tailwind CSS v4
- React Router
- TanStack Query
- Axios
- Zustand

## Architecture

Feature-sliced modular layout under `src/features/*`, shared UI primitives under `src/components/*`, API client in `src/api/`, and client state stores in `src/store/`.

## Commands

```bash
npm install
npm run dev
npm run build
npm run typecheck
```

## Part 4

Run npm install and npm run dev. Use /scan/{qrToken}/cart and /order/{trackingToken} for checkout and tracking. Staff use /orders, /orders/history and /feedback. SignalR connects to /hubs/orders on the API origin. Configure the Google review link in Overview.

## Part 5 - Guest messaging

Owners and managers use /messaging for usage, automation settings, template previews, allowlisted tests and masked history. The server reports dry-run. Verification is opt-in per restaurant. QR signup requests SMS only after explicit action. The API serves the mobile unsubscribe page without requiring JavaScript. Keep frontend/.env limited to public Vite variables. See [local setup](../docs/development/local-messaging.md).
