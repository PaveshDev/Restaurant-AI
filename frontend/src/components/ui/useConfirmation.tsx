import { useEffect, useRef, useState } from 'react';
import { Confirmation, type Options, type Answer } from './Confirmation';

// Keep each request with the screen that opened it. Leaving that screen cancels the action.
export function useConfirmation() {
  const [request, setRequest] = useState<Options>();
  const pending = useRef<((answer?: Answer) => void) | null>(null);
  useEffect(() => () => {
    pending.current?.();
    pending.current = null;
  }, []);
  function ask(options: Options) {
    return new Promise<Answer | undefined>((resolve) => {
      if (pending.current) return resolve(undefined);
      pending.current = resolve;
      setRequest(options);
    });
  }
  function finish(answer?: Answer) {
    const resolve = pending.current;
    pending.current = null;
    setRequest(undefined);
    resolve?.(answer);
  }
  return { ask, dialog: request && <Confirmation options={request} finish={finish} /> };
}
