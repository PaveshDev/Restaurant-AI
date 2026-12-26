# Restaurant AI Agents Service

Stateless Python FastAPI + LangGraph + Google Gemini service for RestaurantAI's menu chat assistant.

## Architecture (Part 3)

- **Zero Database Access**: Receives the tenant-scoped menu snapshot, active kitchen/allergen knowledge notes, and recent history per request from `RestaurantAI.API`.
- **Shared-Secret Auth**: `POST /v1/menu-chat` requires the `X-Api-Key` header matching `AI_SERVICE_API_KEY`.
- **LangGraph Flow (`workflows/menu_chat_graph.py`)**:
  1. `classify_intent` (`menu_search`, `ingredient_or_allergen_question`, `recommendation`, `off_topic` / prompt-injection defense)
  2. `run_deterministic_tools` (`tools/menu_tools.py`: `search_menu`, `filter_by_allergen`, `get_item_details`, `list_categories`)
  3. `compose_response` (`integrations/gemini_client.py` using `GEMINI_API_KEY` + `GEMINI_MODEL`)
  4. `safety_grounding_check` (rejects unverified allergen-free claims, absolute safety claims, unknown dish IDs, and fabricated prices)

## Setup & Local Run

Set `GEMINI_MODEL`, `GEMINI_API_KEY`, and `AI_SERVICE_API_KEY` in the worker environment. Set the identical shared service key on the .NET API. The public output uses deterministic facts after checking the Gemini draft.

```bash
cd ai-services/restaurant-ai-agents
python -m venv .venv
.venv\Scripts\activate  # Linux/macOS: source .venv/bin/activate
pip install -r requirements.txt
uvicorn main:app --host 127.0.0.1 --port 8000
```

## Testing

```bash
# Unit & API tests (Gemini mocked, no network required)
pytest

# Optional manual golden evaluation against a real GEMINI_API_KEY (not run in CI)
python -m tests.golden_eval
```

## Local development

The [shared launcher](../../docs/development/local-messaging.md) uses this module's ignored .env for GEMINI_MODEL, GEMINI_API_KEY and AI_SERVICE_API_KEY. The last must match the API's project user-secrets. Messaging runs in .NET. The AI service never needs Brevo credentials.
