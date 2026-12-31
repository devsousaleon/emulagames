import type { ControllerPort, Controls, ControlsConsole } from '../domain/controls';
import type { ConsoleId, LibraryGame, PlatformId } from '../domain/games';
import type { BiosOption, GeneralChoices, Hotkeys, ReplaceableConsole, SettingKey, Settings, StartMode } from '../domain/settings';
import type { DisplayMode, LaunchMode, PadAction, SavedState, Session, Viewport, WindowAction } from '../domain/session';
import type { UpdateStatus } from '../domain/update';

export interface Snapshot {
  settings: Settings;
  bios: BiosOption[];
  games: LibraryGame[];
  installed: Record<ConsoleId, boolean>;
  /** Version of each emulator that comes with EmulaGames. */
  bundled: Partial<Record<ConsoleId, string>>;
  ps3Firmware: boolean;
  /** Where RPCS3 keeps the firmware, the saves and the installed games. */
  ps3Folder: string;
  session: Session | null;
  notice: string;
  version: string;
  /** Runs from the portable executable, so it may still be installed. */
  portable: boolean;
  update: UpdateStatus;
  updateTokenSaved: boolean;
}

export interface SaveBackupResult {
  file: string;
  consoles: ConsoleId[];
}

export interface DesktopApi {
  snapshot(): Promise<Snapshot>;
  refresh(): Promise<void>;
  pickSetting(key: SettingKey): Promise<void>;
  useBundled(console: ReplaceableConsole): Promise<void>;
  openSourcePage(console: ReplaceableConsole): Promise<void>;
  /** Without a game, the controls are the general ones of the console. */
  controls(console: ControlsConsole, gameId?: string): Promise<Controls>;
  /** Without ports, the game returns to the general controls. */
  saveControls(console: ControlsConsole, ports: ControllerPort[] | null, gameId?: string): Promise<void>;
  /** Without a console, the choices are for all of them. With a game, they are only for it. */
  setGeneral(console: ConsoleId | null, choices: GeneralChoices, gameId?: string): Promise<void>;
  setHotkeys(hotkeys: Hotkeys): Promise<void>;
  setBios(file: string): Promise<void>;
  /** Asks for the file and only ends when the firmware is ready. */
  installPs3Firmware(): Promise<void>;
  openPs3FirmwarePage(): Promise<void>;
  /** Without a result, the user gave up the choice of the place. */
  backupSaves(): Promise<SaveBackupResult | null>;
  /** The result has the file with the saves that were replaced. */
  restoreSaves(): Promise<SaveBackupResult | null>;
  addDirectory(platform: PlatformId): Promise<void>;
  removeDirectory(platform: PlatformId, directory: string): Promise<void>;
  choosePcExecutable(gameId: string): Promise<void>;
  launchPcGame(gameId: string, tv?: boolean): Promise<void>;
  toggleFavorite(gameId: string): Promise<void>;
  showInFolder(gameId: string): Promise<void>;
  launch(consoleId: ConsoleId, mode: LaunchMode, gameId?: string, tv?: boolean, stateId?: string): Promise<void>;
  /** The most recent ones come first. */
  savedStates(gameId: string): Promise<SavedState[]>;
  deleteSavedState(gameId: string, stateId: string): Promise<void>;
  chooseGame(consoleId: ConsoleId, directory: boolean): Promise<void>;
  stop(): Promise<void>;
  detach(): Promise<void>;
  attach(): Promise<void>;
  /** Only has effect while the game is in front. */
  padAction(action: PadAction): Promise<void>;
  setDisplayMode(mode: DisplayMode): Promise<void>;
  windowAction(action: WindowAction): Promise<void>;
  checkForUpdate(): Promise<void>;
  installUpdate(): Promise<void>;
  /** Closes the application, and the installed version opens in its place. */
  installApp(): Promise<void>;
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
