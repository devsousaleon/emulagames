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

/** An empty choice keeps the one made for all the consoles or, there, the value of the emulator. */
export interface GeneralChoices {
  volume: number | null;
  muted: boolean | null;
  stretch: boolean | null;
  vsync: boolean | null;
  pauseUnfocused: boolean | null;
  /** Only PS2 and PS3 have the next ones. The resolution is a percentage of the original one. */
  resolution: number | null;
  textureFilter: number | null;
  showFps: boolean | null;
  sharpen: boolean | null;
  /** Only the Super Nintendo has this one. */
  screenFilter: 'none' | 'curved' | 'flat' | 'smooth' | null;
}

export const noChoices: GeneralChoices = { volume: null, muted: null, stretch: null, vsync: null, pauseUnfocused: null, resolution: null, textureFilter: null, showFps: null, sharpen: null, screenFilter: null };

/** What a game uses when it has no choice of its own. */
export function consoleChoices(settings: Settings, console: ConsoleId): GeneralChoices {
  const own = settings.consoleGeneral[console] ?? noChoices;
  // Only an own choice changes the texture filter of the PS3.
  const general = console === 'ps3' ? { ...settings.general, textureFilter: null } : settings.general;
  return Object.fromEntries(Object.keys(noChoices).map(key => [key, own[key as keyof GeneralChoices] ?? general[key as keyof GeneralChoices]])) as unknown as GeneralChoices;
}

/** The smallest resolution that fills the height of the screen, among the ones that a common video card supports. PS2 games draw 448 lines, and PS3 ones, 720. */
export function recommendedQuality(console: 'ps2' | 'ps3', screenHeight: number): Partial<GeneralChoices> {
  const [lines, options] = console === 'ps2' ? [448, [200, 300, 400]] : [720, [100, 150, 200]];
  const resolution = options.find(value => lines * value / 100 >= screenHeight) ?? options.at(-1)!;
  // The texture filter causes defects in some PS3 games.
  return { resolution, sharpen: true, ...(console === 'ps2' && { textureFilter: 16 }) };
}

export const hotkeyActions = ['saveState', 'loadState', 'pause', 'restart', 'screenshot', 'mute', 'volumeDown', 'volumeUp'] as const;
export type HotkeyAction = typeof hotkeyActions[number];

/** EmulaGames uses F11 for the fullscreen. */
export const hotkeyKeys = ['F1', 'F2', 'F3', 'F4', 'F5', 'F6', 'F7', 'F8', 'F9', 'F10', 'F12'] as const;

/** While it is off, each emulator keeps its own shortcuts. */
export type Hotkeys = Record<HotkeyAction, string | null> & {
  enabled: boolean;
  /** Saves, loads and closes with buttons of the controller. */
  gamepad: boolean;
};

export const defaultHotkeys: Hotkeys = {
  enabled: false, gamepad: false, saveState: 'F2', loadState: 'F4', pause: 'F6', restart: null, screenshot: 'F12', mute: 'F8', volumeDown: 'F9', volumeUp: 'F10',
};

/** A key belongs to a single action, so the one that had it loses it. */
export function withHotkey(hotkeys: Hotkeys, action: HotkeyAction, key: string | null): Hotkeys {
  const changed = { ...hotkeys, [action]: key };
  for (const other of hotkeyActions) if (key && other !== action && changed[other] === key) changed[other] = null;
  return changed;
}

export interface Settings {
  startMode: StartMode;
  ps2Executable: string;
  ps2External: boolean;
  ps2BiosDirectory: string;
  ps2BiosFile: string;
  ps3Executable: string;
  ps3External: boolean;
  gameDirectories: Record<PlatformId, string[]>;
  pcExecutables: Record<string, string>;
  gameDisplayModes: Record<string, DisplayMode>;
  general: GeneralChoices;
  consoleGeneral: Partial<Record<ConsoleId, GeneralChoices>>;
  gameGeneral: Record<string, GeneralChoices>;
  hotkeys: Hotkeys;
  favorites: string[];
  playStats: Record<string, PlayRecord>;
}

export const executables = { ps2: 'ps2Executable', ps3: 'ps3Executable' } as const;
/** Consoles in which another installation may replace the emulator that comes with EmulaGames. */
export type ReplaceableConsole = keyof typeof executables;
export type SettingKey = typeof executables[ReplaceableConsole] | 'ps2BiosDirectory';
