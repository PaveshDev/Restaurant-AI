import { create } from 'zustand';
import { persist, createJSONStorage } from 'zustand/middleware';
import { useParams } from 'react-router-dom';
import type { Dish } from './orderClient';

type Line = Dish & { quantity: number; notes: string };
type Cart = { lines: Line[]; instructions: string; key: string };
export const empty: Cart = { lines: [], instructions: '', key: '' };
type Store = { carts: Record<string, Cart>; update: (token: string, change: Partial<Cart>) => void };
const useCart = create<Store>()(
  persist(
    (set) => ({
      carts: {},
      update: (token, change) =>
        set((state) => ({
          carts: {
            ...state.carts,
            [token]: { ...empty, ...state.carts[token], ...change, key: guestId() },
          },
        })),
    }),
    { name: 'restaurantai-cart', version: 1, storage: createJSONStorage(() => sessionStorage) },
  ),
);

export function useTableCart() {
  const { qrToken = '' } = useParams();
  const cart = useCart((s) => s.carts[qrToken] ?? empty);
  const update = useCart((s) => s.update);
  const count = cart.lines.reduce((sum, i) => sum + i.quantity, 0);
  const total = cart.lines.reduce((sum, i) => sum + i.quantity * i.price, 0);
  function change(dish: Dish, quantity: number, notes = '') {
    const lines = cart.lines.filter((i) => i.id !== dish.id);
    if (quantity > 0)
      lines.splice(
        Math.max(
          0,
          cart.lines.findIndex((i) => i.id === dish.id),
        ),
        0,
        {
          id: dish.id,
          name: dish.name,
          imageUrl: dish.imageUrl,
          price: dish.price,
          currency: dish.currency,
          quantity,
          notes,
        },
      );
    update(qrToken, { lines });
  }
  return { cart, count, total, change, qrToken, update };
}
import { guestId } from '@/api/guestId';
