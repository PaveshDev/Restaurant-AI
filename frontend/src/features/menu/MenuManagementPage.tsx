import { DishPhoto } from '@/features/menu/DishPhoto';
import { PhotoPicker } from './PhotoPicker';
import { problem } from '../loyalty/requests';
import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { money } from '@/features/orders/orderClient';
import { menuApi } from '@/api/menuApi';
import { StaffLayout } from '@/components/layout/StaffLayout';
import type { AllergenSeverityType, AllergenType, MenuItemDto } from '@/types';

const ALLERGENS: AllergenType[] = [
  'Gluten',
  'Dairy',
  'Eggs',
  'Peanuts',
  'TreeNuts',
  'Soy',
  'Fish',
  'Shellfish',
  'Sesame',
];

export function MenuManagementPage() {
  const queryClient = useQueryClient();

  const [catName, setCatName] = useState('');
  const [catDescription, setCatDescription] = useState('');
  const [catSortOrder, setCatSortOrder] = useState(0);

  const [selectedCategoryFilter, setSelectedCategoryFilter] = useState<string>('');
  const [itemCategoryId, setItemCategoryId] = useState('');
  const [itemName, setItemName] = useState('');
  const [itemDescription, setItemDescription] = useState('');
  const [itemPrice, setItemPrice] = useState('');
  const [itemImageUrl, setItemImageUrl] = useState('');
  const [itemSortOrder, setItemSortOrder] = useState(0);

  const [activeItemId, setActiveItemId] = useState<string | null>(null);
  const [ingredientName, setIngredientName] = useState('');
  const [ingredientOptional, setIngredientOptional] = useState(false);
  const [allergen, setAllergen] = useState<AllergenType>('Gluten');
  const [severity, setSeverity] = useState<AllergenSeverityType>('Contains');
  const [allergenNotes, setAllergenNotes] = useState('');

  const { data: categories = [], isLoading: catsLoading } = useQuery({
    queryKey: ['menu-categories'],
    queryFn: menuApi.listCategories,
  });

  const { data: items = [], isLoading: itemsLoading } = useQuery({
    queryKey: ['menu-items', selectedCategoryFilter],
    queryFn: () => menuApi.listItems(selectedCategoryFilter || undefined),
  });

  const activeItem: MenuItemDto | undefined = items.find((i) => i.id === activeItemId);

  const invalidateMenu = () => {
    queryClient.invalidateQueries({ queryKey: ['menu-categories'] });
    queryClient.invalidateQueries({ queryKey: ['menu-items'] });
  };

  const createCategoryMutation = useMutation({
    mutationFn: menuApi.createCategory,
    onSuccess: (created) => {
      setCatName('');
      setCatDescription('');
      if (!itemCategoryId) setItemCategoryId(created.id);
      invalidateMenu();
    },
  });

  const deleteCategoryMutation = useMutation({
    mutationFn: menuApi.deleteCategory,
    onSuccess: invalidateMenu,
  });

  const createItemMutation = useMutation({
    mutationFn: menuApi.createItem,
    onSuccess: () => {
      setItemName('');
      setItemDescription('');
      setItemImageUrl('');
      invalidateMenu();
    },
  });

  const [creatingUpload, setCreatingUpload] = useState(false);
  const [updatingUpload, setUpdatingUpload] = useState(false);
  const [editingPhoto, setEditingPhoto] = useState<string>();
  const [photo, setPhoto] = useState('');
  const savePhoto = useMutation({
    mutationFn: (item: MenuItemDto) =>
      menuApi.updateItem(item.id, {
        name: item.name,
        price: item.price,
        imageUrl: photo || null,
        menuCategoryId: item.menuCategoryId,
        description: item.description,
        sortOrder: item.sortOrder,
        isAvailable: item.isAvailable,
      }),
    onSuccess: () => {
      setEditingPhoto(undefined);
      invalidateMenu();
      queryClient.invalidateQueries({ queryKey: ['staff-menu'] });
      queryClient.invalidateQueries({ queryKey: ['public-menu'] });
    },
  });

  const toggleAvailabilityMutation = useMutation({
    mutationFn: ({ id, isAvailable }: { id: string; isAvailable: boolean }) =>
      menuApi.toggleAvailability(id, isAvailable),
    onSuccess: invalidateMenu,
  });

  const toggleAllergenVerifiedMutation = useMutation({
    mutationFn: ({ id, verified }: { id: string; verified: boolean }) =>
      menuApi.setAllergenVerification(id, verified),
    onSuccess: invalidateMenu,
  });

  const deleteItemMutation = useMutation({
    mutationFn: menuApi.deleteItem,
    onSuccess: invalidateMenu,
  });

  const addIngredientMutation = useMutation({
    mutationFn: ({ itemId }: { itemId: string }) =>
      menuApi.addIngredient(itemId, {
        name: ingredientName.trim(),
        isOptional: ingredientOptional,
        sortOrder: 0,
      }),
    onSuccess: () => {
      setIngredientName('');
      setIngredientOptional(false);
      invalidateMenu();
    },
  });

  const deleteIngredientMutation = useMutation({
    mutationFn: ({ itemId, ingredientId }: { itemId: string; ingredientId: string }) =>
      menuApi.deleteIngredient(itemId, ingredientId),
    onSuccess: invalidateMenu,
  });

  const addAllergenMutation = useMutation({
    mutationFn: ({ itemId }: { itemId: string }) =>
      menuApi.addAllergen(itemId, {
        allergen,
        severity,
        notes: allergenNotes.trim() || null,
      }),
    onSuccess: () => {
      setAllergenNotes('');
      invalidateMenu();
    },
  });

  const deleteAllergenMutation = useMutation({
    mutationFn: ({ itemId, allergenId }: { itemId: string; allergenId: string }) =>
      menuApi.deleteAllergen(itemId, allergenId),
    onSuccess: invalidateMenu,
  });

  const effectiveCategoryId = itemCategoryId || categories[0]?.id || '';

  return (
    <StaffLayout>
      <div className="space-y-6">
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <section className="rounded-xl bg-white border border-slate-200 p-6 space-y-4">
            <h2 className="text-base font-semibold text-slate-900">Menu Categories</h2>
            <form
              onSubmit={(e) => {
                e.preventDefault();
                if (!catName.trim()) return;
                createCategoryMutation.mutate({
                  name: catName.trim(),
                  description: catDescription.trim() || null,
                  sortOrder: catSortOrder,
                  isActive: true,
                });
              }}
              className="grid grid-cols-1 sm:grid-cols-4 gap-2"
            >
              <input
                type="text"
                required
                placeholder="Category name (e.g. Starters)"
                value={catName}
                onChange={(e) => setCatName(e.target.value)}
                className="sm:col-span-2 rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
              <input
                type="number"
                placeholder="Order"
                value={catSortOrder}
                onChange={(e) => setCatSortOrder(Number(e.target.value))}
                className="rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
              <button
                type="submit"
                disabled={createCategoryMutation.isPending}
                className="rounded-lg bg-slate-900 px-3 py-2 text-sm font-medium text-white hover:bg-slate-800"
              >
                Add
              </button>
              <input
                type="text"
                placeholder="Optional description"
                value={catDescription}
                onChange={(e) => setCatDescription(e.target.value)}
                className="sm:col-span-4 rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </form>

            {catsLoading ? (
              <p className="text-sm text-slate-500">Loading categories...</p>
            ) : categories.length === 0 ? (
              <p className="text-sm text-slate-500">No categories yet.</p>
            ) : (
              <ul className="divide-y divide-slate-200">
                {categories.map((cat) => (
                  <li key={cat.id} className="py-2.5 flex items-center justify-between text-sm">
                    <div>
                      <span className="font-medium text-slate-900">{cat.name}</span>
                      <span className="ml-2 text-xs text-slate-500">Order {cat.sortOrder}</span>
                      {cat.description && <p className="text-xs text-slate-500">{cat.description}</p>}
                    </div>
                    <button
                      type="button"
                      onClick={() => deleteCategoryMutation.mutate(cat.id)}
                      className="text-xs text-red-600 hover:underline"
                    >
                      Delete
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </section>

          <section className="rounded-xl bg-white border border-slate-200 p-6 space-y-4">
            <h2 className="text-base font-semibold text-slate-900">Add Menu Item</h2>
            <form
              onSubmit={(e) => {
                e.preventDefault();
                if (creatingUpload || !effectiveCategoryId || !itemName.trim()) return;
                createItemMutation.mutate({
                  menuCategoryId: effectiveCategoryId,
                  name: itemName.trim(),
                  description: itemDescription.trim() || null,
                  price: Number(itemPrice),
                  imageUrl: itemImageUrl.trim() || null,
                  isAvailable: true,
                  sortOrder: itemSortOrder,
                });
              }}
              className="grid grid-cols-1 sm:grid-cols-2 gap-3"
            >
              <div>
                <label className="block text-xs font-medium text-slate-700">Category</label>
                <select
                  value={effectiveCategoryId}
                  onChange={(e) => setItemCategoryId(e.target.value)}
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm bg-white"
                >
                  {categories.map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.name}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label className="block text-xs font-medium text-slate-700">Item Name</label>
                <input
                  type="text"
                  required
                  value={itemName}
                  onChange={(e) => setItemName(e.target.value)}
                  placeholder="Whipped Herb Hummus"
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
              <div>
                <label className="block text-xs font-medium text-slate-700">
                  Price ({items[0]?.currency ?? 'LKR'})
                </label>
                <input
                  type="number"
                  min={0}
                  step="0.01"
                  required
                  value={itemPrice}
                  onChange={(e) => setItemPrice(e.target.value)}
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
              <div>
                <label className="block text-xs font-medium text-slate-700">Sort Order</label>
                <input
                  type="number"
                  value={itemSortOrder}
                  onChange={(e) => setItemSortOrder(Number(e.target.value))}
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
              <div className="sm:col-span-2">
                <label className="block text-xs font-medium text-slate-700">Description</label>
                <input
                  type="text"
                  value={itemDescription}
                  onChange={(e) => setItemDescription(e.target.value)}
                  placeholder="Served with warm flatbread"
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
              <div className="sm:col-span-2">
                <PhotoPicker value={itemImageUrl} change={setItemImageUrl} busy={setCreatingUpload} />
                <label className="block mt-3 text-xs font-medium text-slate-700">
                  Image URL (optional)
                </label>
                <input
                  type="url"
                  value={itemImageUrl}
                  onChange={(e) => setItemImageUrl(e.target.value)}
                  placeholder="https://..."
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
              <div className="sm:col-span-2">
                <button
                  type="submit"
                  disabled={creatingUpload || createItemMutation.isPending || categories.length === 0}
                  className="rounded-lg bg-slate-900 px-4 py-2 text-sm font-medium text-white hover:bg-slate-800 disabled:opacity-50"
                >
                  {createItemMutation.isPending ? 'Creating...' : 'Create Item'}
                </button>
              </div>
            </form>
          </section>
        </div>

        <section className="rounded-xl bg-white border border-slate-200 p-6 space-y-4">
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
            <h2 className="text-base font-semibold text-slate-900">Menu Items</h2>
            <select
              value={selectedCategoryFilter}
              onChange={(e) => setSelectedCategoryFilter(e.target.value)}
              className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm bg-white"
            >
              <option value="">All Categories</option>
              {categories.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.name}
                </option>
              ))}
            </select>
          </div>

          {itemsLoading ? (
            <p className="text-sm text-slate-500">Loading menu items...</p>
          ) : items.length === 0 ? (
            <p className="text-sm text-slate-500">
              No menu items found. Create a category and add dishes above.
            </p>
          ) : (
            <div className="divide-y divide-slate-200">
              {items.map((item) => (
                <div key={item.id} className="py-4 space-y-3">
                  {editingPhoto === item.id && (
                    <div className="space-y-3 rounded-lg border p-3">
                      <PhotoPicker value={photo} change={setPhoto} busy={setUpdatingUpload} />
                      <button
                        className="rounded-lg bg-slate-900 px-3 py-2 text-sm text-white"
                        disabled={savePhoto.isPending || updatingUpload}
                        onClick={() => savePhoto.mutate(item)}
                      >
                        Save photo
                      </button>
                      {savePhoto.isError && <p role="alert">{problem(savePhoto.error)}</p>}
                    </div>
                  )}
                  <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
                    <div>
                      <div className="flex flex-wrap items-center gap-2">
                        <DishPhoto src={item.imageUrl} name={item.name} size={128} />
                        <h3 className="font-semibold text-slate-900">{item.name}</h3>
                        <span className="text-xs rounded-md bg-slate-100 px-2 py-0.5 text-slate-600">
                          {item.categoryName}
                        </span>
                        <span className="text-sm font-medium text-slate-800">
                          {money(item.price, item.currency)}
                        </span>
                      </div>
                      {item.description && (
                        <p className="text-xs text-slate-600 mt-0.5">{item.description}</p>
                      )}
                    </div>

                    <div className="flex flex-wrap items-center gap-2">
                      <button
                        type="button"
                        className="text-sm underline"
                        disabled={savePhoto.isPending || updatingUpload}
                        onClick={() => {
                          setEditingPhoto(editingPhoto === item.id ? undefined : item.id);
                          setPhoto(item.imageUrl ?? '');
                          savePhoto.reset();
                        }}
                      >
                        {editingPhoto === item.id ? 'Cancel photo change' : 'Change photo'}
                      </button>
                      <button
                        type="button"
                        onClick={() =>
                          toggleAvailabilityMutation.mutate({
                            id: item.id,
                            isAvailable: !item.isAvailable,
                          })
                        }
                        className={`rounded-lg px-2.5 py-1 text-xs font-medium border ${
                          item.isAvailable
                            ? 'bg-emerald-50 border-emerald-200 text-emerald-800'
                            : 'bg-slate-100 border-slate-200 text-slate-600'
                        }`}
                      >
                        {item.isAvailable ? 'Available' : 'Unavailable'}
                      </button>
                      <button
                        type="button"
                        onClick={() =>
                          toggleAllergenVerifiedMutation.mutate({
                            id: item.id,
                            verified: !item.allergenInfoVerified,
                          })
                        }
                        className={`rounded-lg px-2.5 py-1 text-xs font-medium border ${
                          item.allergenInfoVerified
                            ? 'bg-sky-50 border-sky-200 text-sky-800'
                            : 'bg-amber-50 border-amber-200 text-amber-800'
                        }`}
                      >
                        {item.allergenInfoVerified ? 'Allergens Verified' : 'Verify Allergens'}
                      </button>
                      <button
                        type="button"
                        onClick={() => setActiveItemId(activeItemId === item.id ? null : item.id)}
                        className="rounded-lg border border-slate-300 px-2.5 py-1 text-xs font-medium text-slate-700 hover:bg-slate-100"
                      >
                        {activeItemId === item.id ? 'Hide Details' : 'Ingredients & Allergens'}
                      </button>
                      <button
                        type="button"
                        onClick={() => deleteItemMutation.mutate(item.id)}
                        className="rounded-lg border border-red-200 px-2.5 py-1 text-xs font-medium text-red-600 hover:bg-red-50"
                      >
                        Delete
                      </button>
                    </div>
                  </div>

                  {activeItem?.id === item.id && (
                    <div className="rounded-xl bg-slate-50 border border-slate-200 p-4 grid grid-cols-1 md:grid-cols-2 gap-4">
                      <div className="space-y-3">
                        <h4 className="text-xs font-semibold uppercase tracking-wider text-slate-600">
                          Ingredients
                        </h4>
                        <form
                          onSubmit={(e) => {
                            e.preventDefault();
                            if (!ingredientName.trim()) return;
                            addIngredientMutation.mutate({ itemId: item.id });
                          }}
                          className="flex gap-2 items-center"
                        >
                          <input
                            type="text"
                            placeholder="Ingredient name"
                            value={ingredientName}
                            onChange={(e) => setIngredientName(e.target.value)}
                            className="flex-1 rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs"
                          />
                          <label className="flex items-center gap-1 text-xs text-slate-600">
                            <input
                              type="checkbox"
                              checked={ingredientOptional}
                              onChange={(e) => setIngredientOptional(e.target.checked)}
                            />
                            Optional
                          </label>
                          <button
                            type="submit"
                            className="rounded-lg bg-slate-900 px-3 py-1.5 text-xs font-medium text-white"
                          >
                            Add
                          </button>
                        </form>
                        <ul className="space-y-1">
                          {item.ingredients.map((ing) => (
                            <li
                              key={ing.id}
                              className="flex items-center justify-between text-xs bg-white rounded-md border border-slate-200 px-2.5 py-1.5"
                            >
                              <span>
                                {ing.name} {ing.isOptional ? '(optional)' : ''}
                              </span>
                              <button
                                type="button"
                                onClick={() =>
                                  deleteIngredientMutation.mutate({
                                    itemId: item.id,
                                    ingredientId: ing.id,
                                  })
                                }
                                className="text-red-600 hover:underline"
                              >
                                Remove
                              </button>
                            </li>
                          ))}
                        </ul>
                      </div>

                      <div className="space-y-3">
                        <h4 className="text-xs font-semibold uppercase tracking-wider text-slate-600">
                          Allergens
                        </h4>
                        <form
                          onSubmit={(e) => {
                            e.preventDefault();
                            addAllergenMutation.mutate({ itemId: item.id });
                          }}
                          className="grid grid-cols-2 gap-2"
                        >
                          <select
                            value={allergen}
                            onChange={(e) => setAllergen(e.target.value as AllergenType)}
                            className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs"
                          >
                            {ALLERGENS.map((a) => (
                              <option key={a} value={a}>
                                {a}
                              </option>
                            ))}
                          </select>
                          <select
                            value={severity}
                            onChange={(e) => setSeverity(e.target.value as AllergenSeverityType)}
                            className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs"
                          >
                            <option value="Contains">Contains</option>
                            <option value="MayContain">May Contain</option>
                          </select>
                          <input
                            type="text"
                            placeholder="Optional note"
                            value={allergenNotes}
                            onChange={(e) => setAllergenNotes(e.target.value)}
                            className="rounded-lg border border-slate-300 bg-white px-2.5 py-1.5 text-xs"
                          />
                          <button
                            type="submit"
                            className="rounded-lg bg-slate-900 px-3 py-1.5 text-xs font-medium text-white"
                          >
                            Add Allergen
                          </button>
                        </form>
                        <ul className="space-y-1">
                          {item.allergens.map((a) => (
                            <li
                              key={a.id}
                              className="flex items-center justify-between text-xs bg-white rounded-md border border-slate-200 px-2.5 py-1.5"
                            >
                              <span>
                                <strong>{a.severity === 'Contains' ? 'Contains' : 'May contain'}</strong>{' '}
                                {a.allergen}
                                {a.notes ? ` — ${a.notes}` : ''}
                              </span>
                              <button
                                type="button"
                                onClick={() =>
                                  deleteAllergenMutation.mutate({
                                    itemId: item.id,
                                    allergenId: a.id,
                                  })
                                }
                                className="text-red-600 hover:underline"
                              >
                                Remove
                              </button>
                            </li>
                          ))}
                        </ul>
                      </div>
                    </div>
                  )}
                </div>
              ))}
            </div>
          )}
        </section>
      </div>
    </StaffLayout>
  );
}
