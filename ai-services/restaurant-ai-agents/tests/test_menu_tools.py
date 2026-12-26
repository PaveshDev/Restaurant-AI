from uuid import uuid4

from models.schemas import MenuAllergen, MenuIngredient, MenuItem
from tools.menu_tools import filter_by_allergen, list_categories, search_menu


def _sample_items() -> list[MenuItem]:
    cat_id = uuid4()
    return [
        MenuItem(
            id=uuid4(),
            categoryId=cat_id,
            categoryName="Mains",
            name="Herb-Grilled Chicken",
            description="Grilled chicken breast with rosemary",
            price=22.0,
            currency="USD",
            isAvailable=True,
            allergenInfoVerified=True,
            ingredients=[MenuIngredient(name="Chicken Breast"), MenuIngredient(name="Rosemary")],
            allergens=[],
        ),
        MenuItem(
            id=uuid4(),
            categoryId=cat_id,
            categoryName="Mains",
            name="Crispy Chicken Bites",
            description="Fried chicken tenders",
            price=14.0,
            currency="USD",
            isAvailable=True,
            allergenInfoVerified=False,
            ingredients=[MenuIngredient(name="Chicken")],
            allergens=[],
        ),
        MenuItem(
            id=uuid4(),
            categoryId=cat_id,
            categoryName="Sides",
            name="Hand-Cut Fries",
            description="Crispy potato fries",
            price=7.0,
            currency="USD",
            isAvailable=True,
            allergenInfoVerified=True,
            ingredients=[MenuIngredient(name="Potatoes")],
            allergens=[MenuAllergen(allergen="Gluten", severity="MayContain", notes="Shared fryer")],
        ),
        MenuItem(
            id=uuid4(),
            categoryId=cat_id,
            categoryName="Mains",
            name="Chicken Alfredo Pasta",
            description="Creamy pasta with grilled chicken",
            price=20.0,
            currency="USD",
            isAvailable=True,
            allergenInfoVerified=True,
            ingredients=[MenuIngredient(name="Chicken"), MenuIngredient(name="Pasta")],
            allergens=[
                MenuAllergen(allergen="Gluten", severity="Contains"),
                MenuAllergen(allergen="Dairy", severity="Contains"),
            ],
        ),
    ]


def test_search_menu_finds_available_chicken_dishes():
    items = _sample_items()
    matches = search_menu(items, "Do you have any chicken dishes?")
    names = {item.name for item in matches}
    assert "Herb-Grilled Chicken" in names
    assert "Crispy Chicken Bites" in names
    assert "Chicken Alfredo Pasta" in names
    assert "Hand-Cut Fries" not in names


def test_filter_by_allergen_never_reports_unverified_or_may_contain_as_safe():
    items = _sample_items()
    result = filter_by_allergen(items, ["Gluten"], query="chicken")

    safe_names = {i["name"] for i in result["confirmed_safe"]}
    unverified_names = {i["name"] for i in result["unverified_candidates"]}
    unsafe_names = {i["name"] for i in result["unsafe_items"]}

    assert safe_names == {"Herb-Grilled Chicken"}
    assert "Crispy Chicken Bites" in unverified_names
    assert "Chicken Alfredo Pasta" in unsafe_names
    assert result["needs_server_confirmation"] is True


def test_filter_by_allergen_flags_may_contain_warnings():
    items = _sample_items()
    result = filter_by_allergen(items, ["Gluten"])

    warning_names = {w["name"] for w in result["may_contain_warnings"]}
    assert "Hand-Cut Fries" in warning_names
    assert result["needs_server_confirmation"] is True


def test_list_categories_returns_unique_available_categories():
    items = _sample_items()
    assert list_categories(items) == ["Mains", "Sides"]
