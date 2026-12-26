import { useConfirmation } from '@/components/ui/useConfirmation';
import { useState } from 'react';
import { Settlement } from '../loyalty/Loyalty';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { StaffLayout } from '@/components/layout/StaffLayout';
import { apiClient } from '@/api/client';
import { useAuthStore } from '@/store/authStore';
import {
  action,
  field,
  panel,
  money,
  errorText,
  stages,
  useOrderUpdates,
  type Order,
} from './orderClient';

function Pages({
  page,
  setPage,
  more,
}: {
  page: number;
  setPage: (page: number) => void;
  more: boolean;
}) {
  if (page === 1 && !more) return null;
  return (
    <nav aria-label="Pages" className="flex justify-center gap-4 text-sm">
      <button
        className="underline disabled:opacity-40"
        disabled={page === 1}
        onClick={() => setPage(page - 1)}
      >
        Previous
      </button>
      Page {page}
      <button
        className="underline disabled:opacity-40"
        disabled={!more}
        onClick={() => setPage(page + 1)}
      >
        Next
      </button>
    </nav>
  );
}

function Ticket({ order, history }: { order: Order; history: boolean }) {
  const { ask, dialog } = useConfirmation();
  const kitchen = useAuthStore((s) => s.user?.role === 'Kitchen');
  const client = useQueryClient();
  const change = useMutation({
    networkMode: 'always',
    mutationFn: (body: { status: string; reason?: string }) =>
      apiClient.patch('/orders/' + order.id + '/status', body),
    onSettled: () => client.invalidateQueries({ queryKey: ['kitchen'] }),
  });
  const next = stages[stages.findIndex((s) => s === order.status) + 1];
  return (
    <article className={panel + ' text-sm break-words'}>
      {dialog}
      <header className="flex flex-wrap items-baseline justify-between gap-1">
        <h3 className="font-bold">
          #{order.orderNumber} · {order.tableLabel}
        </h3>
        <time className="text-xs text-slate-600">
          {history
            ? new Date(order.createdAtUtc).toLocaleString()
            : new Date(order.createdAtUtc).toLocaleTimeString([], {
                hour: '2-digit',
                minute: '2-digit',
              })}
        </time>
      </header>
      {order.allergyNote && (
        <div className="border-l-4 border-amber-600 bg-amber-50 p-2 text-amber-950">
          <strong>Check for allergy notes</strong>
          <p>{order.instructions}</p>
          {order.items
            .filter((i) => i.notes)
            .map((i) => (
              <p key={i.menuItemId}>
                {i.name} · {i.notes}
              </p>
            ))}
        </div>
      )}
      {!order.allergyNote && order.instructions && <p>{order.instructions}</p>}
      <ul>
        {order.items.map((i) => (
          <li key={i.menuItemId}>
            {i.quantity} × {i.name}
            {!order.allergyNote && i.notes && <p className="text-amber-900">{i.notes}</p>}
          </li>
        ))}
      </ul>
      {!kitchen && <Settlement order={order} />}
      {history ? (
        <p className="font-semibold">
          {order.status} · {money(order.total, order.currency)}
        </p>
      ) : kitchen && order.status === 'Ready' ? (
        <p className="font-medium text-teal-800">Waiting for pickup</p>
      ) : (
        <>
          <button
            className={action + ' w-full'}
            disabled={change.isPending}
            onClick={() => change.mutate({ status: next })}
          >
            {next === 'Accepted' ? 'Accept order' : next === 'Preparing' ? 'Start preparing' : 'Mark ' + next.toLowerCase()}
          </button>
          {!kitchen && order.status !== 'Served' && order.paymentStatus !== 'Paid' && (
            <button
              className="text-red-800 underline"
              disabled={change.isPending}
              onClick={async () => {
                const reason = (await ask({
                  title: 'Cancel order #' + order.orderNumber + '?',
                  message: 'This removes the order from the kitchen queue. Enter the reason for cancellation.',
                  details: [['Table', order.tableLabel]], input: 'reason', danger: true,
                  action: 'Cancel order', back: 'Keep order',
                }))?.reason;
                if (reason) change.mutate({ status: 'Cancelled', reason });
              }}
            >
              Cancel order
            </button>
          )}
          {change.isError && <p role="alert">{errorText(change.error)}</p>}
        </>
      )}
    </article>
  );
}

export function Kitchen({ history = false }: { history?: boolean }) {
  const tenant = useAuthStore((s) => s.user?.tenantId);
  const [page, setPage] = useState(1);
  const kitchen = useAuthStore((s) => s.user?.role === 'Kitchen');
  const [status, setStatus] = useState('');
  const [table, setTable] = useState('');
  const tables = useQuery({
    queryKey: ['order-tables', tenant],
    queryFn: async () => (await apiClient.get<{ id: string; label: string }[]>('/orders/tables')).data,
    enabled: history,
  });
  const [date, setDate] = useState('');
  const { live, newOrder, dismiss } = useOrderUpdates();
  const orders = useQuery({
    queryKey: ['kitchen', tenant, history, page, status, date, table],
    queryFn: async () =>
      (
        await apiClient.get<Order[]>('/orders', {
          params: {
            page,
            active: !history,
            status: status || undefined,
            date: date || undefined,
            table: table || undefined,
          },
        })
      ).data,
    refetchInterval: live ? 30000 : 5000,
  });
  return (
    <StaffLayout>
      <div className="space-y-4">
        <header className="service-title mb-6">
          <h1 className="text-xl font-semibold">{history ? 'Order history' : 'Kitchen board'}</h1>
          <span className="text-sm">{live ? 'Live updates' : 'Checking every 5s'}</span>
        </header>
        {newOrder && (
          <button
            role="status"
            className="w-full rounded-lg bg-emerald-100 p-3 font-semibold text-emerald-950"
            onClick={() => {
              setPage(1);
              dismiss();
            }}
          >
            New order #{newOrder} · Dismiss
          </button>
        )}
        {history && (
          <div className="flex flex-wrap gap-3">
            <select
              aria-label="Status"
              className={field + ' max-w-48'}
              value={status}
              onChange={(e) => {
                setStatus(e.target.value);
                setPage(1);
              }}
            >
              <option value="">All statuses</option>
              {[...stages, 'Cancelled'].map((s) => (
                <option key={s}>{s}</option>
              ))}
            </select>
            <select
              aria-label="Table"
              className={field + ' max-w-48'}
              value={table}
              onChange={(e) => {
                setTable(e.target.value);
                setPage(1);
              }}
            >
              <option value="">All tables</option>
              {tables.data?.map((t) => (
                <option key={t.id} value={t.id}>
                  {t.label}
                </option>
              ))}
            </select>
            <input
              type="date"
              aria-label="Order date (UTC)"
              className={field + ' max-w-48'}
              value={date}
              onChange={(e) => {
                setDate(e.target.value);
                setPage(1);
              }}
            />
          </div>
        )}
        {orders.isError && <p role="alert">{errorText(orders.error)}</p>}
        {orders.isLoading && <p>Loading orders…</p>}
        {!kitchen && orders.data?.length === 0 && (
          <p className="staff-blank">
            {history
              ? 'No orders match these filters.'
              : 'No active orders. New tickets will appear here.'}
          </p>
        )}
        {history ? (
          <div className="grid gap-3 md:grid-cols-2 lg:grid-cols-3">
            {orders.data?.map((order) => (
              <Ticket key={order.id} order={order} history />
            ))}
          </div>
        ) : (
          <div className="kitchen-board">
            {stages.slice(0, kitchen ? 4 : -1).map((stage) => {
              const tickets = orders.data?.filter((o) => o.status === stage) ?? [];
              if (!kitchen && !tickets.length) return null;
              return (
                <section key={stage} className="space-y-3">
                  <h2 className="flex justify-between p-2 font-semibold">
                    {stage}
                    <span>{tickets.length}</span>
                  </h2>
                  {!tickets.length && orders.data && <p className="px-2 pb-2 text-sm text-slate-600">No tickets</p>}
                  {tickets.map((order) => (
                    <Ticket key={order.id} order={order} history={false} />
                  ))}
                </section>
              );
            })}
          </div>
        )}
        <Pages page={page} setPage={setPage} more={orders.data?.length === 50} />
      </div>
    </StaffLayout>
  );
}

type Feedback = {
  orderId: string;
  orderNumber: number;
  tableLabel: string;
  rating: number;
  comment?: string;
  createdAtUtc: string;
};
export function FeedbackPage() {
  const tenant = useAuthStore((s) => s.user?.tenantId);
  const [page, setPage] = useState(1);
  const [rating, setRating] = useState('');
  const feedback = useQuery({
    queryKey: ['feedback', tenant, page, rating],
    queryFn: async () =>
      (await apiClient.get<Feedback[]>('/feedback', { params: { rating: rating || undefined, page } }))
        .data,
    refetchInterval: 30000,
  });
  return (
    <StaffLayout>
      <div className="space-y-4">
        <h1 className="text-xl font-semibold">Guest feedback</h1>
        <select
          aria-label="Rating"
          className={field + ' max-w-48'}
          value={rating}
          onChange={(e) => {
            setRating(e.target.value);
            setPage(1);
          }}
        >
          <option value="">All ratings</option>
          {[1, 2, 3, 4, 5].map((n) => (
            <option key={n} value={n}>
              {n} / 5
            </option>
          ))}
        </select>
        {feedback.isLoading && <p>Loading feedback…</p>}
        {feedback.isError && <p role="alert">{errorText(feedback.error)}</p>}
        {feedback.data?.length === 0 && <p>No feedback for this selection.</p>}
        {feedback.data?.map((f) => (
          <article
            className={panel + (f.rating <= 3 ? ' border-l-4 border-l-amber-600' : '')}
            key={f.orderId}
          >
            <h2 className="font-semibold">
              {f.rating}/5 · Order #{f.orderNumber} · {f.tableLabel}{' '}
              {f.rating <= 3 && '· Needs attention'}
            </h2>
            <p className="break-words">{f.comment}</p>
            <time className="text-xs text-slate-600">{new Date(f.createdAtUtc).toLocaleString()}</time>
          </article>
        ))}
        <Pages page={page} setPage={setPage} more={feedback.data?.length === 50} />
      </div>
    </StaffLayout>
  );
}
