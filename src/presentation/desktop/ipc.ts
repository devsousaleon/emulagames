import { dialog, ipcMain, shell } from 'electron';
import type { BrowserWindow, IpcMainInvokeEvent } from 'electron';
import { basename, extname, resolve } from 'node:path';
import type { createGameLibrary } from '../../application/library/game-library';
import type { createGameSessions } from '../../application/sessions/game-sessions';
import type { createAppUpdates } from '../../application/updates/app-updates';
import { isConsole, isPlatform } from '../../domain/games';
import type { PcGame } from '../../domain/games';
import { isStartMode, settingKeys } from '../../domain/settings';
import type { SettingKey } from '../../domain/settings';
import { isDisplayMode, isMode } from '../../domain/session';
import type { Viewport } from '../../domain/session';
import { extensions } from '../../infrastructure/games/consoles/catalog';
import { planConsoleLaunch } from '../../infrastructure/games/consoles/launch';
import { findPs3Boot } from '../../infrastructure/games/consoles/ps3/metadata';
import { isPcExecutable } from '../../infrastructure/games/pc/catalog';
import { planPcLaunch } from '../../infrastructure/games/pc/launch';
import type { createAccessToken } from '../../infrastructure/updates/access-token';
import type { Snapshot, StartupProgress } from '../../shared/desktop-api';

const snesRomSuggestion = 'C:\\Games\\Super Nintendo\\Roms';
const pcGameSuggestion = 'C:\\Games';
const ps3FirmwarePage = 'https://www.playstation.com/pt-br/support/hardware/ps3/system-software/';
const updateTokenPage = 'https://github.com/settings/personal-access-tokens/new';

export function registerDesktopHandlers({
  window, viewUrl, state, userData, library, sessions, updates, accessToken, shutdownComputer, getStartup, publish,
}: {
  window: BrowserWindow;
  viewUrl: string;
  state: Snapshot;
  userData: string;
  library: ReturnType<typeof createGameLibrary>;
  sessions: ReturnType<typeof createGameSessions>;
  updates: ReturnType<typeof createAppUpdates>;
  accessToken: Awaited<ReturnType<typeof createAccessToken>>;
  shutdownComputer: () => Promise<void>;
  getStartup: () => StartupProgress;
  publish: () => void;
}) {
  const { refresh, saveSettings } = library;

  function senderAllowed(event: IpcMainInvokeEvent) {
    return !window.isDestroyed() && event.sender === window.webContents && event.senderFrame?.url === viewUrl;
  }

  function register(channel: string, callback: (...args: unknown[]) => unknown) {
    ipcMain.handle('arcade:' + channel, async (event, ...args: unknown[]) => {
      if (!senderAllowed(event)) throw new Error('Origem da solicitação inválida.');
      return callback(...args);
    });
  }

  function getPcGame(id: unknown) {
    const game = state.games.find((item): item is PcGame => item.console === 'pc' && item.id === id);
    if (!game) throw new Error('O jogo de PC não consta na biblioteca atual.');
    return game;
  }

  register('get', () => state);
  register('get-startup', getStartup);
  register('refresh', refresh);
  register('pick-setting', async key => {
    if (typeof key !== 'string' || !settingKeys.some(item => item === key)) throw new Error('Configuração inválida.');
    const field = key as SettingKey;
    const folder = field === 'ps2BiosDirectory';
    const result = await dialog.showOpenDialog(window, {
      defaultPath: state.settings[field],
      title: folder ? 'Selecionar pasta da BIOS do PS2' : 'Selecionar executável do emulador',
      properties: folder ? ['openDirectory'] : ['openFile'],
      filters: folder ? undefined : [{ name: 'Executável Windows', extensions: ['exe'] }],
    });
    if (result.canceled) return;
    await saveSettings(settings => ({ ...settings, [field]: result.filePaths[0] }));
    await refresh();
  });
  register('set-bios', async file => {
    if (typeof file !== 'string' || !state.bios.some(item => item.file === file)) throw new Error('BIOS indisponível.');
    await saveSettings(settings => ({ ...settings, ps2BiosFile: file }));
    publish();
  });
  register('set-start-mode', async mode => {
    if (!isStartMode(mode)) throw new Error('Modo de abertura inválido.');
    await saveSettings(settings => ({ ...settings, startMode: mode }));
    publish();
  });
  register('quit', () => window.close());
  register('shutdown-computer', () => {
    if (sessions.active()) throw new Error('Encerre a sessão atual antes de desligar o computador.');
    return shutdownComputer();
  });
  register('open-ps3-firmware-page', () => shell.openExternal(ps3FirmwarePage));
  register('add-directory', async id => {
    if (!isPlatform(id)) throw new Error('Plataforma inválida.');
    const result = await dialog.showOpenDialog(window, {
      title: id === 'pc' ? 'Selecionar pasta de jogos de PC'
        : id === 'snes' ? 'Selecionar pasta de ROMs do Super Nintendo' : 'Adicionar pasta de jogos',
      defaultPath: state.settings.gameDirectories[id][0] ?? (id === 'snes' ? snesRomSuggestion : id === 'pc' ? pcGameSuggestion : undefined),
      properties: ['openDirectory'],
    });
    if (result.canceled) return;
    const directory = resolve(result.filePaths[0]);
    const included = (directories: string[]) => directories.some(item => item.toLowerCase() === directory.toLowerCase());
    if (included(state.settings.gameDirectories[id])) return;
    await saveSettings(settings => {
      const current = settings.gameDirectories[id];
      if (included(current)) return settings;
      return { ...settings, gameDirectories: { ...settings.gameDirectories, [id]: id === 'snes' ? [directory] : [...current, directory] } };
    });
    await refresh();
  });
  register('remove-directory', async (id, directory) => {
    if (!isPlatform(id) || typeof directory !== 'string') throw new Error('Pasta inválida.');
    await saveSettings(settings => ({
      ...settings,
      gameDirectories: { ...settings.gameDirectories, [id]: settings.gameDirectories[id].filter(item => item !== directory) },
    }));
    await refresh();
  });
  register('choose-pc-executable', async id => {
    const game = getPcGame(id);
    const choice = await dialog.showOpenDialog(window, {
      title: 'Selecionar executável de ' + game.name,
      defaultPath: game.executable ?? game.path,
      properties: ['openFile'],
      filters: [{ name: 'Executáveis Windows', extensions: ['exe'] }],
    });
    if (choice.canceled) return;
    const file = choice.filePaths[0];
    if (!await isPcExecutable(game.path, file)) {
      throw new Error('Selecione um arquivo .exe dentro da pasta de ' + game.name + '.');
    }
    getPcGame(id);
    await saveSettings(settings => ({ ...settings, pcExecutables: { ...settings.pcExecutables, [game.id]: file } }));
    await refresh();
  });
  register('launch-pc', (id, tv) => {
    const game = getPcGame(id);
    return sessions.launch(() => planPcLaunch(game), tv === true);
  });
  register('toggle-favorite', async id => {
    const game = state.games.find(item => item.id === id);
    if (!game) throw new Error('O jogo não consta na biblioteca atual.');
    await saveSettings(settings => ({
      ...settings,
      favorites: settings.favorites.includes(game.id)
        ? settings.favorites.filter(item => item !== game.id) : [...settings.favorites, game.id],
    }));
    publish();
  });
  register('show-in-folder', id => {
    const game = state.games.find(item => item.id === id);
    if (!game) throw new Error('O jogo não consta na biblioteca atual.');
    shell.showItemInFolder(game.console === 'pc' ? game.executable ?? game.path : game.path);
  });
  register('launch', async (id, mode, gameId, tv) => {
    if (!isConsole(id) || !isMode(mode)) throw new Error('Modo de inicialização inválido.');
    const game = state.games.find(item => item.console === id && item.id === gameId);
    if (mode === 'game' && !game) throw new Error('O jogo não consta na biblioteca atual.');
    await sessions.launch(() => planConsoleLaunch(state.settings, userData, id, mode, game?.path, game?.name), tv === true);
  });
  register('choose-game', async (id, directory) => {
    if (!isConsole(id) || typeof directory !== 'boolean' || (id !== 'ps3' && directory)) throw new Error('Escolha inválida.');
    const result = await dialog.showOpenDialog(window, {
      title: directory ? 'Selecionar pasta de um jogo do PS3' : 'Selecionar jogo',
      defaultPath: state.settings.gameDirectories[id][0],
      properties: directory ? ['openDirectory'] : ['openFile'],
      filters: directory ? undefined : [{ name: 'Jogos de ' + id.toUpperCase(), extensions: extensions[id] }],
    });
    if (result.canceled) return;
    const path = result.filePaths[0];
    if (directory) {
      const game = await findPs3Boot(path);
      if (!game) throw new Error('A pasta precisa conter PS3_GAME/USRDIR/EBOOT.BIN ou USRDIR/EBOOT.BIN.');
      await sessions.launch(() => planConsoleLaunch(state.settings, userData, id, 'game', game.executable, game.title ?? basename(path)));
    } else {
      if (!extensions[id].includes(extname(path).slice(1).toLowerCase())) throw new Error('Formato de jogo incompatível.');
      await sessions.launch(() => planConsoleLaunch(state.settings, userData, id, 'game', path));
    }
  });
  register('stop', sessions.stop);
  register('detach', sessions.detach);
  register('attach', sessions.attach);
  register('display-mode', async mode => {
    if (!isDisplayMode(mode)) throw new Error('Modo de exibição inválido.');
    await sessions.setDisplayMode(mode);
  });
  register('window-action', sessions.windowAction);
  register('check-update', updates.check);
  register('install-update', updates.installNow);
  register('set-update-token', async token => {
    await accessToken.set(token);
    state.updateTokenSaved = true;
    publish();
    void updates.check();
  });
  register('clear-update-token', async () => {
    await accessToken.clear();
    state.updateTokenSaved = false;
    publish();
    void updates.check();
  });
  register('open-update-token-page', () => shell.openExternal(updateTokenPage));
  register('tv-fullscreen', active => {
    if (typeof active !== 'boolean') throw new Error('Modo de tela inválido.');
    // A running session controls the fullscreen state from its own toolbar.
    if (active && state.session) return;
    // Startup decides how to reveal the window, and changing a hidden one would show it early.
    if (!window.isVisible()) return;
    if (window.isFullScreen() !== active) window.setFullScreen(active);
  });

  ipcMain.on('arcade:viewport', (event, bounds: Viewport | null) => {
    if (!senderAllowed(event) || window.isFullScreen()) return;
    if (bounds === null) {
      sessions.setViewport(null);
      return;
    }
    if (typeof bounds !== 'object' || !bounds) return;
    const dimensions = [bounds.x, bounds.y, bounds.width, bounds.height];
    const size = window.getContentBounds();
    if (!dimensions.every(Number.isFinite) || bounds.x < 0 || bounds.y < 0 || bounds.width < 1 || bounds.height < 1 ||
        bounds.x + bounds.width > size.width + 2 || bounds.y + bounds.height > size.height + 2) return;
    sessions.setViewport({
      x: Math.round(bounds.x), y: Math.round(bounds.y), width: Math.floor(bounds.width), height: Math.floor(bounds.height),
    });
  });
}
