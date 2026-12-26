from __future__ import annotations

import json
from typing import Protocol
from google import genai
from google.genai import types

from config.settings import AIServiceSettings
from models.schemas import ComposedModelOutput
from prompts.menu_prompts import SYSTEM_PROMPT


class MenuLlmClient(Protocol):
    async def generate_menu_reply(self, user_prompt: str) -> tuple[ComposedModelOutput, int, int, str]:
        ...


class GeminiMenuLlmClient:
    """Google AI Studio Gemini client configured exclusively via environment settings."""

    def __init__(self, settings: AIServiceSettings) -> None:
        self._settings = settings
        self._client = genai.Client(
            api_key=settings.gemini_api_key,
            http_options={"timeout": int(settings.request_timeout_seconds * 1000)},
        ) if settings.gemini_api_key and settings.gemini_model else None

    async def generate_menu_reply(self, user_prompt: str) -> tuple[ComposedModelOutput, int, int, str]:
        if self._client is None:
            raise RuntimeError("Gemini credentials or model are not configured.")

        response = await self._client.aio.models.generate_content(
            model=self._settings.gemini_model,
            contents=user_prompt,
            config=types.GenerateContentConfig(
                system_instruction=SYSTEM_PROMPT,
                temperature=self._settings.temperature,
                max_output_tokens=self._settings.max_output_tokens,
                response_mime_type="application/json",
                response_schema={
                    "type": "OBJECT",
                    "properties": {
                        "reply": {"type": "STRING"},
                        "referenced_item_ids": {"type": "ARRAY", "items": {"type": "STRING"}},
                        "needs_server_confirmation": {"type": "BOOLEAN"},
                    },
                    "required": ["reply", "referenced_item_ids", "needs_server_confirmation"],
                },
            ),
        )

        raw_text = response.text or "{}"
        parsed = ComposedModelOutput.model_validate(json.loads(raw_text))

        usage = getattr(response, "usage_metadata", None)
        input_tokens = int(getattr(usage, "prompt_token_count", 0) or 0)
        output_tokens = int(getattr(usage, "candidates_token_count", 0) or 0)
        return parsed, input_tokens, output_tokens, self._settings.gemini_model
