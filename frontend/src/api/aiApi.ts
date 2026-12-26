import { apiClient } from '@/api/client';
import type {
  AiSettingsDto,
  AiUsageSummaryDto,
  RestaurantKnowledgeDto,
  UpdateAiSettingsPayload,
  UpsertRestaurantKnowledgePayload,
} from '@/types';

export const aiApi = {
  getSettings: async (): Promise<AiSettingsDto> => {
    const { data } = await apiClient.get<AiSettingsDto>('/ai/settings');
    return data;
  },
  updateSettings: async (payload: UpdateAiSettingsPayload): Promise<AiSettingsDto> => {
    const { data } = await apiClient.put<AiSettingsDto>('/ai/settings', payload);
    return data;
  },
  getUsage: async (): Promise<AiUsageSummaryDto> => {
    const { data } = await apiClient.get<AiUsageSummaryDto>('/ai/usage');
    return data;
  },
  listKnowledge: async (): Promise<RestaurantKnowledgeDto[]> => {
    const { data } = await apiClient.get<RestaurantKnowledgeDto[]>('/ai/knowledge');
    return data;
  },
  createKnowledge: async (
    payload: UpsertRestaurantKnowledgePayload,
  ): Promise<RestaurantKnowledgeDto> => {
    const { data } = await apiClient.post<RestaurantKnowledgeDto>('/ai/knowledge', payload);
    return data;
  },
  updateKnowledge: async (
    id: string,
    payload: UpsertRestaurantKnowledgePayload,
  ): Promise<RestaurantKnowledgeDto> => {
    const { data } = await apiClient.put<RestaurantKnowledgeDto>(`/ai/knowledge/${id}`, payload);
    return data;
  },
  deleteKnowledge: async (id: string): Promise<void> => {
    await apiClient.delete(`/ai/knowledge/${id}`);
  },
};
