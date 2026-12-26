# RestaurantAI

See the [deployment guide](docs/deployment/README.md) for Render, Vercel and Netlify settings, database setup and guest QR checks.

[Part 6 manual testing and Docker sandbox](docs/development/part6.md) · [API routes](docs/api/README.md) · [Launch checklist](docs/development/development-roadmap.md)

**AI-Powered Restaurant Customer Retention & Loyalty Automation Platform**

RestaurantAI is a commercial, multi-tenant SaaS platform that enables restaurants to capture customer profiles via QR codes, serve interactive digital menus with an AI conversational assistant, accept orders, run automated loyalty and referral programs, trigger lifecycle SMS/email campaigns, collect Google reviews, and track retention and revenue analytics.

A central SaaS administration plane (`SuperAdmin`) manages all tenant environments, subscription plans, and platform-wide usage.

---

## Technology Stack

| Layer | Technologies |
| --- | --- |
| **Frontend** | React 19, TypeScript, Vite, Tailwind CSS, React Router, TanStack Query, Axios, Zustand |
| **Backend** | ASP.NET Core 8 Web API (C#), Clean Architecture, Entity Framework Core, JWT Auth, RBAC, SignalR |
| **Database** | PostgreSQL (Neon PostgreSQL in cloud, `pgvector` for RAG embeddings), EF Core Migrations |
| **AI & Agents** | Google Gemini API (Google AI Studio), LangGraph agent orchestration, Python FastAPI service, RAG |
| **Messaging** | Brevo Transactional SMS API, Brevo Transactional Email API |
| **Background Jobs** | Hangfire (PostgreSQL storage) for birthday promos, reward expiration reminders, and notifications |
| **Infrastructure** | Docker, Docker Compose, GitHub Actions CI, environment-based configuration |

---

## Prerequisites

- **Node.js** 20+ and **npm** 10+
- **.NET SDK** 8.0+
- **Python** 3.11+
- **PostgreSQL** 16+ (with `pgvector` extension) or a **Neon PostgreSQL** project
- **Docker** & **Docker Compose** (optional, for containerized local stack)

---

## Folder Structure

```text
RestaurantAI/
├── frontend/                   # React + TypeScript + Vite SPA
├── backend/                    # ASP.NET Core 8 Clean Architecture solution
│   ├── RestaurantAI.sln
│   ├── src/
│   │   ├── RestaurantAI.API/
│   │   ├── RestaurantAI.Application/
│   │   ├── RestaurantAI.Domain/
│   │   └── RestaurantAI.Infrastructure/
│   └── tests/
│       ├── RestaurantAI.UnitTests/
│       ├── RestaurantAI.IntegrationTests/
│       └── RestaurantAI.ArchitectureTests/
├── ai-services/
│   └── restaurant-ai-agents/   # Python LangGraph + Gemini + RAG microservice
├── infrastructure/             # Dockerfiles, deployment, monitoring, CI helpers
├── docs/                       # System, DB, AI, Brevo, API, and roadmap docs
├── scripts/                    # Setup, database, and developer automation scripts
├── .github/workflows/          # GitHub Actions CI workflows
├── .env.example                # Environment variable template
├── docker-compose.yml          # Multi-service local orchestration
└── LICENSE
```

---

## Local Development Setup

### 1. Configure Environment Variables

Install the AI worker requirements in its virtual environment, then run the private setup from the project root. The API in Development, EF tools, Python worker and Docker Compose use the root `.env`. The frontend uses a separate file for public URLs.

```bash
python scripts/development/configure-local.py
```

### 2. Required Environment Variables

| Variable | Description |
| --- | --- |
| `DATABASE_URL` | Npgsql connection string. The setup prompt also accepts a Neon URI. Leave empty to use local PostgreSQL with the generated password. |
| `JWT_SECRET` | Symmetric signing key for JWT access tokens (min 32 chars) |
| `GEMINI_API_KEY` | Google AI Studio / Gemini API key |
| `BREVO_API_KEY` | Regular Brevo API key for SMS and email |
| `BREVO_SMS_SENDER` | Registered Brevo alphanumeric/phone SMS sender ID |
| `FRONTEND_URL` | Frontend origin URL for CORS and redirect links (default `http://localhost:5173`) |
| `BACKEND_URL` | Backend API base URL (default `http://localhost:5000`) |

---

## Running Instructions

### Backend (ASP.NET Core API)

```bash
cd backend
dotnet restore RestaurantAI.sln
dotnet build RestaurantAI.sln
dotnet run --project src/RestaurantAI.API/RestaurantAI.API.csproj
```

### Frontend (React + Vite)

```bash
cd frontend
npm install
npm run dev
```

### AI Services (Python + LangGraph)

```bash
cd ai-services/restaurant-ai-agents
python -m venv .venv
# Windows: .venv\Scripts\activate | Linux/macOS: source .venv/bin/activate
pip install -r requirements.txt
```

### Docker Compose (Full Stack)

```bash
docker compose up --build
```

---

## Architecture Documentation

- [System Architecture](docs/architecture/system-architecture.md)
- [Database Design](docs/database/database-design.md)
- [AI Architecture](docs/ai/ai-architecture.md)
- [Brevo Integration](docs/integrations/brevo-integration.md)
- [Development Roadmap](docs/development/development-roadmap.md)

## Part 5 - Automated guest messaging

Follow [persistent local configuration and manual migrations](docs/development/local-messaging.md). From the repository root run `python scripts/development/configure-local.py` privately. After applying migrations and enabling the dry-run worker, launch `./scripts/development/run-local.ps1` or `bash scripts/development/run-local.sh`. Owners and managers can open /messaging. Use the [Brevo checklist](docs/integrations/brevo-integration.md) before live tests. No real sending is enabled by default.
