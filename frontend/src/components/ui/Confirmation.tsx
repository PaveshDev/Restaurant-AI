import { useEffect, useRef, useState } from 'react';
import './confirmation.css';

export type Options = {
  title: string;
  message: string;
  action: string;
  back?: string;
  details?: [string, string][];
  total?: [string, string];
  danger?: boolean;
  input?: 'reason' | 'adjustment';
};
export type Answer = { reason: string; points: number };

export function Confirmation({ options: o, finish }: { options: Options; finish: (answer?: Answer) => void }) {
  const ref = useRef<HTMLDialogElement>(null);
  const [reason, setReason] = useState('');
  const [points, setPoints] = useState('');
  const adjustment = o.input === 'adjustment';
  const invalid = (o.input && !reason.trim()) || (adjustment && !Number(points));
  function close(answer?: Answer) {
    ref.current?.close();
    finish(answer);
  }
  useEffect(() => {
    const element = ref.current!;
    element.showModal();
    return () => element.close();
  }, []);

  return (
    <dialog ref={ref} className="confirmation" data-danger={o.danger || undefined}
      aria-labelledby="confirm-title" aria-describedby="confirm-message"
      onCancel={(event) => { event.preventDefault(); close(); }}>
      <form onSubmit={(event) => {
        event.preventDefault();
        if (!invalid) close({ reason: reason.trim(), points: Number(points) });
      }}>
        <div className="confirmation-heading">
          <svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
            {o.danger ? <path d="M10.3 4a2 2 0 0 1 3.4 0L22 18a2 2 0 0 1-1.7 3H3.7A2 2 0 0 1 2 18Z M12 9v4m0 4h.01" />
              : <path d="M5 3h14v18l-3.5-2-3.5 2-3.5-2L5 21Z M8 7h8m-8 5 2.5 2.5L16 10" />}
          </svg>
          <h2 id="confirm-title">{o.title}</h2>
        </div>
        <p id="confirm-message">{o.message}</p>
        {(o.details || o.total) && (
          <dl>
            {o.details?.map(([label, value]) => (
              <div key={label}><dt>{label}</dt><dd>{value}</dd></div>
            ))}
            {o.total && <div className="confirmation-total"><dt>{o.total[0]}</dt><dd>{o.total[1]}</dd></div>}
          </dl>
        )}
        {adjustment && (
          <label>Points to add or subtract
            <input type="number" required step="1" placeholder="e.g. 50 or -50"
              value={points} onChange={(e) => setPoints(e.target.value)} />
          </label>
        )}
        {o.input && (
          <label>Reason
            <textarea required maxLength={300} rows={3} value={reason} onChange={(e) => setReason(e.target.value)} />
          </label>
        )}
        <div className="confirmation-actions">
          <button type="button" onClick={() => close()}>{o.back ?? 'Cancel'}</button>
          <button type="submit" disabled={!!invalid}>{o.action}</button>
        </div>
      </form>
    </dialog>
  );
}
