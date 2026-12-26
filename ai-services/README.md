# RestaurantAI AI Services

Stateless LangGraph + Google Gemini microservices powering conversational menu assistance with deterministic allergen guardrails.

## Services

- [restaurant-ai-agents](./restaurant-ai-agents/README.md): FastAPI + LangGraph + Google Gemini menu assistant service (`POST /v1/menu-chat`), secured via `X-Api-Key` on an internal-only Docker network with zero database access.
