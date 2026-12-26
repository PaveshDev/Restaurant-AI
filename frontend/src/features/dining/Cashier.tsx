import { PairGuest } from './PairGuest';
import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { apiClient } from '@/api/client';
import { action, field, money, panel } from '../orders/orderClient';
import {
  useOperation,
  secondary,
  type Board,
  type Seat,
  type Receipt,
  type Sale,
  type Register,
  type Shift,
} from './dining';

type Quote = { receipt: Receipt; version: string; guests: Record<number, string> };
function Slip({ receipt: r, sale }: { receipt: Receipt; sale?: Sale }) {
  const amount = (n: number) => money(n, r.currency);
  const row = (label: string, n: number) => (
    <div className="flex justify-between gap-4">
      <span>{label}</span>
      <span>{amount(n)}</span>
    </div>
  );
  return (
    <article className="receipt space-y-2 text-sm tabular-nums">
      <h3 className="font-semibold">
        {r.restaurant} · {r.table}
      </h3>
      <p>
        {sale
          ? (sale.refundedUtc ? 'Refunded' : 'Paid') +
            ' · ' +
            sale.id.slice(0, 8).toUpperCase() +
            ' · ' +
            new Date(sale.createdAtUtc).toLocaleString()
          : 'Bill preview · unpaid'}
      </p>
      <div className="space-y-1 border-y border-slate-200 py-3">
        {r.lines.map((x, i) => (
          <div key={i}>
            {row('#' + x.number + ' · ' + x.quantity + ' × ' + x.name, x.quantity * x.unitPrice)}
          </div>
        ))}
      </div>
      {r.visits?.map((v) => (
        <section key={v.tickets[0]} className="rounded-lg bg-emerald-50 p-3 text-emerald-950">
          <strong>Visit {v.visit} &middot; #{v.tickets.join(', #')}</strong>
          {v.discount > 0 && (
            <p>{v.itemPercent > 0 && v.itemPercent + '% per item, then '}{v.billPercent}% off the bill &middot; Saved {amount(v.discount)}</p>
          )}
          <p className="text-xs">
            {v.visit < 3 ? '5% off from visit 4' :
              v.visit < 5 ? 'Next visit earns 5% off the bill' :
              v.visit < 10 ? 'Next visit earns 5% per item, then 3% off the bill' :
              'Next visit earns 10% off the bill'}
          </p>
        </section>
      ))}
      {row('Subtotal', r.amounts.subtotal)}
      {r.offer && row(r.offer, -r.amounts.discount)}
      {row('Service (' + r.servicePercent + '%)', r.amounts.service)}
      {row('Tax (' + r.taxPercent + '%)', r.amounts.tax)}
      <div className="border-t pt-2 text-base font-bold">{row('Total', r.amounts.total)}</div>
      {sale && (
        <>
          {row('Cash', sale.cash)}
          {row('Card', sale.card)}
        </>
      )}
      <button className={secondary + ' print:hidden'} onClick={() => window.print()}>
        {sale ? 'Print receipt' : 'Print bill'}
      </button>
    </article>
  );
}
function Checkout({ seat, shift, saved, currency, billCode }: { currency: string; seat: Seat; shift?: Shift; saved: (id: string) => void; billCode: string }) {
  const [ticket, choose] = useState('');
  const [code, enter] = useState('');
  const [quote, set] = useState<Quote>();
  const [cash, amount] = useState('');
  const [card, cardAmount] = useState('');
  const preview = useOperation<Quote>();
  const pay = useOperation<string>();
  const [phones, setPhones] = useState<Record<string, string>>({});
  const members = seat.tickets.filter((t) => t.linked || phones[t.id]?.trim());
  const selection = {
    billCode,
    ticket: ticket || null, code: code.trim(),
    phones: Object.fromEntries(members.filter((t) => !t.linked).map((t) => [t.id, phones[t.id].trim()])),
  };
  const ready = seat.tickets.every((t) => ['Served', 'Completed'].includes(t.status));
  const due = quote?.receipt.amounts.total ?? 0;
  const matches = Math.round((Number(cash) + Number(card)) * 100) === Math.round(due * 100);

  return (
    <section className={panel}>
      <div className="space-y-3 print:hidden">
        <h3 className="font-semibold">Table bill · {seat.tickets.length} {seat.tickets.length === 1 ? 'ticket' : 'tickets'}</h3>
        <p className="text-sm text-slate-600">One payment closes the whole table. Confirm each ticket with the guests.</p>
        {seat.tickets.map((t) => (
          <div key={t.id} className="text-sm">
            #{t.orderNumber} · {t.guest ?? (t.linked ? 'Member' : 'No points account')} · {t.status}
            <p className="text-slate-600">{t.items.map((item) => item.quantity + ' × ' + item.name).join(', ')}</p>
            {!t.linked && (
              <div className="mt-2 rounded-lg border border-slate-200 p-3">
                <label className="block font-medium">
                  Member phone for #{t.orderNumber}
                  <input
                    type="tel"
                    autoComplete="off"
                    className={field}
                    placeholder="Optional for guests"
                    maxLength={24}
                    value={phones[t.id] ?? ''}
                    disabled={preview.pending || pay.pending}
                    onChange={(e) => {
                      setPhones({ ...phones, [t.id]: e.target.value });
                      if (ticket === t.id) { choose(''); enter(''); }
                      set(undefined);
                      preview.reset();
                    }}
                  />
                </label>
                {!phones[t.id]?.trim() && <PairGuest ticket={t} currency={currency} />}
              </div>
            )}
          </div>
        ))}
        <form
          className="space-y-2"
          onSubmit={(e) => {
            e.preventDefault();
            set(undefined);
            preview.run(seat.id + '/quote', selection, (q) => {
              set(q);
              amount(String(q.receipt.amounts.total));
              cardAmount('0');
            });
          }}
        >
          <p className="text-sm text-slate-600">
            Enter the registered number on each matching ticket. Payment counts as one visit per member.
          </p>
          {members.length > 0 && (
            <>
              <label>
                Reward code instead of visit discount
                <select
                  className={field}
                  value={ticket}
                  onChange={(e) => {
                    choose(e.target.value);
                    enter('');
                    set(undefined);
                  }}
                >
                  <option value="">Automatic visit discount</option>
                  {members.map((t) => (
                      <option key={t.id} value={t.id}>
                        #{t.orderNumber} · {t.guest ?? 'Member'}
                      </option>
                    ))}
                </select>
              </label>
              {ticket && (
                <label>
                  Reward code
                  <input
                    className={field}
                    autoComplete="off"
                    required
                    value={code}
                    onChange={(e) => {
                      enter(e.target.value);
                      set(undefined);
                    }}
                  />
                </label>
              )}
            </>
          )}
          <button className={secondary} disabled={preview.pending || pay.pending}>
            Review bill
          </button>
          {preview.error && <p role="alert">{preview.error}</p>}
        </form>
        {!ready && <p>Mark all tickets served before settlement.</p>}
      </div>
      {quote && (
        <>
          {Object.keys(quote.guests ?? {}).length > 0 && (
            <div role="status" className="space-y-1 text-sm print:hidden">
              <strong>Confirm the member before taking payment</strong>
              {Object.entries(quote.guests).map(([number, name]) => <p key={number}>#{number} &middot; {name}</p>)}
            </div>
          )}
          <Slip receipt={quote.receipt} />
          {ready && shift && (
            <form
              className="space-y-3 print:hidden"
              onSubmit={(e) => {
                e.preventDefault();
                if (
                  window.confirm(
                    'Record payment received for ' +
                      quote.receipt.table +
                      ' · ' +
                      money(due, quote.receipt.currency) +
                      ' and close this visit?',
                  )
                )
                  pay.run(
                    seat.id + '/settle',
                    {
                      selection,
                      version: quote.version,
                      cash: Number(cash),
                      card: Number(card),
                      shiftId: shift.id,
                    },
                    saved,
                  );
              }}
            >
              <div className="grid grid-cols-2 gap-3">
                <label>
                  Cash
                  <input
                    type="number"
                    className={field}
                    min="0"
                    step="0.01"
                    required
                    value={cash}
                    onChange={(e) => {
                      amount(e.target.value);
                      cardAmount(Math.max(0, due - Number(e.target.value)).toFixed(2));
                    }}
                  />
                </label>
                <label>
                  Card
                  <input
                    type="number"
                    className={field}
                    min="0"
                    step="0.01"
                    required
                    value={card}
                    onChange={(e) => {
                      cardAmount(e.target.value);
                      amount(Math.max(0, due - Number(e.target.value)).toFixed(2));
                    }}
                  />
                </label>
              </div>
              <p className="text-sm">
                Confirm the cash received and any card payment on your terminal first. This records
                payment only.
              </p>
              <button className={action} disabled={!matches || pay.pending}>
                Record payment and close table
              </button>
              {pay.error && <p role="alert">{pay.error}</p>}
            </form>
          )}
        </>
      )}
    </section>
  );
}

function Policies({ board: b, register: r }: { board: Board; register: Register }) {
  const op = useOperation();
  const [message, notify] = useState('');
  return (
    <details className={panel + ' print:hidden'}>
      <summary className="cursor-pointer font-semibold">Manager · charges and rewards</summary>
      <form
        className="space-y-2"
        onSubmit={(e) => {
          e.preventDefault();
          const data = new FormData(e.currentTarget);
          notify('');
          op.run('rates', { service: Number(data.get('service')), tax: Number(data.get('tax')) }, () =>
            notify('Rates saved. Review open bills again.'),
          );
        }}
      >
        <p className="text-sm">
          Both percentages apply to the discounted subtotal. Points exclude charges.
        </p>
        <div className="grid grid-cols-2 gap-3">
          {[
            ['Service', 'service', b.servicePercent],
            ['Tax', 'tax', b.taxPercent],
          ].map(([label, name, value]) => (
            <label key={name}>
              {label} %
              <input
                name={String(name)}
                type="number"
                className={field}
                min="0"
                max="100"
                step="0.01"
                required
                defaultValue={value}
              />
            </label>
          ))}
        </div>
        <button className={secondary} disabled={op.pending}>
          Save rates
        </button>
      </form>
      <form
        className="space-y-2 border-t pt-3"
        onSubmit={(e) => {
          e.preventDefault();
          const data = new FormData(e.currentTarget);
          notify('');
          op.run(
            'benefits',
            {
              title: data.get('title'),
              percent: Number(data.get('percent')),
              freeItem: data.get('dish') || null,
            },
            () => notify('Reward rule saved.'),
          );
        }}
      >
        <h4 className="font-semibold">Reward discount</h4>
        <p className="text-sm">
          Use the exact offer title. Choose a percentage or one free dish on the linked ticket. Zero with
          no dish disables the rule.
        </p>
        <label>
          Offer title
          <input className={field} required name="title" maxLength={200} />
        </label>
        <label>
          Discount %
          <input
            type="number"
            name="percent"
            className={field}
            min="0"
            max="100"
            defaultValue="0"
            step="0.01"
          />
        </label>
        <label>
          Free dish
          <select name="dish" className={field}>
            <option value="">None</option>
            {r.dishes.map((d) => (
              <option key={d.id} value={d.id}>
                {d.name}
              </option>
            ))}
          </select>
        </label>
        <button className={secondary} disabled={op.pending}>
          Save reward rule
        </button>
        {r.rules.map((rule) => (
          <p key={rule.title}>
            {rule.title} · {r.dishes.find((d) => d.id === rule.freeItem)?.name ?? rule.percent + '%'}
          </p>
        ))}
      </form>
      {op.error ? <p role="alert">{op.error}</p> : <p role="status">{message}</p>}
    </details>
  );
}

export function Cashier({ board: b, seat, manager, billCode }: { board: Board; seat?: Seat; manager: boolean; billCode?: string }) {
  const q = useQuery({
    queryKey: ['register', b.actor],
    queryFn: async () => (await apiClient.get<Register>('/dining/register')).data,
    refetchInterval: 15000,
  });
  const [id, view] = useState('');
  const op = useOperation();
  const r = q.data;
  if (!r)
    return (
      <p role="status">{q.isError ? 'Could not load register. Retry shortly.' : 'Loading register…'}</p>
    );
  const shift = r.shifts.find((x) => !x.closedUtc);
  const sale = r.recent.find((x) => x.id === id);
  const amount = (n: number) => money(n, b.currency);
  return (
    <div className="space-y-4">
      <section className={panel + ' print:hidden'}>
        <h3 className="font-semibold">{shift ? 'Current shift' : 'Open a shift'}</h3>
        {shift && (
          <div className="grid gap-2 text-sm sm:grid-cols-3">
            <p>Cash · {amount(shift.cash)}</p>
            <p>Card · {amount(shift.card)}</p>
            <p>Expected drawer · {amount(shift.expected)}</p>
          </div>
        )}
        <details key={shift?.id ?? 'opening'} open={!shift}>
          <summary className={shift ? 'cursor-pointer' : 'hidden'}>
            Reconcile and close shift
          </summary>
          <form
            className="shift-form mt-3"
            onSubmit={(e) => {
              e.preventDefault();
              const n = Number(new FormData(e.currentTarget).get('amount'));
              if (!shift || confirm('Close shift with variance ' + amount(n - shift.expected) + '?'))
                op.run('drawer', { amount: n, shiftId: shift?.id });
            }}
          >
            <label>
              {shift ? 'Counted cash' : 'Opening cash (' + b.currency + ')'}
              <input type="number" name="amount" min="0" step="0.01" required className={field} />
            </label>
            <button className={action} disabled={op.pending}>
              {shift ? 'Close shift' : 'Open shift'}
            </button>
          </form>
        </details>
        {op.error && <p role="alert">{op.error}</p>}
      </section>
      {sale ? (
        <section className={panel}>
          <button className={secondary + ' print:hidden'} onClick={() => view('')}>
            Back to open bills
          </button>
          <Slip receipt={sale.receipt} sale={sale} />
          {sale.refundedUtc && <p className="print:hidden">Refund reason · {sale.refundReason}</p>}
          {manager && shift && !sale.refundedUtc && (
            <form
              className="space-y-2 print:hidden"
              onSubmit={(e) => {
                e.preventDefault();
                const reason = new FormData(e.currentTarget).get('reason');
                if (
                  confirm(
                    'Record a full refund against the original tenders and reverse available points? This does not send money.',
                  )
                )
                  op.run('refund/' + sale.id, { shiftId: shift.id, reason });
              }}
            >
              <label>
                Full refund reason
                <input className={field} name="reason" maxLength={300} required />
              </label>
              <button disabled={op.pending} className="font-semibold text-red-800">
                Record full refund
              </button>
            </form>
          )}
        </section>
      ) : (
        seat && billCode &&
        seat.tickets.length > 0 && <Checkout currency={b.currency} key={seat.id + billCode} seat={seat} billCode={billCode} shift={shift} saved={view} />
      )}
      {r.recent.length > 0 && <details className={panel + ' print:hidden'}>
        <summary className="cursor-pointer font-semibold">Recent receipts · {r.recent.length}</summary>
        {r.recent.map((x) => (
          <button
            key={x.id}
            className="block w-full border-t py-2 text-left text-sm"
            onClick={() => view(x.id)}
          >
            {x.receipt.table} · {new Date(x.createdAtUtc).toLocaleString()} · {amount(x.cash + x.card)} ·{' '}
            {x.refundedUtc ? 'Refunded' : 'View receipt'}
          </button>
        ))}
      </details>}
      {r.shifts.length > 0 && <details className={panel + ' print:hidden'}>
        <summary className="cursor-pointer font-semibold">Shift history</summary>
        {r.shifts.map((s) => (
          <article key={s.id} className="border-t pt-2 text-sm">
            <strong>
              {new Date(s.createdAtUtc).toLocaleString()} · {s.count} bills
            </strong>
            <p>
              Opening {amount(s.opening)} · Cash {amount(s.cash)} · Card {amount(s.card)} · Refunds{' '}
              {amount(s.refunds)}
            </p>
            <p>
              {s.closedUtc
                ? 'Counted ' + amount(s.counted) + ' · Variance ' + amount(s.variance)
                : 'Open'}
            </p>
          </article>
        ))}
      </details>}
      {manager && <Policies board={b} register={r} />}
    </div>
  );
}
