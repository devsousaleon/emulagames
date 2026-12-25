import type { ConsoleId, LibraryGame, PlatformId } from '../domain/games';
import type { BiosOption, SettingKey, Settings } from '../domain/settings';
import type { DisplayMode, LaunchMode, Session, Viewport, WindowAction } from '../domain/session';

export interface Snapshot {
  settings: Settings;
  bios: BiosOption[];
  games: LibraryGame[];
  installed: Record<ConsoleId, boolean>;
  ps3Firmware: boolean;
  session: Session | null;
  notice: string;
}

export interface DesktopApi {
  snapshot(): Promise<Snapshot>;
  refresh(): Promise<void>;
  pickSetting(key: SettingKey): Promise<void>;
  setBios(file: string): Promise<void>;
  openPs3FirmwarePage(): Promise<void>;
  addDirectory(platform: PlatformId): Promise<void>;
  removeDirectory(platform: PlatformId, directory: string): Promise<void>;
  choosePcExecutable(gameId: string): Promise<void>;
  launchPcGame(gameId: string): Promise<void>;
  toggleFavorite(gameId: string): Promise<void>;
  showInFolder(gameId: string): Promise<void>;
  launch(consoleId: ConsoleId, mode: LaunchMode, gameId?: string): Promise<void>;
  chooseGame(consoleId: ConsoleId, directory: boolean): Promise<void>;
  stop(): Promise<void>;
  detach(): Promise<void>;
  attach(): Promise<void>;
  setDisplayMode(mode: DisplayMode): Promise<void>;
  windowAction(action: WindowAction): Promise<void>;
  setTvFullscreen(active: boolean): Promise<void>;
  viewport(bounds: Viewport | null): void;
  onSnapshot(callback: (snapshot: Snapshot) => void): () => void;
  onStartup(callback: (progress: StartupProgress) => void): () => void;
  startup(): Promise<StartupProgress>;
}

export interface StartupProgress {
  percent: number;
  label: string;
}
