import type { HubConnection } from '@microsoft/signalr';
import { useEffect, useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { useAuthStore } from '@/store/authStore';
import { publicApiClient } from '@/api/client';
import axios from 'axios';

export const stages = ['Placed', 'Accepted', 'Preparing', 'Ready', 'Served', 'Completed'] as const;
export type Status = (typeof stages)[number] | 'Cancelled';
export type Dish = { imageUrl?: string | null; id: string; name: string; price: number; currency: string };
export type Order = {
  id: string;
  orderNumber: number;
  paymentStatus: 'Unpaid' | 'Paid';
  tableLabel: string;
  status: Status;
  instructions?: string;
  items: { menuItemId: string; name: string; unitPrice: number; quantity: number; notes?: string }[];
  history: { status: Status; atUtc: string }[];
  total: number;
  currency: string;
  createdAtUtc: string;
  rating?: number;
  allergyNote: boolean;
  hasSeating: boolean;
  refunded: boolean;
};
export const money = (amount: number, currency: string) =>
  new Intl.NumberFormat('en-LK', { style: 'currency', currency, currencyDisplay: 'code' }).format(amount);
export const field = 'mt-1 block w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-base';
export const action =
  'inline-flex justify-center rounded-lg bg-slate-900 px-4 py-2.5 text-sm font-semibold text-white hover:bg-slate-700 disabled:opacity-50';
export const panel = 'rounded-xl border border-slate-200 bg-white p-4 space-y-3';
export function errorText(error: unknown) {
  if (axios.isAxiosError(error)) {
    if (error.response?.status === 429) return 'Too many requests. Wait a minute and try again.';
    if (error.response?.status === 404) return 'This link is unavailable. Please ask your server.';
    if (error.response?.data?.detail) return error.response.data.detail;
  }
  return 'Could not connect. Check your connection and try again.';
}

export function useOrderUpdates(token?: string) {
  const waiter = useAuthStore(s => s.user?.role === 'RestaurantStaff');
  const client = useQueryClient();
  const [live, setLive] = useState(false);
  const [newOrder, setNewOrder] = useState<number>();
  useEffect(() => {
    if (waiter && !token) return;
    let disposed = false;
    const hub = new URL(
      '/hubs/orders',
      new URL(publicApiClient.defaults.baseURL!, window.location.href),
    );
    let active: HubConnection | undefined;
    async function connect() {
      const { HubConnectionBuilder, LogLevel } = await import('@microsoft/signalr');
      if (disposed) return;
      const connection = new HubConnectionBuilder()
        .withUrl(
          hub.href,
          token ? {} : { accessTokenFactory: () => useAuthStore.getState().accessToken ?? '' },
        )
        .withAutomaticReconnect()
        .configureLogging(LogLevel.None)
        .build();
      active = connection;
      const refresh = () => {
        if (!token) void client.invalidateQueries({ queryKey: ['dining'] });
        void client.invalidateQueries({ queryKey: token ? ['tracking', token] : ['kitchen'] });
      };
      connection.on('NewOrderPlaced', (event: { orderNumber: number }) => {
        setNewOrder(event.orderNumber);
        refresh();
      });
      connection.on('OrderStatusChanged', refresh);
      connection.on('OrderCancelled', refresh);
      async function join() {
        if (token) await connection.invoke('Track', token);
        if (!disposed) {
          setLive(true);
          refresh();
        }
      }
      connection.onreconnected(() => {
        void join().catch(() => setLive(false));
      });
      connection.onreconnecting(() => setLive(false));
      connection.onclose(() => {
        if (!disposed) setLive(false);
      });
      await connection.start();
      await join();
    }
    void connect().catch(() => {
      if (!disposed) setLive(false);
    });
    return () => {
      disposed = true;
      void active?.stop();
    };
  }, [client, token, waiter]);
  return { live, newOrder, dismiss: () => setNewOrder(undefined) };
}
