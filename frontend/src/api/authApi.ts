import { apiClient } from '@/api/client';
import type { AuthResponse } from '@/types';

export interface LoginPayload {
  email: string;
  password: string;
}

export interface RegisterRestaurantPayload {
  restaurantName: string;
  ownerFirstName: string;
  ownerLastName: string;
  email: string;
  password: string;
  phoneNumber?: string;
  cuisineType?: string;
  branchName: string;
  branchAddress: string;
  branchCity: string;
}

export const authApi = {
  login: async (payload: LoginPayload): Promise<AuthResponse> => {
    const { data } = await apiClient.post<AuthResponse>('/auth/login', payload);
    return data;
  },
  registerRestaurant: async (payload: RegisterRestaurantPayload): Promise<AuthResponse> => {
    const { data } = await apiClient.post<AuthResponse>('/auth/register-restaurant', payload);
    return data;
  },
};
