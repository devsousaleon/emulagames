import assert from 'node:assert/strict';
import { test } from 'node:test';
import { createGamepadReader, keyCommand } from '../src/presentation/renderer/integration/tvInput';

const pad = (index: number, axis = 0, pressed: number[] = [], vertical = 0) => ({
  index, axes: [axis, vertical], buttons: Array.from({ length: 17 }, (_, button) => ({ pressed: pressed.includes(button) })),
});

// Leitura com o relógio parado, em que nenhum comando se repete.
function reader() {
  const read = createGamepadReader();
  return (pads: Parameters<typeof read>[0]) => read(pads, 0);
}

test('segurar o analógico com outro controle parado move uma vez', () => {
  for (const order of [[0, 1], [1, 0]]) {
    const read = reader();
    const pads = order.map(index => pad(index, index === 0 ? 1 : 0));
    assert.deepEqual(read(pads), ['right']);
    assert.deepEqual(read(pads), []);
    assert.deepEqual(read([pad(0), pad(1)]), []);
    assert.deepEqual(read(pads), ['right']);
  }
});

test('inverter o analógico e usar botões de cada controle gera um comando por toque', () => {
  const read = reader();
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
  assert.equal(keyCommand('m', true, false), null);
});

test('segurar uma direção repete o comando e acelera, e os botões não se repetem', () => {
  const count = (pads: Parameters<ReturnType<typeof createGamepadReader>>[0], from: number, until: number, read = createGamepadReader()) => {
    let commands = 0;
    for (let now = 0; now < until; now += 10) {
      const amount = read(pads, now).length;
      if (now >= from) commands += amount;
    }
    return commands;
  };
  assert.equal(count([pad(0, 1)], 0, 400), 1);
  const slow = count([pad(0, 1)], 500, 1000);
  const fast = count([pad(0, 1)], 2000, 2500);
  assert.ok(slow >= 3 && fast >= slow * 2, slow + ' e ' + fast);
  assert.equal(count([pad(0, 0, [0, 1, 3, 4, 5, 9])], 0, 3000), 6);
});

test('o analógico inclinado segue somente o eixo dominante', () => {
  assert.deepEqual(reader()([pad(0, .7, [], .9)]), ['down']);
  assert.deepEqual(reader()([pad(0, -.9, [], .7)]), ['left']);
  assert.deepEqual(reader()([pad(0, .5, [], -.5)]), []);
});
