import type { ConsoleId, PlatformId } from './games';
import type { DisplayMode } from './session';

export interface BiosOption {
  file: string;
  label: string;
}

export interface PlayRecord {
  lastPlayed: number;
  seconds: number;
}

export const startModes = ['desktop', 'tv', 'auto'] as const;
export type StartMode = typeof startModes[number];

export interface Settings {
  startMode: StartMode;
  ps2Executable: string;
  ps2BiosDirectory: string;
  ps2BiosFile: string;
  ps3Executable: string;
  snesExecutable: string;
  gameDirectories: Record<PlatformId, string[]>;
  pcExecutables: Record<string, string>;
  gameDisplayModes: Record<string, DisplayMode>;
  favorites: string[];
  playStats: Record<string, PlayRecord>;
}

export const executables = { ps2: 'ps2Executable', ps3: 'ps3Executable', snes: 'snesExecutable' } as const;
export type SettingKey = typeof executables[ConsoleId] | 'ps2BiosDirectory';

export function isStartMode(mode: unknown): mode is StartMode {
  return startModes.some(item => item === mode);
}

export const settingKeys: SettingKey[] = [...Object.values(executables), 'ps2BiosDirectory'];
