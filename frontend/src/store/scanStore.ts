import { create } from 'zustand';
import type { PublicSignupResponse } from '@/types';

interface ScanClientState {
  claimedRewardsByToken: Record<string, PublicSignupResponse>;
  conversationIdsByToken: Record<string, string>;
  setClaimedReward: (qrToken: string, reward: PublicSignupResponse) => void;
  setConversationId: (qrToken: string, conversationId: string) => void;
}

export const useScanStore = create<ScanClientState>((set) => ({
  claimedRewardsByToken: {},
  conversationIdsByToken: {},
  setClaimedReward: (qrToken, reward) =>
    set((state) => ({
      claimedRewardsByToken: {
        ...state.claimedRewardsByToken,
        [qrToken]: reward,
      },
    })),
  setConversationId: (qrToken, conversationId) =>
    set((state) => ({
      conversationIdsByToken: {
        ...state.conversationIdsByToken,
        [qrToken]: conversationId,
      },
    })),
}));
