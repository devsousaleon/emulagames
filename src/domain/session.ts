import type { PlatformId } from './games';

export type LaunchMode = 'menu' | 'bios' | 'game';
export type DisplayMode = 'native' | 'fit' | 'stretch';
export type WindowAction = 'minimize' | 'toggle-maximize' | 'toggle-fullscreen';

export type PadAction = 'save' | 'load' | 'quit';

/** The identifier is the moment in which it was saved, in milliseconds. */
export interface SavedState {
  id: string;
  image: string | null;
}

export interface Viewport {
  x: number;
  y: number;
  width: number;
  height: number;
}

export interface Session {
  console: PlatformId;
  label: string;
  phase: 'starting' | 'embedded' | 'waiting' | 'external' | 'closing';
  displayMode: DisplayMode;
  directWindow?: boolean;
  windowSize?: { width: number; height: number };
  maximized: boolean;
  fullscreen: boolean;
  // Started from TV mode: the app stays fullscreen from the launch until the game ends.
  tv?: boolean;
  detail?: string;
  /** Something to know while the game opens. */
  notice?: string;
}
