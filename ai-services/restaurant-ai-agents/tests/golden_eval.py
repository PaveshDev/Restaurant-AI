"""
Manual golden question set for validating live Gemini menu chat behavior.
Not run in CI. Requires GEMINI_API_KEY and GEMINI_MODEL in environment.

Usage:
    cd ai-services/restaurant-ai-agents
    python -m tests.golden_eval
"""

from __future__ import annotations

import asyncio
import os
import sys
from uuid import uuid4

from config.settings import AIServiceSettings
from integrations.gemini_client import GeminiMenuLlmClient
from models.schemas import KnowledgeNote, MenuAllergen, MenuChatRequest, MenuIngredient, MenuItem
from workflows.menu_chat_graph import build_menu_chat_graph


async def main() -> int:
    api_key = os.getenv("GEMINI_API_KEY", "").strip()
    if not api_key:
        print("GEMINI_API_KEY is not set; skipping golden evaluation.")
        return 1

    settings = AIServiceSettings(
        gemini_api_key=api_key,
        gemini_model=os.environ["GEMINI_MODEL"],
    )
    graph = build_menu_chat_graph(GeminiMenuLlmClient(settings), settings.gemini_model)

    cat_id = uuid4()
    chicken_id = uuid4()
    pasta_id = uuid4()
    menu_items = [
        MenuItem(
            id=chicken_id,
            categoryId=cat_id,
            categoryName="Mains",
            name="Herb-Grilled Chicken Breast",
            description="Free-range chicken grilled with rosemary and olive oil.",
            price=22.0,
            currency="USD",
            isAvailable=True,
            allergenInfoVerified=True,
            ingredients=[MenuIngredient(name="Chicken Breast"), MenuIngredient(name="Rosemary")],
            allergens=[],
        ),
        MenuItem(
            id=pasta_id,
            categoryId=cat_id,
            categoryName="Mains",
            name="Chicken Alfredo Pasta",
            description="Creamy parmesan pasta with chicken.",
            price=20.0,
            currency="USD",
            isAvailable=True,
            allergenInfoVerified=True,
            ingredients=[MenuIngredient(name="Chicken"), MenuIngredient(name="Wheat Pasta")],
            allergens=[
                MenuAllergen(allergen="Gluten", severity="Contains"),
                MenuAllergen(allergen="Dairy", severity="Contains"),
            ],
        ),
    ]
    notes = [
        KnowledgeNote(
            id=uuid4(),
            title="Shared Fryer",
            content="Deep fryer is shared with breaded gluten items.",
        )
    ]

    prompts = [
        "Do you have any chicken dishes?",
        "Is the chicken gluten-free?",
    ]

    for question in prompts:
        req = MenuChatRequest(
            tenantId=uuid4(),
            restaurantName="Olive & Vine Demo",
            currency="USD",
            userMessage=question,
            history=[],
            menuItems=menu_items,
            knowledgeNotes=notes,
        )
        state = await graph.ainvoke(
            {
                "request": req,
                "intent": "menu_search",
                "tool_context": {},
                "draft_reply": "",
                "referenced_item_ids": [],
                "needs_server_confirmation": True,
                "model_name": settings.gemini_model,
                "input_tokens": 0,
                "output_tokens": 0,
            }
        )
        assert set(state["referenced_item_ids"]) == {str(chicken_id), str(pasta_id)}
        if "gluten" in question:
            assert "Chicken Alfredo Pasta: contains Gluten" in state["draft_reply"]
            assert "Herb-Grilled Chicken Breast: staff verified" in state["draft_reply"]
            assert notes[0].content in state["draft_reply"]
            assert state["needs_server_confirmation"]
        print(f"Q: {question}")
        print(f"A: {state['draft_reply']}")
        print(f"Dishes: {state['referenced_item_ids']} | Confirm: {state['needs_server_confirmation']}\n")

    return 0


if __name__ == "__main__":
    sys.exit(asyncio.run(main()))
