import { apiClient } from '@/api/client';
import type { CustomerDetailDto, CustomerListItemDto, PagedResult } from '@/types';

export const customersApi = {
  list: async (params: {
    search?: string;
    page?: number;
    pageSize?: number;
  }): Promise<PagedResult<CustomerListItemDto>> => {
    const { data } = await apiClient.get<PagedResult<CustomerListItemDto>>('/customers', {
      params,
    });
    return data;
  },
  getById: async (id: string): Promise<CustomerDetailDto> => {
    const { data } = await apiClient.get<CustomerDetailDto>(`/customers/${id}`);
    return data;
  },
};
