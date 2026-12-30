import assert from 'node:assert/strict';
import { writeFile } from 'node:fs/promises';
import { join, resolve } from 'node:path';
import { test } from 'node:test';
import { createGameLibrary } from '../src/application/library/game-library';
import { registerDesktopHandlers } from '../src/presentation/desktop/ipc';
import type { Snapshot } from '../src/shared/desktop-api';
import { handlers, opened, picker } from './electron-stub';
import { id, makeState, temporaryDirectory } from './helpers';

const played = { [id('b')]: { lastPlayed: 1, seconds: 60 } };

// Dispara a ação com uma gravação de tempo de jogo ainda pendente na fila.
async function invokeDuringWrite(state: Snapshot, channel: string, ...args: unknown[]) {
  const library = createGameLibrary(state, { save: () => new Promise(done => setTimeout(done, 5)) }, {
    detectInstallations: async () => ({ installed: state.installed, ps3Firmware: false }),
    discoverBios: async () => state.bios, scanConsoles: async () => [],
    scanPc: async () => state.games.filter(game => game.console === 'pc'),
  }, () => {});
  const frame = { url: 'app://teste' };
  const window = { isDestroyed: () => false, webContents: {} };
  registerDesktopHandlers({
    window: window as never, viewUrl: frame.url, state, userData: '', library, sessions: {} as never, updates: {} as never, accessToken: {} as never,
    shutdownComputer: async () => {},
    getStartup: () => ({ percent: 100, label: '' }), publish() {},
  });
  const pending = library.saveSettings(settings => ({ ...settings, playStats: played }));
  await handlers.get('arcade:' + channel)!({ sender: window.webContents, senderFrame: frame }, ...args);
  await pending;
  assert.deepEqual(state.settings.playStats, played);
}

test('a ajuda do firmware do PS3 abre o site oficial da PlayStation', async () => {
  await invokeDuringWrite(makeState(), 'open-ps3-firmware-page');
  assert.equal(opened.length, 1);
  assert.equal(new URL(opened[0]).origin, 'https://www.playstation.com');
});

test('trocar a BIOS preserva gravações pendentes', async () => {
  const state = makeState();
  state.bios = [{ file: 'x.bin', label: 'X' }];
  await invokeDuringWrite(state, 'set-bios', 'x.bin');
  assert.equal(state.settings.ps2BiosFile, 'x.bin');
});

test('trocar o executável do emulador preserva gravações pendentes', async () => {
  const state = makeState();
  picker.path = resolve('pcsx2.exe');
  await invokeDuringWrite(state, 'pick-setting', 'ps2Executable');
  assert.equal(state.settings.ps2Executable, picker.path);
});

test('adicionar uma pasta preserva gravações pendentes', async () => {
  const state = makeState();
  picker.path = resolve('jogos');
  await invokeDuringWrite(state, 'add-directory', 'ps2');
  assert.deepEqual(state.settings.gameDirectories.ps2, [picker.path]);
});

test('remover uma pasta preserva gravações pendentes', async () => {
  const state = makeState();
  state.settings.gameDirectories.ps2 = ['a', 'b'];
  await invokeDuringWrite(state, 'remove-directory', 'ps2', 'a');
  assert.deepEqual(state.settings.gameDirectories.ps2, ['b']);
});

test('escolher o executável de PC preserva gravações pendentes', async context => {
  const directory = await temporaryDirectory(context);
  picker.path = join(directory, 'jogo.exe');
  await writeFile(picker.path, '');
  const state = makeState();
  state.games = [{ id: id('c'), console: 'pc', name: 'Jogo', path: directory, executable: null }];
  await invokeDuringWrite(state, 'choose-pc-executable', id('c'));
  assert.equal(state.settings.pcExecutables[id('c')], picker.path);
});
