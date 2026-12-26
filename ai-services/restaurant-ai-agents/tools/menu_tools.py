from __future__ import annotations

import re
from typing import Any
from models.schemas import KnowledgeNote, MenuItem

ALLERGEN_SYNONYMS: dict[str, str] = {
    "gluten": "Gluten",
    "wheat": "Gluten",
    "celiac": "Gluten",
    "dairy": "Dairy",
    "milk": "Dairy",
    "lactose": "Dairy",
    "cheese": "Dairy",
    "egg": "Eggs",
    "eggs": "Eggs",
    "peanut": "Peanuts",
    "peanuts": "Peanuts",
    "tree nut": "TreeNuts",
    "tree nuts": "TreeNuts",
    "nut": "TreeNuts",
    "nuts": "TreeNuts",
    "almond": "TreeNuts",
    "walnut": "TreeNuts",
    "cashew": "TreeNuts",
    "soy": "Soy",
    "soybean": "Soy",
    "fish": "Fish",
    "shellfish": "Shellfish",
    "shrimp": "Shellfish",
    "crab": "Shellfish",
    "lobster": "Shellfish",
    "sesame": "Sesame",
    "tahini": "Sesame",
}


def extract_allergens_from_query(query: str) -> list[str]:
    lower = query.lower()
    found: list[str] = []
    for keyword, canonical in ALLERGEN_SYNONYMS.items():
        if re.search(rf"\b{re.escape(keyword)}\b", lower) and canonical not in found:
            found.append(canonical)
    return found


def list_categories(menu_items: list[MenuItem]) -> list[str]:
    seen: list[str] = []
    for item in menu_items:
        if item.is_available and item.category_name not in seen:
            seen.append(item.category_name)
    return seen


def search_menu(menu_items: list[MenuItem], query: str) -> list[MenuItem]:
    available = [item for item in menu_items if item.is_available]
    tokens = [
        t for t in re.findall(r"[a-z0-9]+", query.lower())
        if len(t) >= 3 and t not in {
            "the", "and", "for", "with", "any", "have", "you", "your", "are",
            "what", "does", "dish", "dishes", "menu", "options", "option",
            "free", "safe", "without", "contain", "contains", "something",
            "recommend", "please", "can", "could", "would", "there", "is",
        }
    ]
    if not tokens:
        return available

    scored: list[tuple[int, MenuItem]] = []
    for item in available:
        haystack = " ".join([
            item.name,
            item.category_name,
            item.description or "",
            " ".join(ing.name for ing in item.ingredients),
        ]).lower()
        score = sum(1 for tok in tokens if tok in haystack)
        if score > 0:
            scored.append((score, item))

    scored.sort(key=lambda pair: (-pair[0], pair[1].name))
    return [item for _, item in scored]


def filter_by_allergen(
    menu_items: list[MenuItem],
    exclude_allergens: list[str],
    query: str | None = None,
) -> dict[str, Any]:
    """
    Deterministic allergen filter.
    An item is placed in `confirmed_safe` ONLY if `allergen_info_verified` is True
    AND none of `exclude_allergens` appear in Contains or MayContain.
    Unverified items are NEVER reported as safe/allergen-free.
    """
    candidates = search_menu(menu_items, query) if query else [i for i in menu_items if i.is_available]
    if not candidates and query:
        candidates = [i for i in menu_items if i.is_available]

    excluded_set = {a.lower() for a in exclude_allergens}
    confirmed_safe: list[MenuItem] = []
    unverified_candidates: list[MenuItem] = []
    may_contain_warnings: list[dict[str, Any]] = []
    unsafe_items: list[dict[str, Any]] = []

    for item in candidates:
        matching_allergens = [
            a for a in item.allergens if a.allergen.lower() in excluded_set
        ]

        if matching_allergens:
            contains = [a for a in matching_allergens if a.severity.lower() == "contains"]
            may_contain = [a for a in matching_allergens if a.severity.lower() == "maycontain"]
            if contains:
                unsafe_items.append({
                    "id": str(item.id),
                    "name": item.name,
                    "reason": "contains",
                    "allergens": [a.allergen for a in contains],
                })
            if may_contain:
                may_contain_warnings.append({
                    "id": str(item.id),
                    "name": item.name,
                    "allergens": [a.allergen for a in may_contain],
                    "notes": [a.notes for a in may_contain if a.notes],
                })
            continue

        if not item.allergen_info_verified:
            unverified_candidates.append(item)
            continue

        confirmed_safe.append(item)

    needs_server_confirmation = bool(unverified_candidates or may_contain_warnings or not confirmed_safe)

    return {
        "excluded_allergens": exclude_allergens,
        "confirmed_safe": [_summarize_item(i, confirmed_allergen_free=True) for i in confirmed_safe],
        "unverified_candidates": [_summarize_item(i, confirmed_allergen_free=False) for i in unverified_candidates],
        "may_contain_warnings": may_contain_warnings,
        "unsafe_items": unsafe_items,
        "needs_server_confirmation": needs_server_confirmation,
    }


def get_item_details(menu_items: list[MenuItem], item_id_or_name: str) -> dict[str, Any] | None:
    target = item_id_or_name.strip().lower()
    for item in menu_items:
        if not item.is_available:
            continue
        if str(item.id).lower() == target or item.name.lower() == target:
            return _summarize_item(item, confirmed_allergen_free=False)
    return None


def find_relevant_knowledge_notes(
    knowledge_notes: list[KnowledgeNote],
    query: str,
    allergens: list[str],
) -> list[dict[str, str]]:
    if not knowledge_notes:
        return []
    lower_q = query.lower()
    lower_allergens = [a.lower() for a in allergens]
    relevant: list[dict[str, str]] = []
    for note in knowledge_notes:
        haystack = f"{note.title} {note.content}".lower()
        if (
            any(a in haystack for a in lower_allergens)
            or any(k in haystack for k in ("allergen", "cross", "fryer", "gluten", "nut", "shared"))
            or any(tok in haystack for tok in re.findall(r"[a-z]{4,}", lower_q))
        ):
            relevant.append({"title": note.title, "content": note.content})
    return relevant


def _summarize_item(item: MenuItem, confirmed_allergen_free: bool) -> dict[str, Any]:
    return {
        "id": str(item.id),
        "name": item.name,
        "category": item.category_name,
        "price": item.price,
        "currency": item.currency,
        "description": item.description,
        "allergen_info_verified": item.allergen_info_verified,
        "confirmed_allergen_free": confirmed_allergen_free,
        "ingredients": [
            {"name": ing.name, "optional": ing.is_optional}
            for ing in item.ingredients
        ],
        "allergens": [
            {"allergen": a.allergen, "severity": a.severity, "notes": a.notes}
            for a in item.allergens
        ],
    }
