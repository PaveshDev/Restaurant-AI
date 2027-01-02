import { publicApiClient } from '@/api/client';
import { guestId } from './guestId';
import type {
  PublicChatHistoryResponse,
  PublicChatRequest,
  PublicChatResponse,
  PublicMenuDto,
  PublicScanInfoDto,
  PublicSignupRequest,
  PublicSignupResponse,
} from '@/types';

export const publicScanApi = {
  getScanInfo: async (qrToken: string): Promise<PublicScanInfoDto> => {
    const { data } = await publicApiClient.get<PublicScanInfoDto>(
      `/public/scan/${encodeURIComponent(qrToken)}`,
      { timeout: 20000 },
    );
    return data;
  },
  signup: async (
    qrToken: string,
    payload: PublicSignupRequest,
  ): Promise<PublicSignupResponse> => {
    const session = guestId();
    const { data } = await publicApiClient.post<PublicSignupResponse>(
      `/public/scan/${encodeURIComponent(qrToken)}/signup`,
      payload,
      { withCredentials: true, headers: { 'X-Visit-Session': session } },
    );
    sessionStorage.setItem('visit-' + qrToken, session);
    return data;
  },
  getMenu: async (qrToken: string): Promise<PublicMenuDto> => {
    const { data } = await publicApiClient.get<PublicMenuDto>(
      `/public/scan/${encodeURIComponent(qrToken)}/menu`,
      { timeout: 20000 },
    );
    return data;
  },
  sendChat: async (
    qrToken: string,
    payload: PublicChatRequest,
  ): Promise<PublicChatResponse> => {
    const { data } = await publicApiClient.post<PublicChatResponse>(
      `/public/scan/${encodeURIComponent(qrToken)}/chat`,
      payload,
    );
    return data;
  },
  getChatHistory: async (
    qrToken: string,
    conversationId: string,
  ): Promise<PublicChatHistoryResponse> => {
    const { data } = await publicApiClient.get<PublicChatHistoryResponse>(
      `/public/scan/${encodeURIComponent(qrToken)}/chat/${encodeURIComponent(conversationId)}`,
    );
    return data;
  },
};
