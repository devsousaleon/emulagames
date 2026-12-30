import assert from 'node:assert/strict';
import { writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import { test } from 'node:test';
import type { TestContext } from 'node:test';
import { createGameLibrary } from '../src/application/library/game-library';
import { createGameSessions } from '../src/application/sessions/game-sessions';
import type { GameRuntime, LaunchPlan } from '../src/application/sessions/game-sessions';
import { createWindowsGameRuntime } from '../src/infrastructure/windows/game-runtime';
import { id, makeState, temporaryDirectory } from './helpers';

const game = id('c');
const plan = (executable = 'jogo.exe', cwd = '.'): LaunchPlan => ({
  platform: 'pc', mode: 'game', label: 'Jogo', application: 'Jogo', installation: { executable, cwd }, args: [], gameId: game,
});

function setup(runtime: GameRuntime) {
  const state = makeState();
  const saved = { seconds: 0 };
  const screen = { fullscreen: false, minimized: false, focused: 0 };
  const window = {
    isMinimized: () => screen.minimized, isMaximized: () => false, isFullScreen: () => screen.fullscreen,
    minimize() {}, maximize() {}, unmaximize() {}, setFullScreen(value: boolean) { screen.fullscreen = value; }, focus() { screen.focused++; },
  };
  const library = createGameLibrary(state, {
    async save(settings) {
      await new Promise(resolve => setImmediate(resolve));
      saved.seconds = settings.playStats[game]?.seconds ?? 0;
    },
  }, {
    detectInstallations: async () => ({ installed: state.installed, ps3Firmware: false }),
    discoverBios: async () => [], scanConsoles: async () => [], scanPc: async () => [],
  }, () => {});
  const sessions = createGameSessions(state, window, runtime, library.saveSettings, () => {});
  return { state, sessions, saved, screen };
}

function fakeRuntime() {
  let events: Parameters<GameRuntime['start']>[1];
  let bridge: Parameters<GameRuntime['openBridge']>[3];
  const sent: string[] = [];
  const runtime: GameRuntime = {
    start(_plan, listeners) { events = listeners; events.ready(1); },
    openBridge(_pid, _plan, _display, listeners) {
      bridge = listeners;
      return { send: line => { sent.push(line); }, close() {} };
    },
  };
  return { runtime, sent, line: (line: string) => bridge.line(line) };
}

function mockClock(context: TestContext) {
  context.mock.timers.enable({ apis: ['Date', 'setTimeout'], now: 1_000_000 });
  return context.mock.timers;
}

test('erro síncrono ao abrir encerra a sessão e permite tentar de novo', async () => {
  let attempts = 0;
  const { state, sessions } = setup({
    start() { attempts++; throw Object.assign(new Error('spawn UNKNOWN'), { code: 'UNKNOWN' }); },
    openBridge() { throw new Error('não deveria abrir'); },
  });
  await sessions.launch(async () => plan());
  assert.equal(state.session, null);
  assert.match(state.notice, /Não foi possível abrir Jogo.*administrador/);
  await sessions.launch(async () => plan());
  assert.equal(attempts, 2);
});

test('executável inválido real não prende a sessão', { skip: process.platform !== 'win32' }, async context => {
  const directory = await temporaryDirectory(context);
  const executable = join(directory, 'jogo.exe');
  await writeFile(executable, 'não é um executável');
  const { state, sessions } = setup(createWindowsGameRuntime('ausente.exe', () => Buffer.alloc(8)));
  await sessions.launch(async () => plan(executable, directory));
  for (let i = 0; i < 100 && state.session; i++) await new Promise(resolve => setTimeout(resolve, 10));
  assert.equal(state.session, null);
  assert.match(state.notice, /Não foi possível abrir/);
});

test('fechar o app grava o tempo jogado antes de concluir', async context => {
  const clock = mockClock(context);
  const fake = fakeRuntime();
  const { sessions, saved } = setup(fake.runtime);
  await sessions.launch(async () => plan());
  clock.tick(90_000);
  const release = sessions.releaseForExit();
  assert.equal(fake.sent.at(-1), 'detach');
  fake.line('external');
  await release;
  assert.equal(saved.seconds, 90);
});

test('janela já destacada também tem o tempo gravado ao fechar o app', async context => {
  const clock = mockClock(context);
  const fake = fakeRuntime();
  const { sessions, saved } = setup(fake.runtime);
  await sessions.launch(async () => plan());
  fake.line('external');
  clock.tick(30_000);
  await sessions.releaseForExit();
  assert.equal(saved.seconds, 30);
});

test('jogo que termina durante o fechamento não conta o tempo em dobro', async context => {
  const clock = mockClock(context);
  const fake = fakeRuntime();
  const { state, sessions, saved } = setup(fake.runtime);
  await sessions.launch(async () => plan());
  clock.tick(60_000);
  const release = sessions.releaseForExit();
  fake.line('ended');
  await release;
  assert.equal(state.session, null);
  assert.equal(saved.seconds, 60);
});

test('jogo aberto pelo Modo TV mantém a tela cheia até terminar e devolve o foco', async () => {
  const fake = fakeRuntime();
  const { state, sessions, screen } = setup(fake.runtime);
  screen.fullscreen = true;
  await sessions.launch(async () => plan(), true);
  assert.equal(fake.sent.at(-1), 'viewport fullscreen');
  for (const line of ['starting', 'waiting', 'embedded']) {
    fake.line(line);
    assert.equal(screen.fullscreen, true, line);
    assert.equal(state.session?.tv, true, line);
  }
  assert.equal(screen.focused, 0);
  fake.line('ended');
  assert.equal(state.session, null);
  assert.equal(screen.fullscreen, true);
  assert.equal(screen.focused, 1);
});

test('F11 devolve a janela, que não volta sozinha à tela cheia', async () => {
  const fake = fakeRuntime();
  const { state, sessions, screen } = setup(fake.runtime);
  await sessions.launch(async () => plan(), true);
  assert.equal(screen.fullscreen, true);
  fake.line('embedded');
  fake.line('leave-fullscreen');
  assert.equal(screen.fullscreen, false);
  assert.equal(state.session?.tv, false);
  fake.line('starting');
  fake.line('embedded');
  assert.equal(screen.fullscreen, false);
});

test('jogo destacado sai da tela cheia do Modo TV', async () => {
  const fake = fakeRuntime();
  const { state, sessions, screen } = setup(fake.runtime);
  await sessions.launch(async () => plan(), true);
  fake.line('external');
  assert.equal(screen.fullscreen, false);
  assert.equal(state.session?.tv, false);
});

test('jogo em janela direta aberto pelo Modo TV recupera a tela cheia depois de minimizar', async () => {
  const fake = fakeRuntime();
  const { state, sessions, screen } = setup(fake.runtime);
  screen.fullscreen = true;
  await sessions.launch(async () => ({ ...plan(), directWindow: true }), true);
  assert.equal(fake.sent.at(-1), 'viewport fullscreen');
  fake.line('embedded');
  assert.equal(state.session?.fullscreen, true);
  screen.minimized = true;
  sessions.onMinimize();
  assert.equal(fake.sent.at(-1), 'viewport');
  screen.minimized = false;
  sessions.onRestore();
  assert.equal(fake.sent.at(-1), 'viewport fullscreen');
  fake.line('leave-fullscreen');
  assert.equal(state.session?.fullscreen, false);
  assert.equal(screen.fullscreen, false);
});

test('jogo aberto pela área de trabalho continua saindo da tela cheia ao terminar', async () => {
  const fake = fakeRuntime();
  const { sessions, screen } = setup(fake.runtime);
  await sessions.launch(async () => plan());
  fake.line('embedded');
  sessions.windowAction('toggle-fullscreen');
  assert.equal(screen.fullscreen, true);
  fake.line('ended');
  assert.equal(screen.fullscreen, false);
  assert.equal(screen.focused, 0);
});
