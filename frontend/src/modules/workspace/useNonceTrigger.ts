import { useEffect, useRef } from 'react';

/**
 * Invokes `onTrigger` at most once for each positive increment of `nonce` while `ready` is true,
 * preventing stale modal openings or repeated downloads when secondary effect dependencies change.
 */
export function useNonceTrigger(
  nonce: number,
  ready: boolean,
  onTrigger: () => void,
): void {
  const handledNonceRef = useRef(0);
  const onTriggerRef = useRef(onTrigger);
  onTriggerRef.current = onTrigger;

  useEffect(() => {
    if (nonce === 0) {
      handledNonceRef.current = 0;
      return;
    }

    if (ready && nonce !== handledNonceRef.current) {
      handledNonceRef.current = nonce;
      onTriggerRef.current();
    }
  }, [nonce, ready]);
}
