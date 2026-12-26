import './checkout.css';
import { publicScanApi } from '@/api/publicScanApi';
import { DishPhoto } from '@/features/menu/DishPhoto';
import { empty, useTableCart } from './useTableCart';
import { Link, useNavigate } from 'react-router-dom';
import { useMutation, useQuery } from '@tanstack/react-query';
import { publicApiClient } from '@/api/client';
import { action, field, money, errorText, type Dish } from './orderClient';

export function AddDish({ dish }: { dish: Dish }) {
  const { cart, count, change } = useTableCart();
  const line = cart.lines.find((i) => i.id === dish.id);
  return (
    <button
      className={action}
      type="button"
      aria-label={'Add ' + dish.name}
      disabled={count >= 30 || line?.quantity === 10}
      onClick={() => change(dish, (line?.quantity ?? 0) + 1, line?.notes)}
    >
      + Add{line ? ' Â· ' + line.quantity : ''}
    </button>
  );
}

export function CartLink() {
  const { cart, count, total, qrToken } = useTableCart();
  if (!count) return null;
  return (
    <div className="sticky bottom-0 z-10 bg-white p-3 border-t border-slate-200">
      <Link
        to={'/scan/' + encodeURIComponent(qrToken) + '/cart'}
        className="mx-auto flex max-w-2xl items-center justify-between gap-3 rounded-lg bg-slate-900 px-4 py-3 text-sm font-semibold text-white hover:bg-slate-700"
      >
        <span>View cart ({count})</span>
        <span>{money(total, cart.lines[0].currency)}</span>
      </Link>
    </div>
  );
}

export function Checkout() {
  const { cart, count, total, qrToken, change, update } = useTableCart();
  const navigate = useNavigate();
  const { data: restaurant } = useQuery({
    queryKey: ['public-scan', qrToken],
    queryFn: () => publicScanApi.getScanInfo(qrToken),
    enabled: Boolean(qrToken),
    retry: false,
  });
  const path = '/scan/' + encodeURIComponent(qrToken);
  const order = useMutation({
    networkMode: 'always',
    mutationFn: async () =>
      (
        await publicApiClient.post<{ trackingToken: string }>(
          '/public' + path + '/orders',
          {
            instructions: cart.instructions,
            items: cart.lines.map(({ id, quantity, notes }) => ({ menuItemId: id, quantity, notes })),
          },
          {
            headers: {
              'Idempotency-Key': cart.key,
              'X-Visit-Session': sessionStorage.getItem('visit-' + qrToken),
            },
            withCredentials: true,
          },
        )
      ).data,
    onSuccess: (receipt) => {
      update(qrToken, empty);
      navigate('/order/' + receipt.trackingToken, { replace: true });
    },
  });
  return (
    <main className="checkout">
      <title>Your cart</title>
      <header>
        <Link to={path + '/menu'}>&#8592; Back to menu</Link>
        <strong>{restaurant?.restaurantName}</strong>
        <span>{restaurant?.tableLabel}</span>
      </header>
      <div className="cart-heading">
        <h1>Your cart</h1>
        {count > 0 && (
          <button disabled={order.isPending} onClick={() => update(qrToken, empty)}>Clear cart</button>
        )}
      </div>
      {!count ? (
        <section className="cart-empty">
          <h2>Your cart is empty</h2>
          <Link to={path + '/menu'}>Browse the menu</Link>
        </section>
      ) : (
        <fieldset disabled={order.isPending}>
          <div className="cart-items">
            {cart.lines.map((line) => (
              <section key={line.id} className="cart-line">
                <DishPhoto src={line.imageUrl} size={256} className="cart-photo" />
                <div className="cart-details">
                  <h2>{line.name}</h2>
                  <small>{money(line.price, line.currency)} each</small>
                  <div className="cart-actions">
                    <div>
                      <button aria-label={'Decrease ' + line.name}
                        onClick={() => change(line, line.quantity - 1, line.notes)}>&minus;</button>
                      <strong aria-live="polite">{line.quantity}</strong>
                      <button aria-label={'Increase ' + line.name}
                        disabled={line.quantity >= 10 || count >= 30}
                        onClick={() => change(line, line.quantity + 1, line.notes)}>+</button>
                    </div>
                    <button aria-label={'Remove ' + line.name} onClick={() => change(line, 0)}>Remove</button>
                  </div>
                </div>
                <b>{money(line.price * line.quantity, line.currency)}</b>
                <details>
                  <summary>{line.notes ? 'Edit dish note' : 'Add dish note'}</summary>
                  <input className={field} maxLength={500} value={line.notes}
                    aria-label={'Note for ' + line.name} placeholder="e.g. No onions"
                    onChange={(e) => change(line, line.quantity, e.target.value)} />
                </details>
              </section>
            ))}
            <Link to={path + '/menu#menu'}>+ Add more dishes</Link>
          </div>
          <aside>
            <h2>Order summary</h2>
            <p>{count} {count === 1 ? 'item' : 'items'}</p>
            <label className="block text-sm font-medium">
              Special instructions or allergies
              <textarea
                className={field}
                maxLength={500}
                value={cart.instructions}
                onChange={(e) => update(qrToken, { instructions: e.target.value })}
              />
            </label>
            <p className="text-sm text-amber-900">
              Tell your server about any allergies before placing your order.
            </p>
            <div className="cart-total" aria-live="polite">
              Estimated total <span>{money(total, cart.lines[0].currency)}</span>
            </div>
            <p className="text-sm text-slate-600">
              Pay at your table or the counter. Current menu prices apply at checkout.
            </p>
            {order.isError && (
              <p role="alert" className="text-red-800">
                {errorText(order.error)}
              </p>
            )}
            <button className="cart-submit" onClick={() => order.mutate()}>
              {order.isPending ? 'Sendingâ€¦' : 'Place order'}
            </button>
          </aside>
        </fieldset>
      )}
    </main>
  );
}
