import { apiClient } from '@/api/client';
import type { TableDto } from '@/types';

export interface CreateTablePayload {
  restaurantBranchId: string;
  label: string;
  isActive?: boolean;
}

export interface UpdateTablePayload {
  label: string;
  isActive: boolean;
}

export const tablesApi = {
  list: async (branchId?: string): Promise<TableDto[]> => {
    const { data } = await apiClient.get<TableDto[]>('/tables', {
      params: branchId ? { branchId } : undefined,
    });
    return data;
  },
  create: async (payload: CreateTablePayload): Promise<TableDto> => {
    const { data } = await apiClient.post<TableDto>('/tables', payload);
    return data;
  },
  update: async (id: string, payload: UpdateTablePayload): Promise<TableDto> => {
    const { data } = await apiClient.put<TableDto>(`/tables/${id}`, payload);
    return data;
  },
  remove: async (id: string): Promise<void> => {
    await apiClient.delete(`/tables/${id}`);
  },
  rotateQr: async (id: string): Promise<TableDto> => {
    const { data } = await apiClient.post<TableDto>(`/tables/${id}/rotate-qr`);
    return data;
  },
  fetchQrImageBlob: async (id: string, format: 'png' | 'svg'): Promise<Blob> => {
    const { data } = await apiClient.get<Blob>(`/tables/${id}/qr`, {
      params: { format },
      responseType: 'blob',
    });
    return data;
  },
};
