import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { readFile, readdir, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import { test } from 'node:test';
import { createAppUpdates } from '../src/application/updates/app-updates';
import type { UpdateAdapters } from '../src/application/updates/app-updates';
import { isNewerVersion } from '../src/domain/update';
import { downloadRelease, latestRelease, updateRepository } from '../src/infrastructure/updates/github-releases';
import { createAccessToken } from '../src/infrastructure/updates/access-token';
import { createPortableUpdates } from '../src/infrastructure/updates/portable-updates';
import { makeState, temporaryDirectory } from './helpers';

const content = Buffer.from('executável novo '.repeat(1000));
const sha256 = createHash('sha256').update(content).digest('hex');
const url = 'https://github.com/' + updateRepository + '/releases/download/v0.3.0/EmulaGames.exe';
const release = { version: '0.3.0', url, size: content.length, sha256 };
const asset = { name: 'EmulaGames.exe', size: content.length, digest: 'sha256:' + sha256, browser_download_url: url };
const reply = (body: unknown, status = 200) => async () => new Response(JSON.stringify(body), { status });
const nothing = () => {};

test('compara versões por número e recusa formatos inesperados', () => {
  assert.equal(isNewerVersion('v0.10.0', '0.9.9'), true);
  assert.equal(isNewerVersion('0.2.0', '0.2.0'), false);
  assert.equal(isNewerVersion('0.1.9', '0.2.0'), false);
  assert.equal(isNewerVersion('1.0.0', '0.9.9'), true);
  assert.equal(isNewerVersion('1.0.0-beta', '0.2.0'), false);
});

test('lê a versão publicada e recusa dados incompletos ou de outra origem', async () => {
  assert.deepEqual(await latestRelease(reply({ tag_name: 'v0.3.0', assets: [asset] })), release);
  const invalid = [
    null, {}, { tag_name: 'v0.3.0', assets: [] }, { tag_name: 'nova', assets: [asset] },
    ...[{ digest: null }, { size: 0 }, { browser_download_url: 'https://exemplo.com/EmulaGames.exe' }]
      .map(change => ({ tag_name: 'v0.3.0', assets: [{ ...asset, ...change }] })),
  ];
  for (const body of invalid) await assert.rejects(latestRelease(reply(body)), /incompleta/);
  await assert.rejects(latestRelease(reply({}, 403)), /código 403/);
  await assert.rejects(latestRelease(async () => { throw new TypeError('fetch failed'); }), /conexão com a internet/);
});

test('baixa, verifica e reaproveita o arquivo da atualização', async context => {
  const directory = join(await temporaryDirectory(context), 'updates');
  const percents: number[] = [];
  const file = await downloadRelease(async () => new Response(content), directory, release, percent => percents.push(percent));
  assert.deepEqual(await readFile(file), content);
  assert.equal(percents.at(-1), 100);
  const again = await downloadRelease(async () => { throw new Error('não deveria baixar'); }, directory, release, nothing);
  assert.equal(again, file);
  await writeFile(file, 'alterado');
  await downloadRelease(async () => new Response(content), directory, release, nothing);
  assert.deepEqual(await readFile(file), content);
});

test('descarta downloads adulterados, truncados, maiores ou interrompidos', async context => {
  const directory = join(await temporaryDirectory(context), 'updates');
  const changed = Buffer.from(content);
  changed[0] ^= 1;
  const broken = new ReadableStream({
    start(stream) { stream.enqueue(new Uint8Array(content.subarray(0, 10))); },
    pull(stream) { stream.error(new Error('conexão perdida')); },
  });
  const cases: [BodyInit, RegExp][] = [
    [changed, /integridade/], [content.subarray(1), /integridade/],
    [Buffer.concat([content, content]), /tamanho inesperado/], [broken, /interrompido/],
  ];
  for (const [body, message] of cases) {
    await assert.rejects(downloadRelease(async () => new Response(body), directory, release, nothing), message);
    assert.deepEqual(await readdir(directory), []);
  }
});

test('o pedido de instalação informa arquivo, hash e reinício ao lançador', async context => {
  const directory = await temporaryDirectory(context);
  const request = join(directory, 'update.txt');
  const updates = createPortableUpdates(reply({}), async url => url, () => null, directory, request);
  await updates.requestInstall('C:\\Jogos\\não.exe', release, false);
  assert.equal(await readFile(request, 'utf8'), 'C:\\Jogos\\não.exe\n' + sha256 + '\nexit');
  await updates.requestInstall('C:\\Jogos\\não.exe', release, true);
  assert.match(await readFile(request, 'utf8'), /\nrestart$/);
});

const token = 'github_pat_' + 'a'.repeat(30);

test('diferencia repositório privado, código recusado e falta de versões', async () => {
  await assert.rejects(latestRelease(reply({}, 404)), /é privado/);
  await assert.rejects(latestRelease(reply({}, 404), token), /permissão/);
  await assert.rejects(latestRelease(reply({}, 401), token), /vencido/);
  const empty = async (address: string) => new Response('{}', { status: address.endsWith('/latest') ? 404 : 200 });
  await assert.rejects(latestRelease(empty), /Nenhuma versão/);
});

test('o repositório privado recebe o código somente pela API', async context => {
  const directory = await temporaryDirectory(context);
  const api = 'https://api.github.com/repos/' + updateRepository + '/releases/assets/7';
  const storage = 'https://objects.example/arquivo';
  const requests: [string, string | undefined][] = [];
  const updates = createPortableUpdates(async (address, init) => {
    requests.push([new URL(address).host, init.headers?.Authorization]);
    if (address !== storage && !init.headers?.Authorization) return new Response('{}', { status: 404 });
    return address === storage ? new Response(content) : new Response(JSON.stringify({ tag_name: 'v0.3.0', assets: [{ ...asset, url: api }] }));
  }, async (address, headers) => {
    requests.push([new URL(address).host, headers.Authorization]);
    return storage;
  }, () => token, directory, join(directory, 'update.txt'));
  const file = await updates.download(await updates.latest(), nothing);
  assert.deepEqual(await readFile(file), content);
  assert.deepEqual(requests, [['api.github.com', undefined], ['api.github.com', undefined], ['api.github.com', 'Bearer ' + token], ['api.github.com', 'Bearer ' + token], ['objects.example', undefined]]);
});

test('o repositório público atualiza sem usar o código salvo, mesmo vencido', async context => {
  const directory = await temporaryDirectory(context);
  const updates = createPortableUpdates(async (address, init) => {
    if (init.headers?.Authorization) return new Response('{}', { status: 401 });
    return address === url ? new Response(content) : new Response(JSON.stringify({ tag_name: 'v0.3.0', assets: [asset] }));
  }, async () => { throw new Error('não deveria usar o código'); }, () => token, directory, join(directory, 'update.txt'));
  assert.deepEqual(await readFile(await updates.download(await updates.latest(), nothing)), content);
});

test('o código de acesso é cifrado, recarregado e removido', async context => {
  const file = join(await temporaryDirectory(context), 'github-access.bin');
  const flip = (value: Buffer) => Buffer.from(value.map(byte => byte ^ 90));
  const encryption = {
    isAsyncEncryptionAvailable: async () => true, encryptStringAsync: async (value: string) => flip(Buffer.from(value)),
    decryptStringAsync: async (value: Buffer) => ({ result: flip(value).toString() }),
  };
  const saved = await createAccessToken(file, encryption);
  assert.equal(saved.get(), null);
  for (const invalid of ['', 'curto', token + '\nX: y', 7]) await assert.rejects(saved.set(invalid), /formato inválido/);
  await assert.rejects((await createAccessToken(file, { ...encryption, isAsyncEncryptionAvailable: async () => false })).set(token), /segurança/);
  await saved.set(' ' + token + '\n');
  assert.equal((await readFile(file)).includes(token), false);
  assert.equal((await createAccessToken(file, encryption)).get(), token);
  await saved.clear();
  assert.equal((await createAccessToken(file, encryption)).get(), null);
});

function setup(changes: Partial<UpdateAdapters> = {}) {
  const state = makeState();
  const game = { active: false };
  const calls: string[] = [];
  const updates = createAppUpdates(state, {
    latest: async () => release,
    download: async () => 'novo.exe',
    prune: async () => { calls.push('prune'); },
    requestInstall: async (_file, _release, restart) => { calls.push(restart ? 'restart' : 'exit'); },
    ...changes,
  }, () => game.active, () => calls.push('quit'), nothing);
  return { state, game, calls, updates };
}

test('prepara a atualização para o fechamento e reinicia a pedido', async () => {
  const { state, calls, updates } = setup();
  await assert.rejects(updates.installNow(), /Nenhuma atualização/);
  await updates.check();
  assert.deepEqual(state.update, { phase: 'ready', version: '0.3.0' });
  assert.deepEqual(calls, ['exit']);
  await updates.installNow();
  assert.deepEqual(calls, ['exit', 'restart', 'quit']);
});

test('nunca reinicia com um jogo aberto, nem quando ele abre durante o pedido', async () => {
  const { game, calls, updates } = setup({
    requestInstall: async (_file, _release, restart) => {
      calls.push(restart ? 'restart' : 'exit');
      if (restart) game.active = true;
    },
  });
  await updates.check();
  game.active = true;
  await assert.rejects(updates.installNow(), /Encerre o jogo/);
  assert.deepEqual(calls, ['exit']);
  game.active = false;
  await assert.rejects(updates.installNow(), /Encerre o jogo/);
  assert.deepEqual(calls, ['exit', 'restart', 'exit']);
});

test('falhas ficam na situação da atualização e permitem tentar de novo', async () => {
  let fail = true;
  const { state, updates } = setup({ latest: async () => { if (fail) throw new Error('sem rede'); return release; } });
  await updates.check();
  assert.deepEqual(state.update, { phase: 'failed', detail: 'sem rede' });
  assert.equal(state.notice, '');
  fail = false;
  await updates.check();
  assert.equal(state.update.phase, 'ready');
});

test('a mesma versão não é baixada e limpa arquivos antigos', async () => {
  const { state, calls, updates } = setup({ latest: async () => ({ ...release, version: '0.2.0' }) });
  await updates.check();
  assert.equal(state.update.phase, 'current');
  assert.deepEqual(calls, ['prune']);
});

test('a procura automática espera o fim do jogo', async context => {
  context.mock.timers.enable({ apis: ['setTimeout'] });
  const { state, game, updates } = setup();
  game.active = true;
  updates.start();
  context.mock.timers.tick(10_000);
  assert.equal(state.update.phase, 'idle');
  game.active = false;
  context.mock.timers.tick(10 * 60 * 1000);
  assert.equal(state.update.phase, 'checking');
  updates.stop();
});
