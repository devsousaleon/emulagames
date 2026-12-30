import { useEffect, useRef } from 'react';
import type { PadAction } from '../../../domain/session';
import { createShortcutReader } from './padShortcuts';

export function usePadShortcuts(active: boolean, onAction: (action: PadAction) => void) {
  const handler = useRef(onAction);
  handler.current = onAction;
  useEffect(() => {
    if (!active) return;
    const read = createShortcutReader();
    const timer = setInterval(() => {
      for (const action of read(navigator.getGamepads?.() ?? [], performance.now())) handler.current(action);
    }, 50);
    return () => clearInterval(timer);
  }, [active]);
}
