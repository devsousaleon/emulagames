import { useEffect, useRef } from 'react';
import { createGamepadReader, keyCommand } from './tvInput';
import type { TvCommand } from './tvInput';

export function useGamepad(active: boolean, onCommand: (command: TvCommand) => void) {
  const handler = useRef(onCommand);
  handler.current = onCommand;
  useEffect(() => {
    if (!active) return;
    const read = createGamepadReader();
    // Buttons already held belong to the screen that was open before.
    let ignored = true;
    let frame = 0;
    const poll = (now: number) => {
      const commands = read(navigator.getGamepads?.() ?? [], now);
      // Controllers are read even in the background, where they belong to a game or another program.
      if (!ignored && document.hasFocus()) for (const command of commands) handler.current(command);
      ignored = false;
      frame = requestAnimationFrame(poll);
    };
    frame = requestAnimationFrame(poll);
    return () => cancelAnimationFrame(frame);
  }, [active]);
}

// Only one screen may be active at a time, so a key never reaches the screen that it opens or closes.
export function useTvInput(active: boolean, onCommand: (command: TvCommand) => void, onType?: (key: string) => void) {
  const handler = useRef(onCommand);
  const typing = useRef(onType);
  handler.current = onCommand;
  typing.current = onType;
  useGamepad(active, onCommand);
  useEffect(() => {
    if (!active) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.ctrlKey || event.metaKey || event.altKey) return;
      if (typing.current && (event.key === 'Backspace' || /^[\p{L}\p{N} ]$/u.test(event.key))) {
        event.preventDefault();
        typing.current(event.key);
        return;
      }
      const button = (event.target as Element | null)?.closest?.<HTMLElement>('.tv-header button');
      const command = keyCommand(event.key, event.repeat, !!button);
      if (!command) return;
      event.preventDefault();
      // Moving through the games returns Enter to the selected game.
      if (command !== 'play' && command !== 'back') button?.blur();
      handler.current(command);
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [active]);
}
