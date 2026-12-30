import assert from 'node:assert/strict';
import { mkdir, readFile, readdir, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import { test } from 'node:test';
import type { TestContext } from 'node:test';
import { createSettingsStore } from '../src/infrastructure/settings/store';
import { id, temporaryDirectory } from './helpers';

async function setup(context: TestContext) {
  const home = await temporaryDirectory(context);
  const settingsFile = join(home, 'settings.json');
  return { home, settingsFile, store: createSettingsStore({ settingsFile, home, documents: home }) };
}

test('primeira abertura usa os padrões sem aviso', async context => {
  const { store } = await setup(context);
  const { settings, notice } = await store.load();
  assert.deepEqual(settings.favorites, []);
  assert.equal(notice, '');
});

test('preferências gravadas são lidas de volta', async context => {
  const { store } = await setup(context);
  const { settings } = await store.load();
  const changed = { ...settings, favorites: [id('a')], playStats: { [id('a')]: { lastPlayed: 5, seconds: 60 } } };
  await store.save(changed);
  assert.deepEqual(await store.load(), { settings: changed, notice: '' });
});

for (const damaged of ['{"favorites": [', '', 'null', '[]']) {
  test('arquivo danificado ' + JSON.stringify(damaged) + ' é guardado e a cópia é restaurada', async context => {
    const { home, settingsFile, store } = await setup(context);
    const { settings } = await store.load();
    const kept = { ...settings, favorites: [id('a')] };
    await store.save(kept);
    await store.save(kept);
    await writeFile(settingsFile, damaged);

    const recovered = await store.load();
    assert.deepEqual(recovered.settings.favorites, [id('a')]);
    assert.match(recovered.notice, /restaurada/);
    const aside = (await readdir(home)).find(file => file.includes('.corrompido-'));
    assert.ok(aside);
    assert.equal(await readFile(join(home, aside), 'utf8'), damaged);

    await store.save(recovered.settings);
    const next = await store.load();
    assert.deepEqual(next.settings.favorites, [id('a')]);
    assert.equal(next.notice, '');
  });
}

test('sem cópia válida, o arquivo danificado sobrevive à próxima gravação', async context => {
  const { home, settingsFile, store } = await setup(context);
  await writeFile(settingsFile, '{quebrado');
  const { settings, notice } = await store.load();
  assert.match(notice, /padrão/);
  await store.save(settings);
  const aside = (await readdir(home)).find(file => file.includes('.corrompido-'));
  assert.equal(await readFile(join(home, aside!), 'utf8'), '{quebrado');
});

test('erro de leitura não é tratado como configuração vazia', async context => {
  const { settingsFile, store } = await setup(context);
  await mkdir(settingsFile);
  await assert.rejects(store.load());
});

test('o modo de abertura é lido de volta, e um valor desconhecido usa a área de trabalho', async context => {
  const { settingsFile, store } = await setup(context);
  const { settings } = await store.load();
  assert.equal(settings.startMode, 'desktop');
  await store.save({ ...settings, startMode: 'tv' });
  assert.equal((await store.load()).settings.startMode, 'tv');
  await writeFile(settingsFile, '{"startMode":"outro"}');
  assert.equal((await store.load()).settings.startMode, 'desktop');
});
