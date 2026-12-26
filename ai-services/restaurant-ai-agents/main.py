from __future__ import annotations

import logging
import secrets
import time
from uuid import UUID

from fastapi import FastAPI, Header, HTTPException, status

from config.settings import AIServiceSettings, get_settings
from integrations.gemini_client import GeminiMenuLlmClient, MenuLlmClient
from models.schemas import MenuChatRequest, MenuChatResponse
from workflows.menu_chat_graph import build_menu_chat_graph

logger = logging.getLogger("restaurantai.ai_service")


def create_app(
    settings: AIServiceSettings | None = None,
    llm_client: MenuLlmClient | None = None,
) -> FastAPI:
    active_settings = settings or get_settings()
    logging.basicConfig(level=getattr(logging, active_settings.log_level.upper(), logging.INFO))

    client = llm_client or GeminiMenuLlmClient(active_settings)
    compiled_graph = build_menu_chat_graph(client, active_settings.gemini_model)

    app = FastAPI(
        title="RestaurantAI Menu Assistant Service",
        version="1.0.0",
        docs_url=None,
        redoc_url=None,
    )

    @app.get("/health")
    async def health() -> dict[str, str]:
        return {"status": "ok"}

    @app.post("/v1/menu-chat", response_model=MenuChatResponse)
    async def menu_chat(
        request: MenuChatRequest,
        x_api_key: str | None = Header(default=None, alias="X-Api-Key"),
    ) -> MenuChatResponse:
        expected_key = active_settings.ai_service_api_key
        if not expected_key:
            raise HTTPException(
                status_code=status.HTTP_503_SERVICE_UNAVAILABLE,
                detail="AI service authentication key is not configured.",
            )

        if not x_api_key or not secrets.compare_digest(x_api_key, expected_key):
            raise HTTPException(
                status_code=status.HTTP_401_UNAUTHORIZED,
                detail="Invalid or missing API key.",
            )

        started = time.perf_counter()
        try:
            final_state = await compiled_graph.ainvoke(
                {
                    "request": request,
                    "intent": "menu_search",
                    "tool_context": {},
                    "draft_reply": "",
                    "referenced_item_ids": [],
                    "needs_server_confirmation": True,
                    "model_name": active_settings.gemini_model,
                    "input_tokens": 0,
                    "output_tokens": 0,
                }
            )
        except Exception as exc:
            latency_ms = int((time.perf_counter() - started) * 1000)
            logger.warning(
                "Menu chat inference failed for tenant=%s latency_ms=%d error_type=%s",
                request.tenant_id,
                latency_ms,
                type(exc).__name__,
            )
            raise HTTPException(
                status_code=status.HTTP_502_BAD_GATEWAY,
                detail="AI inference failed.",
            ) from exc

        latency_ms = int((time.perf_counter() - started) * 1000)
        logger.info(
            "Menu chat completed tenant=%s intent=%s latency_ms=%d in_tokens=%d out_tokens=%d",
            request.tenant_id,
            final_state.get("intent"),
            latency_ms,
            final_state.get("input_tokens", 0),
            final_state.get("output_tokens", 0),
        )

        ref_ids = [UUID(i) for i in final_state.get("referenced_item_ids", [])]
        return MenuChatResponse(
            reply=final_state["draft_reply"],
            referenced_item_ids=ref_ids,
            needs_server_confirmation=bool(final_state.get("needs_server_confirmation", True)),
            model_name=str(final_state.get("model_name") or active_settings.gemini_model),
            input_tokens=int(final_state.get("input_tokens", 0)),
            output_tokens=int(final_state.get("output_tokens", 0)),
            latency_ms=latency_ms,
        )

    return app


app = create_app()
