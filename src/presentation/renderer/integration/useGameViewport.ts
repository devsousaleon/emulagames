import { useLayoutEffect, useRef } from 'react';
import type { DesktopApi } from '../../../shared/desktop-api';

export function useGameViewport(desktop: DesktopApi) {
  const viewport = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const container = viewport.current;
    if (!container) return;
    let frame = 0;
    function sendBounds() {
      cancelAnimationFrame(frame);
      frame = requestAnimationFrame(() => {
        const bounds = container!.getBoundingClientRect();
        desktop.viewport(bounds.width >= 1 && bounds.height >= 1
          ? { x: bounds.x, y: bounds.y, width: bounds.width, height: bounds.height } : null);
      });
    }
    const observer = new ResizeObserver(sendBounds);
    observer.observe(container);
    window.addEventListener('resize', sendBounds);
    sendBounds();
    return () => {
      observer.disconnect();
      window.removeEventListener('resize', sendBounds);
      cancelAnimationFrame(frame);
      desktop.viewport(null);
    };
  }, [desktop]);
  return viewport;
}
