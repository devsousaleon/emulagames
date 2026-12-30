import type { ControllerPort, Controls, ControlsConsole } from '../domain/controls';
import type { ConsoleId, LibraryGame, PlatformId } from '../domain/games';
import type { BiosOption, SettingKey, Settings, StartMode } from '../domain/settings';
import type { DisplayMode, LaunchMode, Session, Viewport, WindowAction } from '../domain/session';
import type { UpdateStatus } from '../domain/update';

export interface Snapshot {
  settings: Settings;
  bios: BiosOption[];
  games: LibraryGame[];
  installed: Record<ConsoleId, boolean>;
  /** Version of each emulator that comes with EmulaGames. */
  bundled: Partial<Record<ConsoleId, string>>;
  ps3Firmware: boolean;
  session: Session | null;
  notice: string;
  version: string;
  update: UpdateStatus;
  updateTokenSaved: boolean;
}

export interface DesktopApi {
  snapshot(): Promise<Snapshot>;
  refresh(): Promise<void>;
  pickSetting(key: SettingKey): Promise<void>;
  useBundledPs2(): Promise<void>;
  openPcsx2SourcePage(): Promise<void>;
  controls(console: ControlsConsole): Promise<Controls>;
  saveControls(console: ControlsConsole, ports: ControllerPort[]): Promise<void>;
  setBios(file: string): Promise<void>;
  openPs3FirmwarePage(): Promise<void>;
  addDirectory(platform: PlatformId): Promise<void>;
  removeDirectory(platform: PlatformId, directory: string): Promise<void>;
  choosePcExecutable(gameId: string): Promise<void>;
  launchPcGame(gameId: string, tv?: boolean): Promise<void>;
  toggleFavorite(gameId: string): Promise<void>;
  showInFolder(gameId: string): Promise<void>;
  launch(consoleId: ConsoleId, mode: LaunchMode, gameId?: string, tv?: boolean): Promise<void>;
  chooseGame(consoleId: ConsoleId, directory: boolean): Promise<void>;
  stop(): Promise<void>;
  detach(): Promise<void>;
  attach(): Promise<void>;
  setDisplayMode(mode: DisplayMode): Promise<void>;
  windowAction(action: WindowAction): Promise<void>;
  checkForUpdate(): Promise<void>;
  installUpdate(): Promise<void>;
  setUpdateToken(token: string): Promise<void>;
  clearUpdateToken(): Promise<void>;
  openUpdateTokenPage(): Promise<void>;
  setTvFullscreen(active: boolean): Promise<void>;
  setStartMode(mode: StartMode): Promise<void>;
  quit(): Promise<void>;
  shutdownComputer(): Promise<void>;
  viewport(bounds: Viewport | null): void;
  onSnapshot(callback: (snapshot: Snapshot) => void): () => void;
  onStartup(callback: (progress: StartupProgress) => void): () => void;
  startup(): Promise<StartupProgress>;
}

export interface StartupProgress {
  percent: number;
  label: string;
}
