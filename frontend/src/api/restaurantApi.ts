import { apiClient } from '@/api/client';
import type { BranchDto, RestaurantSummary } from '@/types';

export interface UpdateRestaurantProfilePayload {
  name: string;
  description?: string | null;
  cuisineType?: string | null;
  logoUrl?: string | null;
  googleReviewUrl?: string | null;
  defaultCountryCode?: string | null;
}

export interface UpdateAutomationDefaultsPayload {
  welcomeDealTitle: string;
  welcomeDealValidDays: number;
  birthdayLeadDays: number;
  rewardReminderDaysBeforeExpiry: number;
}

export interface CreateBranchPayload {
  name: string;
  address: string;
  city: string;
  phone?: string;
  timeZone?: string;
}

export const restaurantApi = {
  getCurrent: async (): Promise<RestaurantSummary> => {
    const { data } = await apiClient.get<RestaurantSummary>('/restaurants/current');
    return data;
  },
  updateProfile: async (
    payload: UpdateRestaurantProfilePayload,
  ): Promise<RestaurantSummary> => {
    const { data } = await apiClient.put<RestaurantSummary>(
      '/restaurants/current/profile',
      payload,
    );
    return data;
  },
  updateAutomationDefaults: async (
    payload: UpdateAutomationDefaultsPayload,
  ): Promise<RestaurantSummary> => {
    const { data } = await apiClient.put<RestaurantSummary>(
      '/restaurants/current/automation-defaults',
      payload,
    );
    return data;
  },
  addBranch: async (payload: CreateBranchPayload): Promise<BranchDto> => {
    const { data } = await apiClient.post<BranchDto>('/restaurants/current/branches', payload);
    return data;
  },
};
