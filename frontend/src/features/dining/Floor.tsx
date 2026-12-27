import { PairGuest } from './PairGuest';
import { DishPhoto } from '@/features/menu/DishPhoto';
import { useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/api/client';
import { useAuthStore } from '@/store/authStore';
import { StaffLayout } from '@/components/layout/StaffLayout';
import { action, field, money, panel, useOrderUpdates } from '../orders/orderClient';
import { problem } from '../loyalty/requests';
import {
  useBoard,
  tableStatus,
  useOperation,
  secondary,
  total,
  type Seat,
  type Ticket,
  type Dish,
  type Board,
} from './dining';
import { Cashier, type Quote } from './Cashier';

type BillMatch = Quote & Pick<Seat, 'id' | 'tableId' | 'requestedUtc'>;

function WaiterCode({ seat, label }: { seat: Seat; label: string }) {
  const [code, reveal] = useState('');
  const op = useOperation<{ code: string }>();
  return (
    <div className="mt-3 rounded-lg bg-emerald-50 p-4 text-emerald-950">
      <p className="mb-2 text-sm">Confirm the orders at {label}. Give this code only to the guest paying for the whole table.</p>
      {code && (
        <p role="status" className="mb-2 font-mono text-2xl font-bold tracking-widest">
          {code.slice(0, 4)} {code.slice(4)}
        </p>
      )}
      <button className={secondary} disabled={op.pending} onClick={() =>
        code ? reveal('') : op.run(seat.id + '/bill-code', {}, (result) => reveal(result.code))}>
        {code ? 'Hide bill code' : op.pending ? 'Checking bill…' : 'Show bill code'}
      </button>
      {op.error && <p role="alert">{op.error}</p>}
    </div>
  );
}

function FindBill({ onMatch }: { onMatch: (match: BillMatch, code: string) => void }) {
  const [code, enter] = useState('');
  const form = useRef<HTMLFormElement>(null);
  const submitted = useRef(false);
  const op = useOperation<BillMatch>();
  useEffect(() => {
    if (code.length !== 8 || submitted.current || op.pending || op.error) return;
    const timer = window.setTimeout(() => form.current?.requestSubmit(), 350);
    return () => window.clearTimeout(timer);
  }, [code, op.pending, op.error]);
  return (
    <form ref={form} className={panel + ' mb-4 print:hidden'} onSubmit={(event) => {
      event.preventDefault();
      if (op.pending || code.length !== 8) return;
      submitted.current = true;
      op.run('find-bill', { billCode: code }, (match) => onMatch(match, code));
    }}>
      <label htmlFor="bill-code" className="font-semibold">Find a bill</label>
      <p className="mb-3 text-sm text-slate-600" id="bill-help">Enter the waiter’s 8-character bill code. The bill opens automatically. Enter customer rewards after lookup.</p>
      <div className="flex flex-wrap items-center gap-2">
        <div className="min-w-0 flex-1 basis-44 sm:max-w-xs">
          <input className={field + ' font-mono tracking-widest'} id="bill-code" aria-describedby="bill-help"
            aria-label="Bill code" placeholder="8 characters" autoComplete="off" required disabled={op.pending}
            value={code} onChange={(e) => {
              submitted.current = false;
              enter(e.target.value.toUpperCase().replace(/\s/g, ''));
              op.reset();
            }} />
        </div>
        <button className={action} disabled={op.pending || code.length !== 8}>
          {op.pending ? 'Checking…' : 'Find bill'}
        </button>
      </div>
      {op.error && <p className="mt-2 text-sm text-red-800" role="alert">{op.error}</p>}
    </form>
  );
}

export function ServiceAlerts() {
  const { data: b } = useBoard();
  const manager = useAuthStore((s) => s.user?.role === 'RestaurantOwner' || s.user?.role === 'RestaurantManager');
  if (!b) return null;
  return (
    <div role="status" aria-live="polite" className="print:hidden">
      {b.seats.map((s) => {
        const ready = s.tickets.filter(
          (t) =>
            t.status === 'Ready' &&
            !t.acknowledgedUtc &&
            (s.waiterId === b.actor || (manager && (t.escalated || !s.waiterId))),
        );
        if (!ready.length) return null;
        return (
          <Link
            key={s.id}
            to={'/floor?table=' + s.tableId}
            className="block bg-amber-100 px-4 py-3 text-center font-semibold text-amber-950"
          >
            {s.waiterId !== b.actor ? 'Needs coverage' : 'Ready for pickup'} ·{' '}
            {b.tables.find((t) => t.id === s.tableId)?.label} ·{' '}
            {ready.map((t) => '#' + t.orderNumber).join(', ')} →
          </Link>
        );
      })}
    </div>
  );
}

function StaffTicket({
  ticket: t,
  board: b,
  canServe,
}: {
  ticket: Ticket;
  board: Board;
  canServe: boolean;
}) {
  const op = useOperation();
  const client = useQueryClient();
  const serve = useMutation({
    mutationFn: () => apiClient.patch('/orders/' + t.id + '/status', { status: 'Served' }),
    onSuccess: () => client.invalidateQueries({ queryKey: ['dining'] }),
  });
  return (
    <article className={panel + ' text-sm'}>
      <div className="flex flex-wrap justify-between gap-2 font-semibold">
        <h3>
          #{t.orderNumber} · {t.status}
        </h3>
        {money(t.total, b.currency)}
      </div>
      <p>
        {t.enteredBy
          ? 'Entered by ' + (b.team.find((u) => u.id === t.enteredBy)?.name ?? 'staff')
          : 'QR order'}{' '}
        · {t.linked ? 'Linked to ' + (t.guest ?? 'member') : 'Guest order'}
      </p>
      <ul>
        {t.items.map((x, i) => (
          <li key={i}>
            {x.quantity} × {x.name} {x.notes && <strong>· {x.notes}</strong>}
          </li>
        ))}
      </ul>
      {t.instructions && <p className="bg-amber-50 p-2">{t.instructions}</p>}
      {(canServe || b.canCash) && !t.linked && <PairGuest ticket={t} currency={b.currency} />}
      {canServe && t.status === 'Ready' && (
        <button
          className={action}
          disabled={op.pending || serve.isPending}
          onClick={() => {
            if (t.collectedBy) serve.mutate();
            else op.run('ticket/' + t.id + (t.acknowledgedUtc ? '/collect' : '/acknowledge'));
          }}
        >
          {t.collectedBy
            ? 'Mark served'
            : t.acknowledgedUtc
              ? 'Confirm collection'
              : 'Acknowledge ready order'}
        </button>
      )}
      {(op.error || serve.isError) && <p role="alert">{op.error || problem(serve.error)}</p>}
    </article>
  );
}

type Line = { dish: Dish; quantity: number; notes: string };
function NewTicket({ seat }: { seat: Seat }) {
  const [search, setSearch] = useState('');
  const [lines, setLines] = useState<Line[]>([]);
  const [instructions, note] = useState('');
  const [requestId, key] = useState(() => crypto.randomUUID());
  const [sent, setSent] = useState<number>();
  const op = useOperation<{ orderNumber: number }>();
  const menu = useQuery({
    queryKey: ['staff-menu', seat.tableId],
    queryFn: async () => (await apiClient.get<Dish[]>('/dining/menu/' + seat.tableId)).data,
  });
  const matches =
    menu.data?.filter(
      (d) =>
        d.name.toLowerCase().includes(search.trim().toLowerCase()) ||
        d.code.startsWith(search.trim().toUpperCase()),
    ) ?? [];
  const count = lines.reduce((s, x) => s + x.quantity, 0);
  function add(dish: Dish) {
    const found = lines.find((x) => x.dish.id === dish.id);
    if (count >= 30 || found?.quantity === 10) return;
    setLines(
      found
        ? lines.map((x) => (x === found ? { ...x, quantity: x.quantity + 1 } : x))
        : [...lines, { dish, quantity: 1, notes: '' }],
    );
    setSearch('');
    setSent(undefined);
  }
  return (
    <section className={panel}>
      <h3 className="font-semibold">Take an order</h3>
      <fieldset disabled={op.pending} className="space-y-3">
        <label>
          Find a dish or enter its code
          <input
            className={field}
            type="search"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && matches.length === 1) add(matches[0]);
            }}
          />
        </label>
        {menu.isLoading ? (
          'Loading dishes…'
        ) : menu.isError ? (
          <button onClick={() => menu.refetch()}>Retry loading menu</button>
        ) : !matches.length ? (
          'No available dishes match.'
        ) : null}
        <div className="max-h-64 overflow-y-auto divide-y divide-slate-100">
          {matches.map((d) => (
            <button
              key={d.id}
              className="flex w-full flex-wrap items-center gap-2 py-3 text-left text-sm hover:bg-slate-50 disabled:opacity-50"
              disabled={count >= 30 || lines.some((x) => x.dish.id === d.id && x.quantity >= 10)}
              onClick={() => add(d)}
            >
              <DishPhoto src={d.imageUrl} size={128} className="size-10 rounded-md" />
              <span className="grid">
                <strong>{d.name}</strong>
                <small className="font-mono text-slate-500">{d.code}</small>
              </span>
              <span className="ml-auto">+ {money(d.price, d.currency)}</span>
            </button>
          ))}
        </div>
        {lines.map((x) => (
          <div key={x.dish.id} className="border-t pt-3">
            <div className="flex items-center gap-2">
              <strong className="mr-auto">{x.dish.name}</strong>
              <button
                className={secondary}
                aria-label={'Remove one ' + x.dish.name}
                onClick={() =>
                  setLines(
                    lines
                      .map((y) => (x === y ? { ...x, quantity: x.quantity - 1 } : y))
                      .filter((y) => y.quantity),
                  )
                }
              >
                −
              </button>
              {x.quantity}
              <button
                className={secondary}
                aria-label={'Add one ' + x.dish.name}
                onClick={() => add(x.dish)}
              >
                +
              </button>
            </div>
            <input
              className={field}
              aria-label={x.dish.name + ' notes'}
              placeholder="Dish notes"
              maxLength={500}
              value={x.notes}
              onChange={(e) =>
                setLines(lines.map((y) => (x === y ? { ...x, notes: e.target.value } : y)))
              }
            />
          </div>
        ))}
        {!!lines.length && (
          <>
            <label>
              Instructions or allergies
              <input
                className={field}
                maxLength={500}
                value={instructions}
                onChange={(e) => note(e.target.value)}
              />
            </label>
            <button
              className={action + ' w-full'}
              onClick={() =>
                op.run(
                  seat.id + '/tickets',
                  {
                    requestId,
                    instructions,
                    items: lines.map((x) => ({
                      menuItemId: x.dish.id,
                      quantity: x.quantity,
                      notes: x.notes,
                    })),
                  },
                  (result) => {
                    setSent(result.orderNumber);
                    setLines([]);
                    note('');
                    key(crypto.randomUUID());
                  },
                )
              }
            >
              Send to kitchen ·{' '}
              {money(
                lines.reduce((s, x) => s + x.dish.price * x.quantity, 0),
                lines[0].dish.currency,
              )}
            </button>
          </>
        )}
      </fieldset>
      {sent && <p role="status">Ticket #{sent} sent to the kitchen.</p>}
      {op.error && <p role="alert">{op.error}</p>}
    </section>
  );
}

export function Floor({ cashier = false }: { cashier?: boolean }) {
  const [params, setParams] = useSearchParams();
  const [match, setMatch] = useState<(BillMatch & { code: string })>();
  const query = useBoard();
  const manager = useAuthStore((s) => s.user?.role === 'RestaurantOwner' || s.user?.role === 'RestaurantManager');
  const op = useOperation();
  useOrderUpdates();
  const b = query.data;
  if (!b)
    return (
      <StaffLayout>
        <p role="status">{query.isError ? problem(query.error) : 'Loading tables…'}</p>
      </StaffLayout>
    );
  if (cashier && !b.canCash)
    return (
      <StaffLayout>
        <p>Cashier access is required. Ask the owner to assign you the Cashier role under Staff.</p>
      </StaffLayout>
    );
  const tables = b.tables.filter((t) => !cashier || b.seats.some((s) => s.tableId === t.id));
  const multipleBranches = new Set(tables.map((t) => t.branch)).size > 1;
  const table =
    tables.find((t) => t.id === params.get('table')) ??
    (cashier
      ? tables.find((t) => b.seats.some((s) => s.tableId === t.id && s.requestedUtc))
      : undefined) ??
    tables[0];
  const seat = b.seats.find((s) => s.tableId === table?.id);
  const waiter = b.team.find((u) => u.id === seat?.waiterId);
  function selectTable(id: string) {
    setMatch(undefined);
    setParams({ table: id });
    op.reset();
  }
  const canServe = manager || seat?.waiterId === b.actor;
  const verified = match && seat?.id === match.id && seat.requestedUtc && seat.requestedUtc === match.requestedUtc
    ? match.code : undefined;
  return (
    <StaffLayout>
      <header className="service-title mb-6 print:hidden">
        <h1>{cashier ? 'Cashier' : b.area ? b.area + ' service' : 'Table service'}</h1>
        <span className="text-sm text-slate-600">
          {b.seats.length} occupied · {b.seats.filter((s) => s.requestedUtc).length} bills requested
        </span>
      </header>
      {b.area && !cashier && (
        <section aria-label="My section" className="mb-5 flex flex-wrap items-center gap-x-6 gap-y-2 rounded-lg bg-emerald-50 px-4 py-3 text-sm text-emerald-950">
          <strong>{b.team.find(u => u.id === b.actor)?.name ?? b.area}</strong>
          <span>{tables.length - b.seats.length} available</span>
          <span>{b.seats.filter(s => s.waiterId === b.actor).length} assigned to me</span>
          <span>{b.seats.flatMap(s => s.tickets).filter(t => t.status === 'Ready').length} ready to serve</span>
        </section>
      )}
      {query.isError && <p role="alert">Connection interrupted. Refresh before continuing.</p>}
      {cashier && tables.length > 0 && (verified ? (
        <div className="mb-4 flex flex-wrap items-center justify-between gap-2 rounded-lg bg-emerald-50 p-4 text-emerald-950 print:hidden">
          <strong role="status">Bill matched · {table.label}</strong>
          <button className={secondary} onClick={() => setMatch(undefined)}>Find another bill</button>
        </div>
      ) : (
        <FindBill onMatch={(found, code) => {
          selectTable(found.tableId);
          setMatch({ ...found, code });
        }} />
      ))}
      <div className={seat && !verified ? 'service-with-seat' : 'space-y-5'}>
        {!verified && tables.length > 0 && (
          <nav aria-label="Dining tables" className="staff-tables print:hidden">
            <select className={field} aria-label="Switch table" value={table.id}
              onChange={(event) => selectTable(event.target.value)}>
              {tables.map((t) => (
                <option key={t.id} value={t.id}>
                  {multipleBranches ? t.branch + ' / ' : ''}{t.label} - {tableStatus(b.seats.find((x) => x.tableId === t.id))}
                </option>
              ))}
            </select>
            {tables.map((t) => {
              const s = b.seats.find((x) => x.tableId === t.id);
              return (
                <button
                  key={t.id}
                  aria-pressed={table.id === t.id}
                  type="button"
                  onClick={() => selectTable(t.id)}
                >
                  <strong className="block">{t.label}</strong>
                  {multipleBranches && <small>{t.branch}</small>}
                  <span className="table-state" data-state={tableStatus(s)}>{tableStatus(s)}</span>
                  {s && s.tickets.length > 0 && <span>{money(total(s), b.currency)}</span>}
                </button>
              );
            })}
          </nav>
        )}
        <div className="min-w-0 space-y-5">
          {!table && (
            <section className="staff-blank print:hidden">
              <h2>{cashier ? 'No open bills' : 'No active tables'}</h2>
              {cashier ? 'Occupied tables will appear here for checkout.' :
                manager ? <Link className="underline" to="/tables">Add a dining table</Link> : 'Ask a manager to set up a table.'}
            </section>
          )}
          {!verified && table && (
            <section className={panel + ' print:hidden'} key={'assignment-' + (seat?.id ?? table.id)}>
              <div className="service-title">
                <h2 className="text-lg font-semibold">{table.label}</h2>
                <span>{waiter ? 'Waiter: ' + waiter.name : table.branch}</span>
              </div>
              <div className="flex flex-wrap items-center gap-2">
                {!cashier && (!seat?.waiterId || manager) && (
                  <form
                    className="flex max-w-full flex-wrap items-center gap-3"
                    onSubmit={(e) => {
                      e.preventDefault();
                      op.run('assign', {
                        tableId: table.id,
                        seatId: seat?.id,
                        waiterId: new FormData(e.currentTarget).get('waiter') ?? b.actor,
                      });
                    }}
                  >
                    {manager && (
                      <select
                        aria-label="Assigned waiter"
                        name="waiter"
                        className={secondary}
                        defaultValue={seat?.waiterId ?? b.actor}
                      >
                        {b.team.filter(u => !u.serviceArea || u.serviceArea === table.serviceArea).map((u) => (
                          <option key={u.id} value={u.id}>
                            {u.name}
                          </option>
                        ))}
                      </select>
                    )}
                    <button className={action} disabled={op.pending}>
                      {seat?.waiterId ? 'Assign waiter' : seat ? 'Take table' : 'Seat guests'}
                    </button>
                  </form>
                )}
                {!cashier && seat && canServe && (
                  <button
                    className={secondary}
                    disabled={op.pending}
                    onClick={() =>
                      op.run(
                        seat.id +
                          (!seat.tickets.length
                            ? '/release'
                            : seat.requestedUtc
                              ? '/reopen'
                              : '/request'),
                      )
                    }
                  >
                    {!seat.tickets.length
                      ? 'Release table'
                      : seat.requestedUtc
                        ? 'Reopen ordering'
                        : 'Request bill'}
                  </button>
                )}
                {seat && b.canCash && (!cashier || manager) && (
                  <Link
                    className="text-sm underline"
                    to={(cashier ? '/floor' : '/cashier') + '?table=' + table.id}
                  >
                    {cashier ? 'View table' : 'Go to cashier'}
                  </Link>
                )}
              </div>
              {!cashier && canServe && seat?.requestedUtc && (
                <WaiterCode key={seat.id + seat.requestedUtc} seat={seat} label={table.label} />
              )}
              {op.error && <p role="alert">{op.error}</p>}
            </section>
          )}
          {cashier ? (
            <Cashier key={params.get('table') ?? 'default'} board={b} seat={seat} manager={manager} billCode={verified} initial={verified ? match : undefined} />
          ) : (
            seat && (
              <div key={'tickets-' + seat.id} className={seat.waiterId && canServe && !seat.requestedUtc && seat.tickets.length
                ? 'grid items-start gap-5 min-[1380px]:grid-cols-2' : 'space-y-5'}>
                {seat.waiterId && canServe && !seat.requestedUtc && <NewTicket seat={seat} />}
                <div className="space-y-3">
                  {seat.tickets.map((t) => (
                    <StaffTicket key={t.id} ticket={t} board={b} canServe={canServe} />
                  ))}
                </div>
              </div>
            )
          )}
        </div>
      </div>
    </StaffLayout>
  );
}
