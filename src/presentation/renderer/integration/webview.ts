import type { DesktopApi, Snapshot, StartupProgress } from '../../../shared/desktop-api';

interface WebView {
  postMessage(message: unknown): void;
  addEventListener(type: 'message', listener: (event: MessageEvent<Message>) => void): void;
}

type Message = { id: number; data?: unknown; error?: string } | { name: 'snapshot' | 'startup'; data: unknown };

declare global {
  interface Window { chrome?: { webview?: WebView } }
}

// The window answers each call by its number and sends the events without one.
export function connectWebView(webview: WebView): DesktopApi {
  const pending = new Map<number, { resolve: (data: never) => void; reject: (error: Error) => void }>();
  const snapshots = new Set<(snapshot: Snapshot) => void>();
  const progress = new Set<(progress: StartupProgress) => void>();
  let calls = 0;

  webview.addEventListener('message', ({ data: message }) => {
    if ('name' in message) {
      if (message.name === 'snapshot') for (const callback of snapshots) callback(message.data as Snapshot);
      else for (const callback of progress) callback(message.data as StartupProgress);
      return;
    }
    const call = pending.get(message.id);
    pending.delete(message.id);
    if (message.error !== undefined) call?.reject(new Error(message.error));
    else call?.resolve(message.data as never);
  });

  const call = <Result = void>(method: keyof DesktopApi, ...args: unknown[]) => new Promise<Result>((resolve, reject) => {
    pending.set(++calls, { resolve, reject });
    webview.postMessage({ id: calls, method, args });
  });
  const subscribe = <Value>(listeners: Set<(value: Value) => void>, callback: (value: Value) => void) => {
    listeners.add(callback);
    return () => { listeners.delete(callback); };
  };

  return {
    snapshot: () => call('snapshot'),
    startup: () => call('startup'),
    refresh: () => call('refresh'),
    pickSetting: key => call('pickSetting', key),
    useBundled: console => call('useBundled', console),
    openSourcePage: console => call('openSourcePage', console),
    controls: (console, gameId) => call('controls', console, gameId),
    saveControls: (console, ports, gameId) => call('saveControls', console, ports, gameId),
    setGeneral: (console, choices, gameId) => call('setGeneral', console, choices, gameId),
    setHotkeys: hotkeys => call('setHotkeys', hotkeys),
    setBios: file => call('setBios', file),
    installPs3Firmware: () => call('installPs3Firmware'),
    openPs3FirmwarePage: () => call('openPs3FirmwarePage'),
    backupSaves: () => call('backupSaves'),
    restoreSaves: () => call('restoreSaves'),
    addDirectory: platform => call('addDirectory', platform),
    removeDirectory: (platform, directory) => call('removeDirectory', platform, directory),
    choosePcExecutable: id => call('choosePcExecutable', id),
    launchPcGame: (id, tv) => call('launchPcGame', id, tv),
    toggleFavorite: id => call('toggleFavorite', id),
    showInFolder: id => call('showInFolder', id),
    launch: (id, mode, gameId, tv, stateId) => call('launch', id, mode, gameId, tv, stateId),
    savedStates: gameId => call('savedStates', gameId),
    deleteSavedState: (gameId, stateId) => call('deleteSavedState', gameId, stateId),
    chooseGame: (id, directory) => call('chooseGame', id, directory),
    stop: () => call('stop'),
    detach: () => call('detach'),
    attach: () => call('attach'),
    padAction: action => call('padAction', action),
    setDisplayMode: mode => call('setDisplayMode', mode),
    windowAction: action => call('windowAction', action),
    checkForUpdate: () => call('checkForUpdate'),
    installUpdate: () => call('installUpdate'),
    installApp: () => call('installApp'),
    setUpdateToken: token => call('setUpdateToken', token),
    clearUpdateToken: () => call('clearUpdateToken'),
    openUpdateTokenPage: () => call('openUpdateTokenPage'),
    setTvFullscreen: active => call('setTvFullscreen', active),
    setStartMode: mode => call('setStartMode', mode),
    quit: () => call('quit'),
    shutdownComputer: () => call('shutdownComputer'),
    viewport: bounds => webview.postMessage({ method: 'viewport', args: [bounds] }),
    onSnapshot: callback => subscribe(snapshots, callback),
    onStartup: callback => subscribe(progress, callback),
  };
}
