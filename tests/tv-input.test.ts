import assert from 'node:assert/strict';
import { test } from 'node:test';
import { createGamepadReader, keyCommand } from '../src/presentation/renderer/integration/tvInput';

const pad = (index: number, axis = 0, pressed: number[] = []) => ({
  index, axes: [axis], buttons: Array.from({ length: 17 }, (_, button) => ({ pressed: pressed.includes(button) })),
});

test('segurar o analógico com outro controle parado move uma vez', () => {
  for (const order of [[0, 1], [1, 0]]) {
    const read = createGamepadReader();
    const pads = order.map(index => pad(index, index === 0 ? 1 : 0));
    assert.deepEqual(read(pads), ['right']);
    assert.deepEqual(read(pads), []);
    assert.deepEqual(read([pad(0), pad(1)]), []);
    assert.deepEqual(read(pads), ['right']);
  }
});

test('inverter o analógico e usar botões de cada controle gera um comando por toque', () => {
  const read = createGamepadReader();
  assert.deepEqual(read([pad(0, 1), null]), ['right']);
  assert.deepEqual(read([pad(0, -1), null]), ['left']);
  assert.deepEqual(read([pad(0, -1, [0]), pad(1, 0, [3])]), ['play', 'favorite']);
  assert.deepEqual(read([pad(0, -1, [0]), pad(1, 0, [3])]), []);
});

test('Enter e Espaço ativam o botão focado, e as demais teclas continuam valendo', () => {
  assert.equal(keyCommand('Enter', false, true), null);
  assert.equal(keyCommand(' ', false, true), null);
  assert.equal(keyCommand('Enter', false, false), 'play');
  assert.equal(keyCommand('Escape', false, true), 'back');
  assert.equal(keyCommand('F', false, false), 'favorite');
  assert.equal(keyCommand('Enter', true, false), null);
  assert.equal(keyCommand('ArrowRight', true, true), 'right');
});
