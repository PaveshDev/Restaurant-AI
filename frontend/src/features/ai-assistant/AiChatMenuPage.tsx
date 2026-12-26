import { DishPhoto } from '@/features/menu/DishPhoto';
import { money as formatPrice } from '@/features/orders/orderClient';
import { CartLink, AddDish } from '@/features/orders/Cart';
import { useEffect, useRef, useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { Link, Navigate, useParams } from 'react-router-dom';
import axios from 'axios';
import { publicScanApi } from '@/api/publicScanApi';
import { useScanStore } from '@/store/scanStore';
import type { AllergenType, PublicChatDishDto } from '@/types';

interface ChatBubble {
  id: string;
  role: 'User' | 'Assistant';
  content: string;
  dishes: PublicChatDishDto[];
  needsServerConfirmation?: boolean;
}

const SUGGESTED_PROMPTS = [
  'Chicken dishes?',
  'Gluten-free options',
  'Vegetarian options',
];

const ALLERGEN_LABELS: Record<AllergenType, string> = {
  Gluten: 'Gluten',
  Dairy: 'Dairy',
  Eggs: 'Eggs',
  Peanuts: 'Peanuts',
  TreeNuts: 'Tree Nuts',
  Soy: 'Soy',
  Fish: 'Fish',
  Shellfish: 'Shellfish',
  Sesame: 'Sesame',
};

const DEFAULT_DISCLAIMER =
  'Allergen & Dietary Notice: Kitchen cross-contact can occur. Always confirm allergies and dietary needs with your server before ordering.';


export function AiChatMenuPage() {
  const { qrToken = '' } = useParams<{ qrToken: string }>();
  const claimedReward = useScanStore((s) => s.claimedRewardsByToken[qrToken]);
  const storedConversationId = useScanStore((s) => s.conversationIdsByToken[qrToken]);
  const setConversationId = useScanStore((s) => s.setConversationId);

  const [input, setInput] = useState('');
  const [messages, setMessages] = useState<ChatBubble[]>([]);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [fallbackMode, setFallbackMode] = useState(false);
  const bottomRef = useRef<HTMLDivElement | null>(null);

  const {
    data: scanInfo,
    isLoading: scanLoading,
    isError: scanError,
  } = useQuery({
    queryKey: ['public-scan', qrToken],
    queryFn: () => publicScanApi.getScanInfo(qrToken),
    enabled: Boolean(qrToken),
    retry: false,
  });

  const { data: historyData } = useQuery({
    queryKey: ['public-chat-history', qrToken, storedConversationId],
    queryFn: () => publicScanApi.getChatHistory(qrToken, storedConversationId!),
    enabled: Boolean(qrToken && storedConversationId),
    retry: false,
  });

  useEffect(() => {
    if (historyData && historyData.messages.length > 0 && messages.length === 0) {
      setMessages(
        historyData.messages
          .filter((m) => m.role === 'User' || m.role === 'Assistant')
          .map((m) => ({
            id: m.id,
            role: m.role === 'User' ? 'User' : 'Assistant',
            content: m.content,
            dishes: m.dishes,
            needsServerConfirmation: m.needsServerConfirmation,
          })),
      );
    }
  }, [historyData, messages.length]);

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [messages.length]);

  const sendMutation = useMutation({
    mutationFn: (text: string) =>
      publicScanApi.sendChat(qrToken, {
        conversationId: storedConversationId ?? null,
        message: text,
      }),
    onSuccess: (res) => {
      setConversationId(qrToken, res.conversationId);
      setErrorMessage(null);
      if (res.fallbackToMenu) {
        setFallbackMode(true);
      }
      setMessages((prev) => [
        ...prev,
        {
          id: `assistant-${Date.now()}`,
          role: 'Assistant',
          content: res.reply,
          dishes: res.dishes,
          needsServerConfirmation: res.needsServerConfirmation,
        },
      ]);
    },
    onError: (err) => {
      if (axios.isAxiosError(err) && err.response?.status === 429) {
        setErrorMessage('You are sending messages too quickly. Please wait a moment or browse the full menu.');
        return;
      }
      setErrorMessage('AI Menu Assistant is temporarily unavailable. You can browse the full menu anytime.');
      setFallbackMode(true);
    },
  });

  function submitMessage(text: string) {
    const trimmed = text.trim();
    if (!trimmed || sendMutation.isPending) return;

    setErrorMessage(null);
    setMessages((prev) => [
      ...prev,
      { id: `user-${Date.now()}`, role: 'User', content: trimmed, dishes: [] },
    ]);
    setInput('');
    sendMutation.mutate(trimmed);
  }

  if (scanLoading) {
    return (
      <div className="min-h-screen bg-slate-50 flex items-center justify-center p-6 text-sm text-slate-600">
        Loading AI Menu Assistant...
      </div>
    );
  }

  if (scanError || !scanInfo) {
    return (
      <div className="min-h-screen bg-slate-50 flex items-center justify-center p-6">
        <div className="w-full max-w-md rounded-2xl bg-white border border-slate-200 p-8 text-center space-y-2">
          <h1 className="text-xl font-semibold text-slate-900">Menu Unavailable</h1>
          <p className="text-sm text-slate-600">This table QR code is invalid or inactive.</p>
        </div>
      </div>
    );
  }

  if (scanInfo.aiAssistantEnabled === false || fallbackMode) {
    return <Navigate to={`/scan/${encodeURIComponent(qrToken)}/menu`} replace state={{ chatFallback: fallbackMode }} />;
  }

  const greetingText =
    scanInfo.aiGreeting?.trim() ||
    `Welcome to ${scanInfo.restaurantName}! Ask me about our dishes, ingredients, or dietary options.`;

  return (
    <div className="h-dvh bg-slate-50 flex flex-col">
      <header className="bg-slate-900 text-white px-4 py-4 sticky top-0 z-10 shadow-sm">
        <div className="max-w-2xl mx-auto flex items-center justify-between gap-3">
          <div className="min-w-0">
            <h1 className="text-lg font-semibold truncate">{scanInfo.restaurantName}</h1>
            <p className="text-xs text-slate-300">
              AI Menu Assistant · {scanInfo.tableLabel}
            </p>
          </div>
          <div className="flex items-center gap-2 shrink-0">
            {claimedReward && (
              <div className="hidden sm:block rounded-lg bg-emerald-500/20 border border-emerald-400/40 px-2.5 py-1 text-right">
                <p className="text-[10px] uppercase tracking-wider text-emerald-200">Reward</p>
                <p className="text-xs font-mono font-bold text-white">{claimedReward.rewardCode}</p>
              </div>
            )}
            <Link
              to={`/scan/${encodeURIComponent(qrToken)}/menu`}
              className="rounded-lg bg-white/15 px-3 py-1.5 text-xs font-medium text-white hover:bg-white/25"
            >
              Browse full menu
            </Link>
          </div>
        </div>
      </header>

      <div className="max-w-2xl w-full mx-auto px-4 pt-3">
        <div className="rounded-xl bg-amber-50 border border-amber-200 px-3.5 py-2.5 text-xs text-amber-900">
          <strong>Allergen Disclaimer:</strong> {historyData?.disclaimer ?? DEFAULT_DISCLAIMER}
        </div>
      </div>

      <main className="flex-1 max-w-2xl w-full mx-auto px-4 py-4 space-y-4 overflow-y-auto">
        <div className="flex justify-start">
          <div className="max-w-[85%] rounded-2xl rounded-tl-sm bg-white border border-slate-200 px-4 py-3 text-sm text-slate-800 shadow-xs">
            {greetingText}
          </div>
        </div>

        {messages.length === 0 && (
          <div className="flex flex-wrap gap-2">
            {SUGGESTED_PROMPTS.map((prompt) => (
              <button
                key={prompt}
                type="button"
                onClick={() => submitMessage(prompt)}
                className="rounded-full border border-slate-300 bg-white px-3.5 py-1.5 text-xs font-medium text-slate-700 hover:bg-slate-100"
              >
                {prompt}
              </button>
            ))}
          </div>
        )}

        {messages.map((msg) => (
          <div
            key={msg.id}
            className={`flex flex-col ${msg.role === 'User' ? 'items-end' : 'items-start'} space-y-2`}
          >
            <div
              className={`max-w-[85%] rounded-2xl px-4 py-3 text-sm shadow-xs ${
                msg.role === 'User'
                  ? 'rounded-tr-sm bg-slate-900 text-white'
                  : 'rounded-tl-sm bg-white border border-slate-200 text-slate-800'
              }`}
            >
              <p className="whitespace-pre-line">{msg.content}</p>
              {msg.role === 'Assistant' && msg.needsServerConfirmation && (
                <p className="mt-2 text-[11px] font-medium text-amber-700">
                  Please confirm final allergen details with your server before ordering.
                </p>
              )}
            </div>

            {msg.role === 'Assistant' && msg.dishes.length > 0 && (
              <div className="w-full max-w-[95%] grid grid-cols-1 gap-2.5">
                {msg.dishes.map((dish) => (
                  <article
                    key={dish.id}
                    className="rounded-xl bg-white border border-slate-200 p-3.5 shadow-xs space-y-1.5"
                  >
                    <DishPhoto src={dish.imageUrl} name={dish.name} size={512} className="mx-auto aspect-square w-full max-w-64 rounded-lg" />
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div>
                        <h3 className="text-sm font-semibold text-slate-900">{dish.name}</h3>
                        <span
                          className={`inline-block mt-0.5 rounded px-1.5 py-0.5 text-[10px] font-medium ${
                            dish.allergenInfoVerified
                              ? 'bg-emerald-50 text-emerald-800 border border-emerald-200'
                              : 'bg-slate-100 text-slate-600 border border-slate-200'
                          }`}
                        >
                          {dish.allergenInfoVerified
                            ? 'Allergen info verified by staff'
                            : 'Allergen info unverified — ask server'}
                        </span>
                      </div>
                      <span className="text-sm font-semibold text-slate-900 whitespace-nowrap">
                        {formatPrice(dish.price, dish.currency)}
                      </span>
                    </div>

                    {dish.description && (
                      <p className="text-xs text-slate-600">{dish.description}</p>
                    )}

                    {dish.allergens.length > 0 && (
                      <div className="flex flex-wrap gap-1 pt-0.5">
                        {dish.allergens.map((a) => (
                          <span
                            key={`${dish.id}-${a.allergen}`}
                            className={`rounded-full px-2 py-0.5 text-[10px] font-medium ${
                              a.severity === 'Contains'
                                ? 'bg-rose-100 text-rose-800 border border-rose-200'
                                : 'bg-amber-50 text-amber-800 border border-amber-200'
                            }`}
                          >
                            {a.severity === 'Contains' ? 'Contains' : 'May contain'}{' '}
                            {ALLERGEN_LABELS[a.allergen]}
                          </span>
                        ))}
                      </div>
                    )}
                    <AddDish dish={dish} />
                  </article>
                ))}
              </div>
            )}
          </div>
        ))}

        {sendMutation.isPending && (
          <div className="flex justify-start">
            <div className="rounded-2xl rounded-tl-sm bg-white border border-slate-200 px-4 py-2.5 text-xs text-slate-500">
              Checking the menu...
            </div>
          </div>
        )}

        {errorMessage && (
          <div className="rounded-xl bg-red-50 border border-red-200 p-3 text-xs text-red-700 space-y-2">
            <p>{errorMessage}</p>
            <Link
              to={`/scan/${encodeURIComponent(qrToken)}/menu`}
              className="inline-block font-semibold underline text-red-800"
            >
              Open full digital menu
            </Link>
          </div>
        )}

        <div ref={bottomRef} />
      </main>

      <CartLink />
      <footer className="bg-white border-t border-slate-200 px-4 py-3 sticky bottom-0">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            submitMessage(input);
          }}
          className="max-w-2xl mx-auto flex gap-2"
        >
          <input
            type="text"
            aria-label="Menu question"
            maxLength={500}
            value={input}
            onChange={(e) => setInput(e.target.value)}
            placeholder="Ask about dishes, ingredients, or allergies..."
            className="min-w-0 flex-1 rounded-xl border border-slate-300 px-3.5 py-2.5 text-sm"
          />
          <button
            type="submit"
            disabled={sendMutation.isPending || !input.trim()}
            className="rounded-xl bg-slate-900 px-4 py-2.5 text-sm font-semibold text-white hover:bg-slate-800 disabled:opacity-50"
          >
            Send
          </button>
        </form>
      </footer>
    </div>
  );
}
