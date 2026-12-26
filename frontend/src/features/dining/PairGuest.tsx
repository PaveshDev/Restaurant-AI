import { useState } from 'react';
import { secondary, type Ticket, useOperation } from './dining';
import { field, money } from '../orders/orderClient';

type Preview = { name: string; confirmation: string; orderNumber: number; total: number };
export function PairGuest({ ticket, currency }: { ticket: Ticket; currency: string }) {
  const [code, setCode] = useState('');
  const [preview, show] = useState<Preview>();
  const op = useOperation<Preview>();
  return (
    <details className="pt-2">
      <summary className="cursor-pointer font-medium text-teal-800">Link a guest for points</summary>
      <form
        className="mt-2 space-y-2"
        onSubmit={(e) => {
          e.preventDefault();
          op.run('ticket/' + ticket.id + '/pair', { code, confirmation: preview?.confirmation }, show);
        }}
      >
        <label>
          Guest’s 8-character visit code
          <input
            className={field}
            autoComplete="off"
            required
            minLength={8}
            maxLength={8}
            value={code}
            onChange={(e) => {
              setCode(e.target.value.trim().toUpperCase());
              show(undefined);
              op.reset();
            }}
          />
        </label>
        {preview && (
          <p role="status">
            Confirm with {preview.name} that #{preview.orderNumber} · {money(preview.total, currency)} is
            their order. This links this ticket only.
          </p>
        )}
        <button className={secondary} disabled={op.pending}>
          {preview ? 'Confirm guest and ticket' : 'Check visit code'}
        </button>
        {op.error && <p role="alert">{op.error}</p>}
      </form>
    </details>
  );
}

