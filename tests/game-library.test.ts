import assert from 'node:assert/strict';
import { test } from 'node:test';
import { createGameLibrary } from '../src/application/library/game-library';
import type { Game } from '../src/domain/games';
import type { Settings } from '../src/domain/settings';
import { id, makeState } from './helpers';

function setup() {
  const state = makeState();
  const scans: { settings: Settings; finish: () => void }[] = [];
  const library = createGameLibrary(state, { save: async () => {} }, {
    detectInstallations: async () => ({ installed: { ps2: true, ps3: true, snes: true }, ps3Firmware: true }),
    discoverBios: async () => [{ file: 'bios.bin', label: 'BIOS' }],
    scanConsoles: settings => new Promise(resolve => scans.push({
      settings,
      finish: () => resolve(settings.gameDirectories.ps2.map((path): Game => ({
        id: id('a'), console: 'ps2', name: path, format: 'ISO', path,
      }))),
    })),
    scanPc: async () => [],
  }, () => {});
  return { state, library, scans };
}

const settle = () => new Promise(resolve => setImmediate(resolve));

test('favoritar durante a varredura preserva o resultado e o favorito', async () => {
  const { state, library, scans } = setup();
  state.settings.gameDirectories.ps2 = ['jogo'];
  const refresh = library.refresh();
  await library.saveSettings(settings => ({ ...settings, favorites: [id('a')] }));
  scans[0].finish();
  await refresh;
  assert.equal(scans.length, 1);
  assert.equal(state.games.length, 1);
  assert.deepEqual(state.settings.favorites, [id('a')]);
  assert.equal(state.settings.ps2BiosFile, 'bios.bin');
});

test('mudar as pastas durante a varredura refaz a busca', async () => {
  const { state, library, scans } = setup();
  const refresh = library.refresh();
  await library.saveSettings(settings => ({ ...settings, gameDirectories: { ...settings.gameDirectories, ps2: ['novo'] } }));
  scans[0].finish();
  await settle();
  assert.equal(scans.length, 2);
  scans[1].finish();
  await refresh;
  assert.deepEqual(state.games.map(game => game.name), ['novo']);
});

test('uma falha de gravação não bloqueia as seguintes nem altera o estado', async () => {
  const state = makeState();
  let fail = true;
  const library = createGameLibrary(state, { save: async () => { if (fail) throw new Error('disco cheio'); } }, {
    detectInstallations: async () => ({ installed: state.installed, ps3Firmware: false }),
    discoverBios: async () => [], scanConsoles: async () => [], scanPc: async () => [],
  }, () => {});
  await assert.rejects(library.saveSettings(settings => ({ ...settings, favorites: [id('a')] })), /disco cheio/);
  assert.deepEqual(state.settings.favorites, []);
  fail = false;
  await library.saveSettings(settings => ({ ...settings, favorites: [id('b')] }));
  assert.deepEqual(state.settings.favorites, [id('b')]);
});
