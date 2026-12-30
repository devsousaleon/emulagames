import { contextBridge, ipcRenderer } from 'electron';
import type { DesktopApi, Snapshot, StartupProgress } from '../../shared/desktop-api';

const desktop: DesktopApi = {
  snapshot: () => ipcRenderer.invoke('arcade:get'),
  startup: () => ipcRenderer.invoke('arcade:get-startup'),
  refresh: () => ipcRenderer.invoke('arcade:refresh'),
  pickSetting: key => ipcRenderer.invoke('arcade:pick-setting', key),
  setBios: file => ipcRenderer.invoke('arcade:set-bios', file),
  openPs3FirmwarePage: () => ipcRenderer.invoke('arcade:open-ps3-firmware-page'),
  addDirectory: id => ipcRenderer.invoke('arcade:add-directory', id),
  removeDirectory: (id, directory) => ipcRenderer.invoke('arcade:remove-directory', id, directory),
  choosePcExecutable: id => ipcRenderer.invoke('arcade:choose-pc-executable', id),
  launchPcGame: (id, tv) => ipcRenderer.invoke('arcade:launch-pc', id, tv),
  toggleFavorite: id => ipcRenderer.invoke('arcade:toggle-favorite', id),
  showInFolder: id => ipcRenderer.invoke('arcade:show-in-folder', id),
  launch: (id, mode, gameId, tv) => ipcRenderer.invoke('arcade:launch', id, mode, gameId, tv),
  chooseGame: (id, directory) => ipcRenderer.invoke('arcade:choose-game', id, directory),
  stop: () => ipcRenderer.invoke('arcade:stop'),
  detach: () => ipcRenderer.invoke('arcade:detach'),
  attach: () => ipcRenderer.invoke('arcade:attach'),
  setDisplayMode: mode => ipcRenderer.invoke('arcade:display-mode', mode),
  windowAction: action => ipcRenderer.invoke('arcade:window-action', action),
  checkForUpdate: () => ipcRenderer.invoke('arcade:check-update'),
  installUpdate: () => ipcRenderer.invoke('arcade:install-update'),
  setUpdateToken: token => ipcRenderer.invoke('arcade:set-update-token', token),
  clearUpdateToken: () => ipcRenderer.invoke('arcade:clear-update-token'),
  openUpdateTokenPage: () => ipcRenderer.invoke('arcade:open-update-token-page'),
  setTvFullscreen: active => ipcRenderer.invoke('arcade:tv-fullscreen', active),
  setStartMode: mode => ipcRenderer.invoke('arcade:set-start-mode', mode),
  quit: () => ipcRenderer.invoke('arcade:quit'),
  shutdownComputer: () => ipcRenderer.invoke('arcade:shutdown-computer'),
  viewport: bounds => ipcRenderer.send('arcade:viewport', bounds),
  onSnapshot: callback => {
    const listener = (_event: Electron.IpcRendererEvent, snapshot: Snapshot) => callback(snapshot);
    ipcRenderer.on('arcade:snapshot', listener);
    return () => ipcRenderer.removeListener('arcade:snapshot', listener);
  },
  onStartup: callback => {
    const listener = (_event: Electron.IpcRendererEvent, progress: StartupProgress) => callback(progress);
    ipcRenderer.on('arcade:startup', listener);
    return () => ipcRenderer.removeListener('arcade:startup', listener);
  },
};

contextBridge.exposeInMainWorld('arcade', desktop);
