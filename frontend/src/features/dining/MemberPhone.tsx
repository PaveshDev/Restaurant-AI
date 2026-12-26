import { useEffect, useState } from 'react';
import { apiClient } from '@/api/client';
import { problem } from '../loyalty/requests';
import { field } from '../orders/orderClient';
import type { Ticket } from './dining';

type Match = { name: string; phone: string };
type Result = { matches: Match[]; complete: boolean };

export function MemberPhone({ seatId, billCode, ticket, value, disabled, onChange, onComplete }: {
  seatId: string;
  billCode: string;
  ticket: Ticket;
  value: string;
  disabled: boolean;
  onChange: (phone: string) => void;
  onComplete: (id: string, phone: string) => void;
}) {
  const [open, show] = useState(false);
  const [index, highlight] = useState(-1);
  const [items, setItems] = useState<Match[]>([]);
  const [hint, setHint] = useState('');
  const [selected, select] = useState('');
  const listId = 'members-' + ticket.id;
  const prefix = value.trim();
  const expanded = open && items.length > 0;

  useEffect(() => {
    if (!prefix || selected === prefix) return;
    let active = true;
    const timer = window.setTimeout(async () => {
      try {
        const { data } = await apiClient.post<Result>('/dining/' + seatId + '/member-search', { billCode, prefix });
        if (!active) return;
        if (data.complete) {
          onComplete(ticket.id, prefix);
          setHint('');
          setItems([]);
        } else {
          setItems(data.matches);
          setHint(data.matches.length ? '' : 'No matches yet. Enter the full phone number or clear for a guest.');
        }
      } catch (error) {
        if (active) setHint(problem(error));
      }
    }, 170);
    return () => { active = false; window.clearTimeout(timer); };
  }, [seatId, billCode, prefix, selected, ticket.id, onComplete]);

  function pick(member: Match) {
    select(member.phone);
    show(false);
    setItems([]);
    setHint('');
    onChange(member.phone);
    onComplete(ticket.id, member.phone);
  }

  return (
    <div>
      <label className="block font-medium" htmlFor={listId + '-input'}>Member phone for #{ticket.orderNumber}</label>
      <input id={listId + '-input'} type="tel" role="combobox" aria-autocomplete="list"
        aria-expanded={expanded} aria-controls={expanded ? listId : undefined}
        aria-activedescendant={expanded && index >= 0 ? listId + '-' + index : undefined}
        autoComplete="off" className={field} placeholder="Start typing a phone number" maxLength={24}
        value={value} disabled={disabled} onFocus={() => show(true)} onBlur={() => show(false)}
        onChange={(e) => {
          const next = e.target.value;
          if (next.trim() !== prefix) {
            select('');
            highlight(-1);
            setItems([]);
            setHint(next.trim() ? 'Searching members…' : '');
            show(true);
          }
          onChange(next);
        }}
        onKeyDown={(e) => {
          if (e.key === 'Escape') { show(false); highlight(-1); return; }
          if (!items.length) return;
          if (e.key === 'Enter' && expanded && index >= 0) {
            e.preventDefault();
            pick(items[index]);
          }
          if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
            e.preventDefault();
            show(true);
            const next = e.key === 'ArrowDown' ? (index + 1) % items.length : (index <= 0 ? items.length : index) - 1;
            highlight(next);
            document.getElementById(listId + '-' + next)?.scrollIntoView({ block: 'nearest' });
          }
        }} />
      <div role="status" className="text-xs text-slate-600">
        {expanded ? <span className="sr-only">{items.length} suggestions. Use arrow keys to select.</span> : hint}
      </div>
      {expanded && (
        <ul id={listId} role="listbox" aria-label="Registered customers"
          className="mt-1 max-h-60 divide-y divide-slate-100 overflow-y-auto rounded-lg border border-slate-200">
          {items.map((item, i) => (
            <li key={item.phone} id={listId + '-' + i} role="option" aria-selected={index === i}
              className={'flex min-h-11 cursor-pointer flex-wrap items-center justify-between gap-x-3 px-3 py-2 hover:bg-emerald-50 ' +
                (index === i ? 'bg-emerald-100 text-emerald-950' : '')}
              onMouseDown={(event) => event.preventDefault()} onClick={() => pick(item)}>
              <span className="break-words font-medium">{item.name}</span>
              <span className="tabular-nums text-slate-700">{item.phone}</span>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
