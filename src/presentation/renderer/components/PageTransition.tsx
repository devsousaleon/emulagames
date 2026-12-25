import Box from '@mui/material/Box';
import { useLayoutEffect, useRef } from 'react';
import type { ReactNode } from 'react';
import type { NavTarget } from './Sidebar';

const order: NavTarget[] = ['home', 'library', 'favorites', 'settings', 'session'];

// Animates the container instead of remounting it, so the library keeps its search when switching to favorites.
export function PageTransition({ current, children }: { current: NavTarget; children: ReactNode }) {
  const container = useRef<HTMLDivElement>(null);
  const previous = useRef(current);
  const inSession = current === 'session';
  useLayoutEffect(() => {
    const changed = previous.current !== current;
    const offset = order.indexOf(current) >= order.indexOf(previous.current) ? 18 : -18;
    previous.current = current;
    if (changed) window.scrollTo(0, 0);
    if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    // The native game window follows the page coordinates, so the session only fades.
    const animation = container.current?.animate(inSession
      ? { opacity: [0, 1] }
      : { opacity: [0, 1], transform: ['translateY(' + offset + 'px)', 'none'] },
    { duration: 320, easing: 'cubic-bezier(.2, .8, .2, 1)' });
    return () => animation?.cancel();
  }, [current, inSession]);
  return <Box ref={container} sx={inSession ? { display: 'flex', flexDirection: 'column', flex: 1, minHeight: 0 } : undefined}>{children}</Box>;
}
