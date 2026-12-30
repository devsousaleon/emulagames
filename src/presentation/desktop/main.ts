import { app, BrowserWindow, dialog, Menu, net, safeStorage } from 'electron';
import { existsSync } from 'node:fs';
import { writeFile } from 'node:fs/promises';
import { isAbsolute, join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { createGameLibrary } from '../../application/library/game-library';
import { createGameSessions } from '../../application/sessions/game-sessions';
import { createAppUpdates } from '../../application/updates/app-updates';
import { scanGames } from '../../infrastructure/games/consoles/catalog';
import { detectInstallations } from '../../infrastructure/games/consoles/installations';
import { discoverBios } from '../../infrastructure/games/consoles/ps2/bios';
import { scanPcGames } from '../../infrastructure/games/pc/catalog';
import { createSettingsStore } from '../../infrastructure/settings/store';
import { createAccessToken } from '../../infrastructure/updates/access-token';
import { createPortableUpdates } from '../../infrastructure/updates/portable-updates';
import { resolveRedirect } from '../../infrastructure/updates/redirect';
import { createWindowsGameRuntime } from '../../infrastructure/windows/game-runtime';
import { shutdownComputer } from '../../infrastructure/windows/power';
import type { Snapshot, StartupProgress } from '../../shared/desktop-api';
import { registerDesktopHandlers } from './ipc';

async function startApp() {
  const userData = app.getPath('userData');
  const viewPath = join(__dirname, 'index.html');
  const controllerIcon = join(__dirname, 'controller.ico');
  const portableProgress = process.env.EMULAGAMES_STARTUP_PROGRESS;
  const updateRequest = process.env.EMULAGAMES_UPDATE_REQUEST;
  let progressWrites = Promise.resolve();
  let progress: StartupProgress = { percent: 45, label: 'Inicializando Chromium' };
  let allowClose = false;
  let closePrompt = false;

  function startupProgress(percent: number, label: string, window?: BrowserWindow) {
    progress = { percent, label };
    if (window && !window.isDestroyed()) window.webContents.send('arcade:startup', progress);
    if (portableProgress && isAbsolute(portableProgress)) {
      progressWrites = progressWrites.then(() => writeFile(portableProgress, percent + '\n' + label, 'utf8')).catch(() => {});
    }
  }

  startupProgress(53, 'Chromium iniciado');
  const store = createSettingsStore({
    settingsFile: join(userData, 'settings.json'),
    home: app.getPath('home'),
    documents: app.getPath('documents'),
  });
  const { settings, notice } = await store.load();
  const accessToken = await createAccessToken(join(userData, 'github-access.bin'), safeStorage);
  // Only the portable launcher can replace the executable, so other runs do not look for updates.
  const updateAdapters = updateRequest && isAbsolute(updateRequest)
    ? createPortableUpdates((url, init) => net.fetch(url, init), resolveRedirect, accessToken.get, userData, updateRequest) : null;
  const state: Snapshot = {
    settings, bios: [], games: [], installed: { ps2: false, ps3: false, snes: false },
    ps3Firmware: false, session: null, notice,
    version: app.getVersion(), update: { phase: updateAdapters ? 'idle' : 'unsupported' },
    updateTokenSaved: accessToken.get() !== null,
  };
  startupProgress(64, 'Configurações carregadas');

  Menu.setApplicationMenu(null);
  const window = new BrowserWindow({
    title: 'EmulaGames',
    icon: controllerIcon,
    width: 1350,
    height: 900,
    minWidth: 860,
    minHeight: 670,
    backgroundColor: '#11131c',
    show: false,
    webPreferences: {
      preload: join(__dirname, 'preload.cjs'),
      contextIsolation: true,
      sandbox: true,
      nodeIntegration: false,
      spellcheck: false,
    },
  });

  function reveal() {
    if (state.settings.startMode === 'tv') window.setFullScreen(true);
    window.show();
  }

  function publish() {
    if (!window.isDestroyed()) window.webContents.send('arcade:snapshot', state);
  }

  const library = createGameLibrary(state, store, { detectInstallations, discoverBios, scanConsoles: scanGames, scanPc: scanPcGames }, publish);
  const bridgeDirectory = app.isPackaged ? process.resourcesPath : __dirname;
  const runtime = createWindowsGameRuntime(join(bridgeDirectory, 'window-bridge.exe'), () => window.getNativeWindowHandle());
  const sessions = createGameSessions(state, window, runtime, library.saveSettings, publish);
  const updates = createAppUpdates(state, updateAdapters, sessions.active, () => app.quit(), publish);

  async function onClose() {
    if (closePrompt || !state.session) return;
    closePrompt = true;
    try {
      const answer = await dialog.showMessageBox(window, {
        type: 'question',
        message: 'Existe uma sessão em andamento.',
        detail: 'Você pode manter o EmulaGames aberto ou continuar na janela original.',
        buttons: ['Voltar', 'Continuar na janela original'],
        cancelId: 0,
        defaultId: 0,
      });
      if (answer.response !== 1 || window.isDestroyed()) return;
      await sessions.releaseForExit();
      allowClose = true;
      window.close();
    } finally {
      closePrompt = false;
    }
  }

  window.webContents.setWindowOpenHandler(() => ({ action: 'deny' }));
  window.webContents.on('will-navigate', event => event.preventDefault());
  window.webContents.on('did-finish-load', publish);
  window.webContents.on('before-input-event', (event, input) => {
    if (input.key !== 'F11' || input.type !== 'keyDown' || input.isAutoRepeat || !state.session?.fullscreen) return;
    event.preventDefault();
    sessions.leaveFullscreen();
  });
  const painted = new Promise<void>(resolvePainted => window.once('ready-to-show', resolvePainted));
  window.on('focus', sessions.onFocus);
  window.on('minimize', sessions.onMinimize);
  window.on('restore', sessions.onRestore);
  window.on('maximize', sessions.onWindowModeChanged);
  window.on('unmaximize', sessions.onWindowModeChanged);
  window.on('enter-full-screen', sessions.onWindowModeChanged);
  window.on('leave-full-screen', sessions.onWindowModeChanged);
  window.on('close', event => {
    if (!allowClose && state.session) {
      event.preventDefault();
      void onClose();
    }
  });
  app.on('second-instance', () => {
    if (window.isMinimized()) window.restore();
    window.focus();
  });
  app.on('will-quit', updates.stop);
  app.on('window-all-closed', () => app.quit());

  registerDesktopHandlers({
    window, viewUrl: pathToFileURL(viewPath).href, state, userData, library, sessions, updates, accessToken, shutdownComputer, getStartup: () => progress, publish,
  });
  const loaded = window.loadFile(viewPath).then(() => startupProgress(75, 'Interface carregada', window));
  await loaded;
  startupProgress(82, 'Localizando jogos e emuladores', window);
  if (!portableProgress) {
    await painted;
    reveal();
  }
  await library.refresh();
  await painted;
  startupProgress(100, 'EmulaGames pronto', window);
  if (portableProgress) reveal();
  updates.start();
}

app.setName('EmulaGames');
const customProfile = process.env.ARCADE_DATA_DIR;
const legacyProfile = join(app.getPath('appData'), 'Estação Play');
if (customProfile && isAbsolute(customProfile)) {
  app.setPath('userData', customProfile);
} else if (existsSync(legacyProfile)) {
  app.setPath('userData', legacyProfile);
}

if (!app.requestSingleInstanceLock()) app.quit();
else app.whenReady().then(startApp).catch(error => {
  dialog.showErrorBox('EmulaGames', error instanceof Error ? error.message : String(error));
  app.exit(1);
});
