import assert from 'node:assert/strict';
import { test } from 'node:test';
import { pendingChecks, platformHealth } from '../src/presentation/renderer/app/games';
import { id, makeState } from './helpers';

const pcGame = (letter: string, executable: string | null) => ({
  id: id(letter), console: 'pc' as const, name: 'Jogo ' + letter, path: 'C:\\Jogos\\' + letter, executable,
});
const checks = (state: ReturnType<typeof makeState>, platform: string) =>
  platformHealth(state).find(item => item.id === platform)!.checks;

test('plataforma sem pasta de jogos recebe um aviso que não conta como pendência', () => {
  const state = makeState();
  for (const platform of ['ps2', 'ps3', 'snes', 'pc']) {
    assert.equal(checks(state, platform).find(check => check.label === 'Pasta de jogos')?.status, 'warning', platform);
  }
  assert.ok(pendingChecks(state).every(check => check.label !== 'Pasta de jogos'));
  state.settings.gameDirectories.ps2 = ['C:\\Jogos'];
  assert.equal(checks(state, 'ps2').at(-1)?.status, 'ok');
});

test('jogos na pasta padrão do emulador dispensam o aviso', () => {
  const state = makeState();
  state.games = [{ id: id('a'), console: 'ps2', name: 'Jogo', format: 'iso', path: 'C:\\jogos\\a.iso' }];
  assert.equal(checks(state, 'ps2').at(-1)?.status, 'ok');
});

test('executáveis de PC só aparecem depois de adicionar uma pasta', () => {
  const state = makeState();
  const executables = () => checks(state, 'pc').find(check => check.label === 'Executáveis');
  assert.equal(executables(), undefined);
  state.settings.gameDirectories.pc = ['C:\\Jogos'];
  assert.equal(executables()?.status, 'warning');
  state.games = [pcGame('a', 'C:\\Jogos\\a\\a.exe')];
  assert.deepEqual([executables()?.status, executables()?.detail], ['ok', 'Todos os jogos têm executável']);
  state.games.push(pcGame('b', null));
  assert.deepEqual([executables()?.status, executables()?.detail], ['error', '1 jogo sem executável']);
});

test('o PCSX2 integrado dispensa o executável e cede lugar ao que o usuário escolher', () => {
  const state = makeState();
  state.bundled = { ps2: '2.8.2' };
  assert.deepEqual(checks(state, 'ps2')[0], { status: 'ok', label: 'Emulador integrado', detail: 'PCSX2 2.8.2' });
  state.settings.ps2External = true;
  assert.equal(checks(state, 'ps2')[0]?.status, 'error');
  assert.equal(checks(state, 'ps3')[0]?.status, 'error');
});

test('o RPCS3 integrado também cede lugar ao que o usuário escolher', () => {
  const state = makeState();
  state.bundled = { ps3: '0.0.44-1-abc' };
  assert.deepEqual(checks(state, 'ps3')[0], { status: 'ok', label: 'Emulador integrado', detail: 'RPCS3 0.0.44-1-abc' });
  state.settings.ps3External = true;
  assert.equal(checks(state, 'ps3')[0]?.status, 'error');
});

test('o ares só existe dentro do executável portátil', () => {
  const state = makeState();
  assert.equal(checks(state, 'snes')[0]?.status, 'error');
  assert.equal(checks(state, 'snes')[0]?.fix, undefined);
  state.bundled = { snes: '148' };
  assert.deepEqual(checks(state, 'snes')[0], { status: 'ok', label: 'Emulador integrado', detail: 'ares 148' });
});
