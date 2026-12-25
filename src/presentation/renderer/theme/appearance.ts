import { useEffect, useState } from 'react';

export const modes = ['light', 'dark'] as const;
export type Mode = typeof modes[number];

export const accents = ['blue', 'purple', 'green', 'red', 'orange'] as const;
export type Accent = typeof accents[number];

export interface Appearance {
  mode: Mode;
  accent: Accent;
  setMode: (mode: Mode) => void;
  setAccent: (accent: Accent) => void;
}

export function stored<T extends string>(key: string, options: readonly T[], fallback: T): T {
  const value = localStorage.getItem(key);
  return options.find(option => option === value) ?? fallback;
}

// Kept in localStorage so the loading screen already opens with the chosen colors.
export function useAppearance(): Appearance {
  const [mode, setMode] = useState(() => stored('appearance-mode', modes, 'dark'));
  const [accent, setAccent] = useState(() => stored('appearance-accent', accents, 'purple'));
  useEffect(() => localStorage.setItem('appearance-mode', mode), [mode]);
  useEffect(() => localStorage.setItem('appearance-accent', accent), [accent]);
  return { mode, accent, setMode, setAccent };
}
