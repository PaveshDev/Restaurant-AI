import { useConfirmation } from '@/components/ui/useConfirmation';
import { Link } from 'react-router-dom';
import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/api/client';
import { StaffLayout } from '@/components/layout/StaffLayout';
import { useAuthStore } from '@/store/authStore';
import { action, field, panel, money, type Order } from '../orders/orderClient';
import { problem, download } from './requests';
export type Reward = {
  checkout?: { dish?: string; percent: number } | null;
  id: string;
  title: string;
  code: string;
  status: string;
  expiresAtUtc: string;
};
type Guest = {
  id: string;
  name: string;
  balance: number;
  rewards: Reward[];
  ledger: { id: string; kind: string; delta: number; reason: string; reference: string }[];
};
type Item = { id: string; name: string; cost: number; days: number; active: boolean };
type Settings = {
  rules: Record<string, string | number>;
  catalogue: Item[];
  branches: { id: string; name: string }[];
};
const labels: Record<string, string> = {
  signupBonus: 'One-time signup points',
  pointsRate: 'Points per currency unit',
  redemptionBonus: 'Points per redemption',
  referralLimit: 'Referrals per guest each month',
  referralDays: 'Offer validity (days)',
  friendOffer: 'Friend discount',
  hostOffer: 'Referrer discount',
  attributionDays: 'Attribution window (days)',
};

export function Settlement({ order }: { order: Order }) {
  const { ask, dialog } = useConfirmation();
  const client = useQueryClient();
  const [phone, setPhone] = useState('');
  const [linked, setLinked] = useState('');
  const change = useMutation({
    mutationFn: async (attach: boolean) => {
      const path = '/loyalty/orders/' + order.id;
      if (attach) {
        const { data } = await apiClient.post<Guest>('/loyalty/lookup', { phone });
        await apiClient.post(path + '/attach', { customerId: data.id });
        setLinked(data.name);
        setPhone('');
      } else await apiClient.post(path + '/paid', {});
    },
    onSuccess: () => client.invalidateQueries({ queryKey: ['kitchen'] }),
  });
  if (order.status === 'Cancelled') return null;
  if (order.refunded) return <strong>Refunded</strong>;
  if (order.hasSeating && order.paymentStatus !== 'Paid')
    return <div className="py-1"><Link className="underline" to="/cashier">Settle at cashier</Link></div>;
  if (order.paymentStatus === 'Paid')
    return (
      <strong className="text-emerald-800">Paid · {money(order.total, order.currency)}</strong>
    );
  return (
    <details>
      <summary className="cursor-pointer font-medium">
        Settlement · {money(order.total, order.currency)}
      </summary>
      {dialog}
      <div className="space-y-3 pt-3">
        {linked ? (
          <p>Linked to {linked}</p>
        ) : (
          <form
            onSubmit={(e) => {
              e.preventDefault();
              change.mutate(true);
            }}
          >
            <label>
              Link an anonymous order by phone
              <input
                className={field}
                type="tel"
                required
                value={phone}
                onChange={(e) => setPhone(e.target.value)}
              />
            </label>
            <button className="underline" disabled={change.isPending}>
              Attach customer
            </button>
          </form>
        )}
        <button
          className={action}
          disabled={change.isPending || !!phone}
          onClick={async () => {
            if (await ask({
              title: 'Confirm payment',
              message: 'Only mark this order paid once the cashier has received payment.',
              details: [['Order', '#' + order.orderNumber]],
              total: ['Total received', money(order.total, order.currency)],
              action: 'Mark as paid',
            }))
              change.mutate(false);
          }}
        >
          Mark order as paid
        </button>
        {change.isError && <p role="alert">{problem(change.error)}</p>}
      </div>
    </details>
  );
}

export function Loyalty() {
  const { ask, dialog } = useConfirmation();
  const user = useAuthStore((s) => s.user);
  const manage = ['RestaurantOwner', 'RestaurantManager'].includes(user?.role ?? '');
  const [phone, setPhone] = useState(false);
  const [term, setTerm] = useState('');
  const [guest, setGuest] = useState<Guest>();
  const [url, setUrl] = useState('');
  const [notice, setNotice] = useState('');
  const settings = useQuery({
    queryKey: ['loyalty', user?.tenantId],
    queryFn: async () => (await apiClient.get<Settings>('/loyalty/settings')).data,
  });
  const [search, setSearch] = useState({});
  const [branch, setBranch] = useState('');
  const [order, setOrder] = useState('');
  const orders = useQuery({
    queryKey: ['link-orders', user?.tenantId],
    queryFn: async () => (await apiClient.get<Order[]>('/orders?active=false')).data,
    enabled: !!guest,
  });
  const customer = '/loyalty/customers/' + guest?.id;
  const rights = '/insights/customers/' + guest?.id;
  const load = async (query: object) =>
    setGuest((await apiClient.post<Guest>('/loyalty/lookup', query)).data);
  const work = useMutation({
    mutationFn: async (fn: () => Promise<void>) => {
      setNotice('');
      await fn();
    },
  });
  function post(path: string, body: object = {}, message = 'Saved') {
    work.mutate(async () => {
      await apiClient.post('/loyalty/' + path, body);
      await load(search);
      setNotice(message);
    });
  }
  function editItem(item?: Item) {
    return (
      <form
        key={item?.id ?? 'new'}
        className="flex flex-wrap items-end gap-3 border-t pt-3"
        onSubmit={(e) => {
          e.preventDefault();
          const form = e.currentTarget;
          const data = new FormData(form);
          work.mutate(async () => {
            await apiClient.put('/loyalty/catalogue', {
              id: item?.id,
              name: data.get('name'),
              cost: Number(data.get('cost')),
              days: Number(data.get('days')),
              active: data.has('active'),
            });
            await settings.refetch();
            if (!item) form.reset();
            setNotice('Catalogue saved');
          });
        }}
      >
        <label className="grow">
          Reward name
          <input className={field} required name="name" defaultValue={item?.name} />
        </label>
        <label>
          Points
          <input
            className={field + ' max-w-28'}
            type="number"
            min="1"
            required
            name="cost"
            defaultValue={item?.cost}
          />
        </label>
        <label>
          Days
          <input
            className={field + ' max-w-24'}
            type="number"
            min="1"
            max="365"
            required
            name="days"
            defaultValue={item?.days ?? 30}
          />
        </label>
        <label>
          <input type="checkbox" name="active" defaultChecked={item?.active ?? true} /> Active
        </label>
        <button className={action}>{item ? 'Save' : 'Add reward'}</button>
      </form>
    );
  }
  return (
    <StaffLayout>
      {dialog}
      <fieldset disabled={work.isPending} className="min-w-0 space-y-5 text-sm">
        <h2 className="text-xl font-semibold">Rewards & loyalty</h2>
        <form
          className={panel}
          onSubmit={(e) => {
            e.preventDefault();
            const query = phone ? { phone: term } : { code: term };
            setGuest(undefined);
            setUrl('');
            setSearch(query);
            setOrder('');
            setBranch('');
            work.mutate(() => load(query));
          }}
        >
          <div className="flex flex-wrap items-end gap-3">
            <label>
              Find by
              <select
                className={field}
                value={phone ? 'phone' : 'code'}
                onChange={(e) => {
                  setPhone(e.target.value === 'phone');
                  setTerm('');
                }}
              >
                <option value="code">Reward code</option>
                <option value="phone">Phone number</option>
              </select>
            </label>
            <label className="grow">
              {phone ? 'Customer phone' : 'Customer code'}
              <input
                className={field}
                type={phone ? 'tel' : 'text'}
                placeholder={phone ? '077 123 4567' : 'Enter the code shown by the guest'}
                required
                value={term}
                onChange={(e) => setTerm(e.target.value)}
              />
            </label>
            <button className={action}>Look up</button>
          </div>
        </form>
        {work.isPending && <p role="status">Working…</p>}
        {(work.isError || settings.isError) && (
          <p role="alert" className="text-red-800">
            {problem(work.error ?? settings.error)}
          </p>
        )}
        {notice && (
          <p role="status" className="text-emerald-800">
            {notice}
          </p>
        )}
        {guest && (
          <div className="grid gap-4 lg:grid-cols-[2fr_1fr]">
            <section className={panel}>
              <h3 className="text-lg font-semibold">
                {guest.name} · {guest.balance} points
              </h3>
              <p>Apply the discount at the till. Each code can be used once.</p>
              {guest.rewards.some((r) => r.status === 'Active' && !r.checkout) && <div className="flex flex-wrap gap-3">
                <label>
                  Branch
                  <select
                    className={field}
                    value={branch}
                    onChange={(e) => setBranch(e.target.value)}
                  >
                    <option value="">Optional</option>
                    {settings.data?.branches.map((b) => (
                      <option key={b.id} value={b.id}>
                        {b.name}
                      </option>
                    ))}
                  </select>
                </label>
                <label>
                  Order
                  <select
                    className={field}
                    value={order}
                    onChange={(e) => setOrder(e.target.value)}
                  >
                    <option value="">Optional</option>
                    {orders.data
                      ?.filter((o) => o.status !== 'Cancelled')
                      .map((o) => (
                        <option key={o.id} value={o.id}>
                          #{o.orderNumber} · {o.tableLabel} ·{' '}
                          {new Date(o.createdAtUtc).toLocaleDateString()}
                        </option>
                      ))}
                  </select>
                </label>
              </div>}
              {!guest.rewards.length && <p>No rewards issued.</p>}
              {guest.rewards.map((r) => (
                <div
                  key={r.id}
                  className="flex flex-wrap items-center justify-between gap-3 border-t py-3"
                >
                  <div>
                    <strong>{r.title}</strong>
                    <p className="font-mono">{r.code}</p>
                    <p>
                      {r.status} · Expires {new Date(r.expiresAtUtc).toLocaleString()}
                    </p>
                  </div>
                  {r.status === 'Active' && r.checkout && (
                    <div className="rounded-lg bg-emerald-50 p-3 text-sm text-emerald-950">
                      <strong>{r.checkout.dish ? 'One free ' + r.checkout.dish : r.checkout.percent + '% off the ticket'}</strong>
                      <p>Enter the code under Discounts at the cashier. Payment uses the code.</p>
                    </div>
                  )}
                  {r.status === 'Active' && !r.checkout && (
                    <button
                      className={action}
                      onClick={async () => {
                        if (await ask({
                          title: 'Redeem reward?',
                          message: 'This reward will be marked as used.',
                          details: [['Member', guest.name], ['Reward', r.title]],
                          action: 'Redeem reward',
                        }))
                          post(
                            'rewards/' + r.id + '/redeem',
                            { branchId: branch || null, orderId: order || null },
                            'Reward redeemed',
                          );
                      }}
                    >
                      Redeem
                    </button>
                  )}
                  {r.status === 'Redeemed' && user?.role === 'RestaurantManager' && (
                    <button
                      className="underline"
                      onClick={async () => {
                        const reason = (await ask({
                          title: 'Void redemption?', message: 'Explain why this redemption should be voided.',
                          details: [['Member', guest.name], ['Reward', r.title]],
                          input: 'reason', danger: true, action: 'Void redemption',
                        }))?.reason;
                        if (reason) post('rewards/' + r.id + '/void', { reason });
                      }}
                    >
                      Void redemption
                    </button>
                  )}
                </div>
              ))}
              <h3 className="font-semibold">Points activity</h3>
              {guest.ledger.map((x) => (
                <div key={x.id} className="flex flex-wrap gap-2 border-t pt-2">
                  <span className="grow">
                    {x.reason} · {x.delta > 0 ? '+' : ''}
                    {x.delta}
                  </span>
                  {manage &&
                    !['Reverse', 'Bonus'].includes(x.kind) &&
                    !guest.ledger.some((t) => t.reference === x.id) && (
                      <button
                        className="underline"
                        onClick={async () => {
                          const reason = (await ask({
                            title: 'Reverse points?', message: 'This undoes the points change and keeps a record of the reversal.',
                            details: [['Member', guest.name], ['Original entry', x.reason], ['Points change', String(-x.delta)]],
                            input: 'reason', danger: true, action: 'Reverse points',
                          }))?.reason;
                          if (reason) post('ledger/' + x.id + '/reverse', { reason });
                        }}
                      >
                        Reverse
                      </button>
                    )}
                </div>
              ))}
            </section>
            <aside className={panel}>
              <h3 className="font-semibold">Exchange points</h3>
              {!settings.data?.catalogue.some((i) => i.active) && (
                <p>No active catalogue rewards.</p>
              )}
              {settings.data?.catalogue
                .filter((i) => i.active)
                .map((i) => (
                  <button
                    key={i.id}
                    className={action + ' w-full'}
                    disabled={guest.balance < i.cost || work.isPending}
                    onClick={async () => {
                      if (await ask({
                        title: 'Exchange points?', message: 'Points are deducted now. The new reward code is valid for ' + i.days + ' days.',
                        details: [['Member', guest.name], ['Reward', i.name], ['Cost', i.cost + ' points']],
                        total: ['New balance', (guest.balance - i.cost) + ' points'], action: 'Exchange points',
                      }))
                        post('customers/' + guest.id + '/exchange/' + i.id, {}, 'Points exchanged. The new code appears under the customer’s rewards.');
                    }}
                  >
                    {i.name} · {i.cost} pts
                  </button>
                ))}
              {manage && (
                <button
                  className="block underline"
                  onClick={async () => {
                    const adjustment = await ask({
                      title: 'Adjust points', message: 'Enter a positive number to add points or a negative number to subtract them.',
                      details: [['Member', guest.name], ['Balance', guest.balance + ' points']],
                      input: 'adjustment', action: 'Apply adjustment',
                    });
                    if (adjustment) post('customers/' + guest.id + '/adjust', adjustment);
                  }}
                >
                  Adjust points
                </button>
              )}
              <h3 className="border-t pt-3 font-semibold">Customer wallet</h3>
              <button
                className="underline"
                onClick={() =>
                  work.mutate(async () =>
                    setUrl((await apiClient.post(customer + '/wallet')).data.url),
                  )
                }
              >
                Issue replacement link
              </button>
              {url && (
                <a
                  className="block break-all text-emerald-800 underline"
                  href={url}
                  target="_blank"
                  rel="noreferrer"
                >
                  {url}
                </a>
              )}
              <button
                className="block underline"
                onClick={() =>
                  work.mutate(async () => {
                    await apiClient.delete(customer + '/wallet');
                    setUrl('');
                    setNotice('Link revoked');
                  })
                }
              >
                Revoke link
              </button>
              {user?.role === 'RestaurantOwner' && (
                <>
                  <button
                    className="block underline"
                    onClick={() => work.mutate(() => download(rights, 'customer.json'))}
                  >
                    Export customer data
                  </button>
                  <button
                    className="block text-red-800 underline"
                    onClick={async () => {
                      if (await ask({
                        title: 'Anonymise customer?',
                        message: 'This permanently removes identifying details and cancels pending messages. You cannot undo this action.',
                        details: [['Customer', guest.name]], danger: true, action: 'Anonymise customer',
                      }))
                        work.mutate(async () => {
                          await apiClient.delete(rights);
                          setGuest(undefined);
                          setTerm('');
                          setUrl('');
                          setNotice('Customer anonymised');
                        });
                    }}
                  >
                    Anonymise customer
                  </button>
                </>
              )}
            </aside>
          </div>
        )}
        {manage && settings.data && (
          <details className={panel}>
            <summary className="cursor-pointer font-semibold">
              Programme settings & reward catalogue
            </summary>
            <form
              className="grid gap-4 sm:grid-cols-2"
              onSubmit={(e) => {
                e.preventDefault();
                const data = new FormData(e.currentTarget);
                work.mutate(async () => {
                  await apiClient.put(
                    '/loyalty/settings',
                    Object.fromEntries(
                      Object.entries(settings.data.rules).map(([k, v]) => [
                        k,
                        typeof v === 'number' ? Number(data.get(k)) : data.get(k),
                      ]),
                    ),
                  );
                  await settings.refetch();
                  setNotice('Programme saved');
                });
              }}
            >
              {Object.entries(settings.data.rules).map(([k, v]) => (
                <label key={k}>
                  {labels[k]}
                  <input
                    className={field}
                    defaultValue={v}
                    name={k}
                    required
                    type={typeof v === 'number' ? 'number' : 'text'}
                    step={k === 'pointsRate' ? 'any' : undefined}
                  />
                </label>
              ))}
              <button className={action + ' self-end'}>Save programme</button>
            </form>
            {settings.data.catalogue.map(editItem)}
            {editItem()}
          </details>
        )}
      </fieldset>
    </StaffLayout>
  );
}
