import assert from 'node:assert/strict';
import { test } from 'node:test';
import { createShortcutReader } from '../src/presentation/renderer/integration/padShortcuts';

const pad = (pressed: number[], index = 0, mapping = 'standard') =>
  ({ index, mapping, buttons: Array.from({ length: 17 }, (_, button) => ({ pressed: pressed.includes(button) })) });

test('cada combinação precisa ser mantida e vale uma vez', () => {
  const read = createShortcutReader();
  assert.deepEqual(read([pad([8, 5])], 0), []);
  assert.deepEqual(read([pad([8, 5])], 260), ['save']);
  assert.deepEqual(read([pad([8, 5])], 900), []);
  assert.deepEqual(read([pad([8])], 950), []);
  assert.deepEqual(read([pad([8, 4])], 1000), []);
  assert.deepEqual(read([pad([8, 4])], 1300), ['load']);
  assert.deepEqual(read([pad([8, 9])], 1400), []);
  assert.deepEqual(read([pad([8, 9])], 2300), []);
  assert.deepEqual(read([pad([8, 9])], 2400), ['quit']);
});

test('outro botão, outro controle ou posições desconhecidas não formam uma combinação', () => {
  const read = createShortcutReader();
  read([pad([8, 5, 4])], 0);
  assert.deepEqual(read([pad([8, 5, 4])], 2000), []);
  read([pad([8]), pad([5], 1)], 2100);
  assert.deepEqual(read([pad([8]), pad([5], 1)], 4000), []);
  read([null, pad([8, 9], 2, '')], 4100);
  assert.deepEqual(read([null, pad([8, 9], 2, '')], 6000), []);
});
