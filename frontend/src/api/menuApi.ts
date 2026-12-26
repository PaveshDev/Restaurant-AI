import { apiClient } from '@/api/client';
import type {
  AllergenSeverityType,
  AllergenType,
  MenuAllergenDto,
  MenuCategoryDto,
  MenuIngredientDto,
  MenuItemDto,
} from '@/types';

export interface SaveCategoryPayload {
  name: string;
  description?: string | null;
  sortOrder: number;
  isActive: boolean;
}

export interface SaveMenuItemPayload {
  menuCategoryId: string;
  name: string;
  description?: string | null;
  price: number;
  imageUrl?: string | null;
  isAvailable: boolean;
  sortOrder: number;
}

export interface UpsertIngredientPayload {
  name: string;
  isOptional: boolean;
  sortOrder: number;
}

export interface UpsertAllergenPayload {
  allergen: AllergenType;
  severity: AllergenSeverityType;
  notes?: string | null;
}

export const menuApi = {
  listCategories: async (): Promise<MenuCategoryDto[]> => {
    const { data } = await apiClient.get<MenuCategoryDto[]>('/menu/categories');
    return data;
  },
  createCategory: async (payload: SaveCategoryPayload): Promise<MenuCategoryDto> => {
    const { data } = await apiClient.post<MenuCategoryDto>('/menu/categories', payload);
    return data;
  },
  updateCategory: async (id: string, payload: SaveCategoryPayload): Promise<MenuCategoryDto> => {
    const { data } = await apiClient.put<MenuCategoryDto>(`/menu/categories/${id}`, payload);
    return data;
  },
  deleteCategory: async (id: string): Promise<void> => {
    await apiClient.delete(`/menu/categories/${id}`);
  },
  listItems: async (categoryId?: string): Promise<MenuItemDto[]> => {
    const { data } = await apiClient.get<MenuItemDto[]>('/menu/items', {
      params: categoryId ? { categoryId } : undefined,
    });
    return data;
  },
  createItem: async (payload: SaveMenuItemPayload): Promise<MenuItemDto> => {
    const { data } = await apiClient.post<MenuItemDto>('/menu/items', payload);
    return data;
  },
  updateItem: async (id: string, payload: SaveMenuItemPayload): Promise<MenuItemDto> => {
    const { data } = await apiClient.put<MenuItemDto>(`/menu/items/${id}`, payload);
    return data;
  },
  toggleAvailability: async (id: string, isAvailable: boolean): Promise<MenuItemDto> => {
    const { data } = await apiClient.patch<MenuItemDto>(`/menu/items/${id}/availability`, {
      isAvailable,
    });
    return data;
  },
  setAllergenVerification: async (id: string, verified: boolean): Promise<MenuItemDto> => {
    const { data } = await apiClient.patch<MenuItemDto>(
      `/menu/items/${id}/allergen-verification`,
      { verified },
    );
    return data;
  },
  deleteItem: async (id: string): Promise<void> => {
    await apiClient.delete(`/menu/items/${id}`);
  },
  addIngredient: async (
    itemId: string,
    payload: UpsertIngredientPayload,
  ): Promise<MenuIngredientDto> => {
    const { data } = await apiClient.post<MenuIngredientDto>(
      `/menu/items/${itemId}/ingredients`,
      payload,
    );
    return data;
  },
  deleteIngredient: async (itemId: string, ingredientId: string): Promise<void> => {
    await apiClient.delete(`/menu/items/${itemId}/ingredients/${ingredientId}`);
  },
  addAllergen: async (
    itemId: string,
    payload: UpsertAllergenPayload,
  ): Promise<MenuAllergenDto> => {
    const { data } = await apiClient.post<MenuAllergenDto>(
      `/menu/items/${itemId}/allergens`,
      payload,
    );
    return data;
  },
  deleteAllergen: async (itemId: string, allergenId: string): Promise<void> => {
    await apiClient.delete(`/menu/items/${itemId}/allergens/${allergenId}`);
  },
};
