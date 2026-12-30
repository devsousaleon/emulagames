import { useEffect, useRef, useState } from 'react';
import { inputKind, isSupported, padInputs, playStationModel } from './controlInput';
import type { InputKind, keyInput } from './controlInput';

// Tells which inputs are pressed. While capturing, delivers the next one of the requested kind.
export function useInputs(capture: InputKind | null, readKey: typeof keyInput, onInput: (input: string | null) => void) {
  const [pressed, setPressed] = useState<readonly string[]>([]);
  const [unsupported, setUnsupported] = useState(false);
  const [playStation, setPlayStation] = useState<ReturnType<typeof playStationModel>>();
  const handler = useRef(onInput);
  handler.current = onInput;

  useEffect(() => {
    // Inputs already held do not count until they are released.
    let held: Set<string> | null = null;
    let shown: string | null = null;
    let frame = 0;
    const keys = new Set<string>();
    const poll = () => {
      const pads = document.hasFocus() ? navigator.getGamepads?.() ?? [] : [];
      const current = padInputs(pads);
      const next = held && current.find(input => !held!.has(input));
      held = new Set(current);
      const all = [...current, ...keys];
      if (all.join() !== shown) {
        shown = all.join();
        setPressed(all);
      }
      setPlayStation(pads.map(pad => pad ? playStationModel(pad.id) : undefined).find(Boolean));
      setUnsupported(pads.some(pad => pad && !isSupported(pad)));
      if (next && capture === 'pad') handler.current(next);
      frame = requestAnimationFrame(poll);
    };
    const onKey = (event: KeyboardEvent) => {
      const input = readKey(event);
      if (event.type === 'keyup') {
        if (input) keys.delete(input);
        return;
      }
      if (input) keys.add(input);
      if (!capture) return;
      // The key belongs to the capture, not to the dialog.
      event.preventDefault();
      event.stopPropagation();
      if (event.repeat) return;
      if (event.key === 'Escape') handler.current(null);
      else if (input && inputKind(input) === capture) handler.current(input);
    };
    const release = () => keys.clear();
    frame = requestAnimationFrame(poll);
    window.addEventListener('keydown', onKey, true);
    window.addEventListener('keyup', onKey, true);
    window.addEventListener('blur', release);
    return () => {
      cancelAnimationFrame(frame);
      window.removeEventListener('keydown', onKey, true);
      window.removeEventListener('keyup', onKey, true);
      window.removeEventListener('blur', release);
    };
  }, [capture, readKey]);
  return { pressed, unsupported, playStation };
}
