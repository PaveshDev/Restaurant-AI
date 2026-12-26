# AI Architecture

RestaurantAI combines **Google Gemini** (via Google AI Studio), a stateless **LangGraph** workflow service (`ai-services/restaurant-ai-agents`), and deterministic .NET safety guardrails to deliver grounded, tenant-isolated AI menu assistance.

---

## 1. End-to-End Menu Chat Flow (Part 3)

1. A diner scans a table QR code, lands on `/scan/:qrToken` (deal capture/decline), and proceeds to `/scan/:qrToken/chat` when `AiAssistantEnabled` is true (or falls back to `/scan/:qrToken/menu`).
2. `RestaurantAI.API` (`POST /api/public/scan/{qrToken}/chat`) resolves `TenantId`, `RestaurantId`, and `RestaurantTableId` strictly server-side from `qrToken` and enforces forwarded-header IP + per-token rate limits.
3. `ChatService` validates the message (max 500 chars), checks `AiAssistantEnabled` and the tenant's daily message budget (`DailyAiMessageLimit`), creates/validates `AIConversation` scoped to both `TenantId` and `RestaurantTableId`, and fetches the menu snapshot via `IMenuRetriever`.
4. `IMenuKnowledgeProvider` (`MemoryCachedMenuKnowledgeProvider`) caches the compact tenant menu + active `RestaurantKnowledge` notes per tenant/branch with a 2-minute TTL and invalidates immediately on menu or knowledge updates.
5. `AiAssistantHttpClient` calls `POST /v1/menu-chat` on the internal-only Python FastAPI service with `X-Api-Key` (`AI_SERVICE_API_KEY`). **Zero customer PII** (names, phones, emails) is stored in `AIMessage` or sent to Gemini.
6. The LangGraph graph executes:
   - `classify_intent`: routes into `menu_search`, `ingredient_or_allergen_question`, `recommendation`, or `off_topic` (including prompt-injection deflections).
   - `run_deterministic_tools`: executes `list_categories`, `search_menu`, `filter_by_allergen`, `get_item_details`, and `find_relevant_knowledge_notes` over the supplied structured menu data.
   - `compose_response`: invokes Gemini (`GEMINI_MODEL`) with strict JSON output (`reply`, `referenced_item_ids`, `needs_server_confirmation`).
   - `safety_grounding_check`: rejects invented item IDs, fabricated prices, absolute safety phrases, or unsupported allergen-free claims.
7. `ChatService` runs the C# `MenuSafetyGuard` as a second defense-in-depth gate, persists `AIMessage` + `AIUsageLog`, and returns `PublicChatResponse` with dish cards constructed strictly from database records.

---

## 2. Allergen Safety Policy

The API projects customer input onto a fixed intent vocabulary and restaurant menu terms before persistence or inference. On reload the customer sees this normalized question. The Python output gate repairs successful drafts using structured lookup results, and includes relevant kitchen notes with ingredient and allergen answers. Dietary suitability requires server confirmation when structured facts are missing.

Configure `TRUSTED_PROXY_IPS` with the comma-separated IP addresses of your reverse proxies. Compose gives the Python container outbound network access to Gemini without publishing a port to the host.

- **Verification Gate**: `MenuItem.AllergenInfoVerified` defaults to `false` (and tracks `AllergenVerifiedByUserId` / `AllergenVerifiedAtUtc`). The assistant may only confirm a dish is free of an allergen when `AllergenInfoVerified == true` **and** neither `Contains` nor `MayContain` lists that allergen.
- **May-Contain & Kitchen Notes**: `MayContain` warnings and relevant `RestaurantKnowledge` notes (e.g., shared fryer cross-contact) are always surfaced and trigger `needsServerConfirmation = true`.
- **No Absolute Claims**: Phrases like `"100% safe"`, `"completely safe"`, or `"guaranteed safe"` are blocked by both Python and C# guards.
- **Persistent Disclaimer & Fallback**: The chat UI displays a persistent allergen disclaimer and automatically falls back to `/scan/:qrToken/menu` if AI is disabled, quota is exceeded, or the AI service is unavailable.

---

## 3. RAG Upgrade Path (Future Part 5/6)

- In Part 3, `IMenuRetriever` (`DefaultMenuRetriever`) returns the full tenant menu snapshot, which is fast and lossless for typical restaurant menus without operating a vector database.
- When larger knowledge bases or semantic FAQ retrieval are needed, a `pgvector` implementation of `IMenuRetriever` can replace `DefaultMenuRetriever` behind the same `IMenuRetriever` boundary without changing `ChatService`, the API controllers, or the Python stateless service.
