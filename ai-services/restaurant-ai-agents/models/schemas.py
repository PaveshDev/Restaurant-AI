from __future__ import annotations

from typing import Literal
from uuid import UUID
from pydantic import BaseModel, Field


class MenuIngredient(BaseModel):
    name: str
    is_optional: bool = Field(default=False, alias="isOptional")

    model_config = {"populate_by_name": True}


class MenuAllergen(BaseModel):
    allergen: str
    severity: str
    notes: str | None = None


class MenuItem(BaseModel):
    id: UUID
    category_id: UUID = Field(alias="categoryId")
    category_name: str = Field(alias="categoryName")
    name: str
    description: str | None = None
    price: float
    currency: str = "LKR"
    image_url: str | None = Field(default=None, alias="imageUrl")
    is_available: bool = Field(default=True, alias="isAvailable")
    allergen_info_verified: bool = Field(default=False, alias="allergenInfoVerified")
    ingredients: list[MenuIngredient] = Field(default_factory=list)
    allergens: list[MenuAllergen] = Field(default_factory=list)

    model_config = {"populate_by_name": True}


class KnowledgeNote(BaseModel):
    id: UUID
    title: str
    content: str


class ChatTurn(BaseModel):
    role: Literal["user", "assistant"]
    content: str


class MenuChatRequest(BaseModel):
    tenant_id: UUID = Field(alias="tenantId")
    restaurant_name: str = Field(alias="restaurantName")
    currency: str = "LKR"
    user_message: str = Field(alias="userMessage", min_length=1, max_length=500)
    history: list[ChatTurn] = Field(default_factory=list)
    menu_items: list[MenuItem] = Field(default_factory=list, alias="menuItems")
    knowledge_notes: list[KnowledgeNote] = Field(default_factory=list, alias="knowledgeNotes")

    model_config = {"populate_by_name": True}


class ComposedModelOutput(BaseModel):
    reply: str
    referenced_item_ids: list[str] = Field(default_factory=list)
    needs_server_confirmation: bool = True


class MenuChatResponse(BaseModel):
    reply: str
    referenced_item_ids: list[UUID] = Field(default_factory=list, alias="referencedItemIds")
    needs_server_confirmation: bool = Field(default=True, alias="needsServerConfirmation")
    model_name: str = Field(default="", alias="modelName")
    input_tokens: int = Field(default=0, alias="inputTokens")
    output_tokens: int = Field(default=0, alias="outputTokens")
    latency_ms: int = Field(default=0, alias="latencyMs")

    model_config = {"populate_by_name": True, "serialize_by_alias": True}
