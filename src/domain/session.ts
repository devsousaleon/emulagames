import type { PlatformId } from './games';

export type LaunchMode = 'menu' | 'bios' | 'game';
export const displayModes = ['native', 'fit', 'stretch'] as const;
export type DisplayMode = typeof displayModes[number];
export type WindowAction = 'minimize' | 'toggle-maximize' | 'toggle-fullscreen';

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
}

export function isMode(mode: unknown): mode is LaunchMode {
  return mode === 'menu' || mode === 'bios' || mode === 'game';
}

export function isDisplayMode(mode: unknown): mode is DisplayMode {
  return displayModes.some(item => item === mode);
}
