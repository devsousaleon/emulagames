export const consoleIds = ['ps2', 'ps3', 'snes'] as const;
export type ConsoleId = typeof consoleIds[number];
export const platformIds = [...consoleIds, 'pc'] as const;
export type PlatformId = typeof platformIds[number];

export const systems = {
  ps2: { name: 'PlayStation 2', abbreviation: 'PS2', emulator: 'PCSX2' },
  ps3: { name: 'PlayStation 3', abbreviation: 'PS3', emulator: 'RPCS3' },
  snes: { name: 'Super Nintendo', abbreviation: 'SNES', emulator: 'ZSNES' },
  pc: { name: 'Jogos de PC', abbreviation: 'PC' },
} as const;

export interface Game {
  id: string;
  console: ConsoleId;
  name: string;
  format: string;
  path: string;
  nativeEntry?: { serial: string; path: string };
}

export interface PcGame {
  id: string;
  console: 'pc';
  name: string;
  path: string;
  executable: string | null;
}

export type LibraryGame = Game | PcGame;

export function isConsole(id: unknown): id is ConsoleId {
  return consoleIds.some(item => item === id);
}

export function isPlatform(id: unknown): id is PlatformId {
  return platformIds.some(item => item === id);
}
