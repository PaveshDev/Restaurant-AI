import { useConfirmation } from '@/components/ui/useConfirmation';
import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useParams } from 'react-router-dom';
import { publicApiClient } from '@/api/client';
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

function Experience({
  path,
  order,
  refresh,
}: {
  path: string;
  order: Order;
  refresh: (order: Order) => void;
}) {
  const [rating, setRating] = useState(0);
  const [comment, setComment] = useState('');
  const feedback = useMutation({
    networkMode: 'always',
    mutationFn: async () =>
      (await publicApiClient.post<Order>(path + '/feedback', { rating, comment })).data,
    onSuccess: refresh,
  });
  const invitation = useQuery({
    queryKey: ['invitation', path],
    queryFn: async () =>
      (await publicApiClient.get<{ url: string | null }>(path + '/review-invitation')).data,
  });
  return (
    <section className={panel}>
      <h2 className="text-lg font-semibold">How was your experience?</h2>
      {order.rating ? (
        <p role="status">
          {order.rating <= 3
            ? 'Thank you. Your feedback has been shared privately with the restaurant team.'
            : 'Thank you for sharing your feedback.'}
        </p>
      ) : (
        <form
          className="space-y-3"
          onSubmit={(e) => {
            e.preventDefault();
            feedback.mutate();
          }}
        >
          <fieldset>
            <legend className="text-sm">Rate your visit</legend>
            {[1, 2, 3, 4, 5].map((n) => (
              <button
                key={n}
                type="button"
                aria-label={n + ' stars'}
                aria-pressed={rating === n}
                className={'size-11 text-3xl ' + (n <= rating ? 'text-amber-600' : 'text-slate-400')}
                onClick={() => setRating(n)}
              >
                ★
              </button>
            ))}
          </fieldset>
          <label className="block text-sm">
            Private comment (optional)
            <textarea
              className={field}
              maxLength={500}
              value={comment}
              onChange={(e) => setComment(e.target.value)}
            />
          </label>
          <button disabled={!rating || feedback.isPending} className={action}>
            Send feedback
          </button>
          {feedback.isError && <p role="alert">{errorText(feedback.error)}</p>}
        </form>
      )}
      {invitation.data?.url && (
        <a
          className="block border-t border-slate-200 pt-3 text-sm font-semibold underline"
          href={invitation.data.url}
          target="_blank"
          rel="noopener noreferrer"
          onClick={() => {
            void publicApiClient.post(path + '/review-invitation/click').catch(() => undefined);
          }}
        >
          Leave a review on Google ↗
        </a>
      )}
      {invitation.isError && (
        <button onClick={() => invitation.refetch()}>Retry loading review link</button>
      )}
    </section>
  );
}

export function Tracking() {
  const { ask, dialog } = useConfirmation();
  const { trackingToken = '' } = useParams();
  const path = '/public/orders/' + encodeURIComponent(trackingToken);
  const client = useQueryClient();
  const { live } = useOrderUpdates(trackingToken);
  const queryKey = ['tracking', trackingToken];
  const query = useQuery({
    queryKey,
    queryFn: async () => (await publicApiClient.get<Order>(path)).data,
    refetchInterval: live ? 30000 : 5000,
    retry: 1,
  });
  const refresh = (order: Order) => client.setQueryData(queryKey, order);
  const cancel = useMutation({
    networkMode: 'always',
    mutationFn: async () => (await publicApiClient.post<Order>(path + '/cancel')).data,
    onSuccess: refresh,
    onError: () => query.refetch(),
  });
  const bill = useMutation({ mutationFn: () => publicApiClient.post(path + '/bill') });
  const order = query.data;
  if (!order)
    return (
      <main className="p-6" role="status">
        {query.isError ? errorText(query.error) : 'Loading your order…'}
      </main>
    );
  const served = order.status === 'Served' || order.status === 'Completed';
  return (
    <main className="mx-auto max-w-xl space-y-4 p-4 text-slate-900">
      {dialog}
      <header className="flex items-center justify-between">
        <div>
          <p className="text-sm">{order.tableLabel}</p>
          <h1 className="text-2xl font-semibold">Order #{order.orderNumber}</h1>
        </div>
        <span className="text-sm text-slate-600">
          {query.isError ? 'Reconnecting…' : live ? 'Live updates' : 'Checking every 5s'}
        </span>
      </header>
      <section className={panel} aria-live="polite">
        <h2 className="font-semibold text-lg">{order.status}</h2>
        {order.status !== 'Cancelled' && (
          <ol>
            {stages.map((stage) => {
              const event = order.history.find((h) => h.status === stage);
              return (
                <li
                  key={stage}
                  aria-current={stage === order.status ? 'step' : undefined}
                  className={
                    'flex gap-3 py-1.5 text-sm ' + (event ? 'text-emerald-800' : 'text-slate-500')
                  }
                >
                  <span aria-hidden>{event ? '✓' : '○'}</span>
                  {stage}
                  {event && (
                    <time className="ml-auto">
                      {new Date(event.atUtc).toLocaleTimeString([], {
                        hour: '2-digit',
                        minute: '2-digit',
                      })}
                    </time>
                  )}
                </li>
              );
            })}
          </ol>
        )}
        {order.status === 'Placed' && (
          <button
            className="text-sm text-red-800 underline"
            disabled={cancel.isPending}
            onClick={async () => {
              if (await ask({
                title: 'Cancel order #' + order.orderNumber + '?',
                message: 'This cancels the entire order. If you change your mind, you’ll need to order again.',
                details: [['Order total', money(order.total, order.currency)]],
                action: 'Cancel order', back: 'Keep order', danger: true,
              })) cancel.mutate();
            }}
          >
            Cancel order
          </button>
        )}
        {served && order.hasSeating && order.paymentStatus === 'Unpaid' && (
          bill.isSuccess ? <p role="status">Bill requested. Your waiter will bring it to the table.</p> :
          <button className={action} disabled={bill.isPending} onClick={() => bill.mutate()}>Request bill</button>
        )}
        {bill.isError && <p role="alert">{errorText(bill.error)}</p>}
        {order.paymentStatus === 'Paid' && <p>{order.refunded ? 'Refunded' : 'Paid at the till'}</p>}
        {cancel.isError && <p role="alert">{errorText(cancel.error)}</p>}
      </section>
      {served && <Experience path={path} order={order} refresh={refresh} />}
      <section className={panel}>
        {order.items.map((item) => (
          <div key={item.menuItemId} className="flex justify-between gap-3 text-sm">
            <span>
              {item.quantity} × {item.name}
              <small className="block break-all">{item.notes}</small>
            </span>
            {money(item.unitPrice * item.quantity, order.currency)}
          </div>
        ))}
        {order.instructions && <p className="break-all text-sm">{order.instructions}</p>}
        <p className="border-t border-slate-200 pt-3 font-semibold">
          Total · {money(order.total, order.currency)}
        </p>
        {order.status !== 'Cancelled' && <p className="text-sm">Pay at your table or the counter.</p>}
      </section>
    </main>
  );
}
