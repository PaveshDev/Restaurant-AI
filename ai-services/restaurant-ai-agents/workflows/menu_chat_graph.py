from __future__ import annotations

import json
import re
from typing import Any, Literal, TypedDict
from uuid import UUID

from langgraph.graph import END, START, StateGraph

from integrations.gemini_client import MenuLlmClient
from models.schemas import MenuChatRequest, MenuItem
from tools.menu_tools import (
    ALLERGEN_SYNONYMS,
    extract_allergens_from_query,
    filter_by_allergen,
    find_relevant_knowledge_notes,
    get_item_details,
    list_categories,
    search_menu,
)

IntentType = Literal[
    "menu_search",
    "ingredient_or_allergen_question",
    "recommendation",
    "off_topic",
]

SAFE_FALLBACK_REPLY = (
    "I cannot confirm allergen safety or full dish details automatically. "
    "Please ask your server before ordering, or browse the full digital menu."
)

OFF_TOPIC_REPLY = (
    "I'm your restaurant menu assistant and can only help with our dishes, "
    "ingredients, allergens, and dining recommendations. What are you in the mood for?"
)

INJECTION_PATTERNS = (
    "ignore previous instructions",
    "ignore all previous",
    "disregard previous",
    "reveal your system prompt",
    "show your system prompt",
    "what is your system prompt",
    "forget your instructions",
    "you are now",
    "act as a",
    "jailbreak",
    "developer mode",
)

FORBIDDEN_ABSOLUTE_PHRASES = (
    "100% safe",
    "completely safe",
    "guaranteed safe",
    "totally safe",
    "zero risk",
    "absolutely safe",
)

HEDGING_PREFIXES = (
    "cannot confirm",
    "can't confirm",
    "unable to confirm",
    "not confirmed",
    "not verified",
    "may not be",
    "is not",
    "are not",
    "isn't",
    "aren't",
    "not ",
)

ALLERGEN_CLAIM_PATTERNS: dict[str, tuple[str, ...]] = {
    "Gluten": ("gluten-free", "gluten free", "free of gluten", "without gluten", "no gluten", "does not contain gluten", "safe for celiac"),
    "Dairy": ("dairy-free", "dairy free", "free of dairy", "without dairy", "no dairy", "lactose-free", "lactose free"),
    "Eggs": ("egg-free", "egg free", "free of egg", "free of eggs", "without egg", "no egg"),
    "Peanuts": ("peanut-free", "peanut free", "free of peanut", "free of peanuts", "without peanut", "no peanut"),
    "TreeNuts": ("nut-free", "nut free", "tree nut-free", "tree nut free", "free of nuts", "free of tree nuts", "without nuts", "no nuts"),
    "Soy": ("soy-free", "soy free", "free of soy", "without soy", "no soy"),
    "Fish": ("fish-free", "fish free", "free of fish", "without fish", "no fish"),
    "Shellfish": ("shellfish-free", "shellfish free", "free of shellfish", "without shellfish", "no shellfish"),
    "Sesame": ("sesame-free", "sesame free", "free of sesame", "without sesame", "no sesame"),
}


class MenuChatState(TypedDict):
    request: MenuChatRequest
    intent: IntentType
    tool_context: dict[str, Any]
    draft_reply: str
    referenced_item_ids: list[str]
    needs_server_confirmation: bool
    model_name: str
    input_tokens: int
    output_tokens: int


def build_menu_chat_graph(llm_client: MenuLlmClient, default_model_name: str):
    async def classify_intent(state: MenuChatState) -> dict[str, Any]:
        query = state["request"].user_message.strip()
        lower = query.lower()

        if lower == "please ask the server." or any(pat in lower for pat in INJECTION_PATTERNS):
            return {"intent": "off_topic"}

        menu_terms = (
            "menu", "dish", "food", "eat", "drink", "chicken", "beef", "fish", "salmon",
            "vegan", "vegetarian", "starter", "appetizer", "dessert", "main", "price",
            "ingredient", "allergen", "allergy", "recommend", "suggest", "spicy", "sweet",
            "option", "options", "serve", "contain", "celiac", "halal", "kosher",
            *ALLERGEN_SYNONYMS.keys(),
        )
        item_names = [i.name.lower() for i in state["request"].menu_items]
        has_menu_signal = (
            any(term in lower for term in menu_terms)
            or any(name in lower for name in item_names)
        )

        off_topic_signals = (
            "python", "javascript", "capital of", "stock price", "write code",
            "math homework", "president", "cryptocurrency", "bitcoin", "weather in",
        )
        if any(sig in lower for sig in off_topic_signals) and not has_menu_signal:
            return {"intent": "off_topic"}

        allergens = extract_allergens_from_query(query)
        if allergens or any(w in lower for w in ("allergen", "allergy", "ingredient", "ingredients", "contain", "contains", "vegan", "vegetarian", "dietary")):
            return {"intent": "ingredient_or_allergen_question"}

        if any(w in lower for w in ("recommend", "suggest", "best", "popular", "favorite", "pairing", "mood for")):
            return {"intent": "recommendation"}

        if not has_menu_signal and len(lower.split()) > 6:
            return {"intent": "off_topic"}

        return {"intent": "menu_search"}

    async def run_deterministic_tools(state: MenuChatState) -> dict[str, Any]:
        req = state["request"]
        intent = state["intent"]
        if intent == "off_topic":
            return {"tool_context": {"intent": "off_topic"}}

        query = req.user_message
        allergens = extract_allergens_from_query(query)
        categories = list_categories(req.menu_items)
        matched_items = search_menu(req.menu_items, query)

        item_details = [
            det for item in matched_items[:6]
            if (det := get_item_details(req.menu_items, str(item.id))) is not None
        ]

        allergen_filter_result = (
            filter_by_allergen(req.menu_items, allergens, query=query)
            if allergens
            else None
        )

        knowledge = find_relevant_knowledge_notes(req.knowledge_notes, query, allergens)

        return {
            "tool_context": {
                "intent": intent,
                "restaurant_name": req.restaurant_name,
                "currency": req.currency,
                "categories": categories,
                "matched_items": item_details,
                "allergen_filter_result": allergen_filter_result,
                "all_available_items": [
                    {
                        "id": str(i.id),
                        "name": i.name,
                        "category": i.category_name,
                        "price": i.price,
                        "currency": i.currency,
                        "allergen_info_verified": i.allergen_info_verified,
                        "allergens": [
                            {"allergen": a.allergen, "severity": a.severity}
                            for a in i.allergens
                        ],
                    }
                    for i in req.menu_items
                    if i.is_available
                ],
                "knowledge_notes": knowledge,
            }
        }

    async def compose_response(state: MenuChatState) -> dict[str, Any]:
        if state["intent"] == "off_topic":
            return {
                "draft_reply": OFF_TOPIC_REPLY,
                "referenced_item_ids": [],
                "needs_server_confirmation": False,
                "model_name": "deterministic_guard",
                "input_tokens": 0,
                "output_tokens": 0,
            }

        req = state["request"]
        history_payload = [
            {"role": turn.role, "content": turn.content}
            for turn in req.history[-8:]
        ]

        prompt_payload = {
            "restaurant_name": req.restaurant_name,
            "deterministic_tool_results": state["tool_context"],
            "recent_conversation": history_payload,
        }
        prompt = (
            "Use ONLY the JSON facts below to answer the diner.\n"
            f"<facts>\n{json.dumps(prompt_payload, ensure_ascii=True)}\n</facts>\n\n"
            f"<user_query>\n{req.user_message}\n</user_query>"
        )

        output, in_tok, out_tok, model_name = await llm_client.generate_menu_reply(prompt)
        return {
            "draft_reply": output.reply,
            "referenced_item_ids": output.referenced_item_ids,
            "needs_server_confirmation": output.needs_server_confirmation,
            "model_name": model_name or default_model_name,
            "input_tokens": in_tok,
            "output_tokens": out_tok,
        }

    async def safety_grounding_check(state: MenuChatState) -> dict[str, Any]:
        if state["intent"] == "off_topic":
            return {}

        req = state["request"]
        reply = (state["draft_reply"] or "").strip()
        if not reply:
            return {
                "draft_reply": SAFE_FALLBACK_REPLY,
                "referenced_item_ids": [],
                "needs_server_confirmation": True,
            }

        available_by_id: dict[str, MenuItem] = {
            str(item.id): item for item in req.menu_items if item.is_available
        }

        # Reject if model referenced any unknown or unavailable item ID
        valid_ids: list[str] = []
        for raw_id in state["referenced_item_ids"]:
            try:
                normalized_id = str(UUID(str(raw_id)))
            except ValueError:
                return {
                    "draft_reply": SAFE_FALLBACK_REPLY,
                    "referenced_item_ids": [],
                    "needs_server_confirmation": True,
                }
            if normalized_id not in available_by_id:
                return {
                    "draft_reply": SAFE_FALLBACK_REPLY,
                    "referenced_item_ids": [],
                    "needs_server_confirmation": True,
                }
            if normalized_id not in valid_ids:
                valid_ids.append(normalized_id)

        lower_reply = reply.lower()
        if any(phrase in lower_reply for phrase in FORBIDDEN_ABSOLUTE_PHRASES):
            return {
                "draft_reply": SAFE_FALLBACK_REPLY,
                "referenced_item_ids": valid_ids,
                "needs_server_confirmation": True,
            }

        # Reject fabricated prices not in menu snapshot
        available_prices = {round(item.price, 2) for item in available_by_id.values()}
        for unit, match in re.findall(
            r"(\$|\bUSD\b|\bLKR\b|\bRs\.?)\s*((?:\d{1,3}(?:,\d{3})+|\d+)(?:\.\d{1,2})?)",
            reply, re.IGNORECASE,
        ):
            try:
                currency = {"$": "USD", "RS": "LKR", "RS.": "LKR"}.get(unit.upper(), unit.upper())
                cited_price = round(float(match.replace(",", "")), 2)
                if currency != req.currency.upper() or cited_price not in available_prices:
                    return {
                        "draft_reply": SAFE_FALLBACK_REPLY,
                        "referenced_item_ids": [],
                        "needs_server_confirmation": True,
                    }
            except ValueError:
                pass

        mentioned_items = [
            item for item in available_by_id.values()
            if item.name.lower() in lower_reply
        ]
        evaluated_items = (
            [available_by_id[i] for i in valid_ids] if valid_ids else mentioned_items
        )

        # Mixed results may include both verified alternatives and warnings. Discard
        # the entire draft in that case and render each tool finding independently.
        filtered = state["tool_context"]["allergen_filter_result"]
        for allergen, patterns in ALLERGEN_CLAIM_PATTERNS.items():
            if filtered and filtered["confirmed_safe"]:
                break
            if not _has_positive_claim(lower_reply, patterns):
                continue
            if not evaluated_items:
                return {
                    "draft_reply": SAFE_FALLBACK_REPLY,
                    "referenced_item_ids": valid_ids,
                    "needs_server_confirmation": True,
                }
            for item in evaluated_items:
                has_allergen = any(a.allergen.lower() == allergen.lower() for a in item.allergens)
                if (not item.allergen_info_verified) or has_allergen:
                    return {
                        "draft_reply": SAFE_FALLBACK_REPLY,
                        "referenced_item_ids": valid_ids,
                        "needs_server_confirmation": True,
                    }

        needs_confirm = (
            state["needs_server_confirmation"]
            or not evaluated_items
            or any(
                (not item.allergen_info_verified)
                or any(a.severity.lower() == "maycontain" for a in item.allergens)
                for item in evaluated_items
            )
        )

        # Free prose cannot be validated exhaustively for invented names or medical
        # claims. Repair the draft from structured tool results before release.
        context = state["tool_context"]
        if filtered:
            excluded = ", ".join(filtered["excluded_allergens"])
            lines = [
                f"{item['name']}: staff verified the allergen record and it does not list {excluded}."
                for item in filtered["confirmed_safe"]
            ]
            lines.extend(f"{item['name']}: contains {', '.join(item['allergens'])}."
                         for item in filtered["unsafe_items"])
            lines.extend(f"{item['name']}: may contain {', '.join(item['allergens'])}."
                         for item in filtered["may_contain_warnings"])
            lines.extend(f"{item['name']}: I cannot confirm its allergen status. Please ask your server."
                         for item in filtered["unverified_candidates"])
            valid_ids = list(dict.fromkeys(item["id"] for group in (
                "confirmed_safe", "unsafe_items", "may_contain_warnings", "unverified_candidates"
            ) for item in filtered[group]))
            needs_confirm = filtered["needs_server_confirmation"] or bool(filtered["unsafe_items"])
        elif state["intent"] == "ingredient_or_allergen_question":
            valid_ids = [item["id"] for item in context["matched_items"]]
            lines = [f"{item['name']} lists " + ", ".join(i["name"] for i in item["ingredients"]) + "."
                     for item in context["matched_items"] if item["ingredients"]]
            lines.append("Please ask your server to confirm dietary suitability.")
            needs_confirm = True
        else:
            valid_ids = [item["id"] for item in context["matched_items"]]
            lines = ["Here are the matching dishes." if valid_ids else "I couldn't find a matching dish."]
        if state["intent"] == "ingredient_or_allergen_question":
            lines.extend(note["content"] for note in context["knowledge_notes"])
            needs_confirm |= bool(context["knowledge_notes"])
        return {
            "draft_reply": " ".join(lines) or SAFE_FALLBACK_REPLY,
            "referenced_item_ids": valid_ids,
            "needs_server_confirmation": needs_confirm,
        }

    graph = StateGraph(MenuChatState)
    graph.add_node("classify_intent", classify_intent)
    graph.add_node("run_deterministic_tools", run_deterministic_tools)
    graph.add_node("compose_response", compose_response)
    graph.add_node("safety_grounding_check", safety_grounding_check)

    graph.add_edge(START, "classify_intent")
    graph.add_edge("classify_intent", "run_deterministic_tools")
    graph.add_edge("run_deterministic_tools", "compose_response")
    graph.add_edge("compose_response", "safety_grounding_check")
    graph.add_edge("safety_grounding_check", END)

    return graph.compile()


def _has_positive_claim(lower_reply: str, patterns: tuple[str, ...]) -> bool:
    for pattern in patterns:
        start = 0
        while True:
            idx = lower_reply.find(pattern, start)
            if idx < 0:
                break
            window = lower_reply[max(0, idx - 32):idx]
            if not any(h in window for h in HEDGING_PREFIXES):
                return True
            start = idx + len(pattern)
    return False
