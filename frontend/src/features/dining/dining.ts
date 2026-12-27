import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/api/client';
import { useAuthStore } from '@/store/authStore';
import { problem } from '../loyalty/requests';

export type Dish = {
  imageUrl?: string | null;
  id: string;
  name: string;
  code: string;
  price: number;
  currency: string;
};
export type Ticket = {
  id: string;
  orderNumber: number;
  status: string;
  total: number;
  instructions?: string;
  linked: boolean;
  guest?: string;
  enteredBy?: string;
  collectedBy?: string;
  acknowledgedUtc?: string;
  escalated: boolean;
  items: { name: string; quantity: number; notes?: string; unitPrice: number }[];
};
export type Seat = {
  id: string;
  tableId: string;
  waiterId?: string;
  requestedUtc?: string;
  createdAtUtc: string;
  tickets: Ticket[];
};
export type Board = {
  area?: string | null;
  canCash: boolean;
  actor: string;
  name: string;
  currency: string;
  servicePercent: number;
  taxPercent: number;
  tables: { id: string; label: string; branch: string; serviceArea?: string | null }[];
  team: { serviceArea?: string | null; id: string; name: string }[];
  seats: Seat[];
};
export type Receipt = {
  restaurant: string;
  table: string;
  currency: string;
  offer?: string;
  visits?: { tickets: number[]; visit: number; itemPercent: number; billPercent: number; discount: number }[];
  servicePercent: number;
  taxPercent: number;
  lines: { number: number; name: string; unitPrice: number; quantity: number }[];
  amounts: { subtotal: number; discount: number; service: number; tax: number; total: number };
};
export type Sale = {
  id: string;
  createdAtUtc: string;
  cash: number;
  card: number;
  refundedUtc?: string;
  refundReason?: string;
  receipt: Receipt;
};
export type Shift = {
  id: string;
  createdAtUtc: string;
  closedUtc?: string;
  opening: number;
  counted: number;
  cash: number;
  card: number;
  expected: number;
  variance: number;
  refunds: number;
  count: number;
};
export type Register = {
  shifts: Shift[];
  recent: Sale[];
  rules: { title: string; percent: number; freeItem?: string }[];
  dishes: { name: string; id: string }[];
};
export function useBoard() {
  const user = useAuthStore((s) => s.user);
  return useQuery({
    queryKey: ['dining', user?.tenantId, user?.email],
    enabled: !!user && !['SuperAdmin', 'Kitchen'].includes(user.role),
    queryFn: async () => (await apiClient.get<Board>('/dining')).data,
    refetchInterval: 5000,
    retry: 1,
  });
}
export function useOperation<T = boolean>() {
  const client = useQueryClient();
  const mutation = useMutation({
    mutationFn: async ({ path, body }: { path: string; body: unknown }) =>
      (await apiClient.post<T>('/dining/' + path, body)).data,
    onSettled: async () => {
      await Promise.all(
        ['dining', 'kitchen', 'register', 'insights'].map((k) =>
          client.invalidateQueries({ queryKey: [k] }),
        ),
      );
    },
  });
  return {
    run: (path: string, body: unknown = {}, done?: (value: T) => void) =>
      void mutation
        .mutateAsync({ path, body })
        .then(done)
        .catch(() => undefined),
    pending: mutation.isPending,
    error: mutation.isError ? problem(mutation.error) : '',
    reset: mutation.reset,
  };
}
export const total = (seat: Seat) => seat.tickets.reduce((sum, t) => sum + t.total, 0);
export const secondary =
  'rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm font-medium hover:bg-slate-50 disabled:opacity-50';

export function tableStatus(seat?: Seat) {
  if (!seat) return 'Available';
  if (seat.requestedUtc) return 'Bill requested';
  if (seat.tickets.some((ticket) => ticket.status === 'Ready')) return 'Ready for pickup';
  return 'Occupied';
}
