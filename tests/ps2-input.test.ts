import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { ControllerPort } from '../src/domain/controls';
import { ps2Buttons } from '../src/domain/controls';
import { assign, inputLabel, keyInput, padInputs, repeatedInputs } from '../src/presentation/renderer/integration/ps2Input';

const pad = (values: Record<number, number> = {}, axes = [0, 0, 0, 0], mapping = 'standard') => ({
  mapping, axes, buttons: Array.from({ length: 17 }, (_, button) => ({ value: values[button] ?? 0, pressed: (values[button] ?? 0) > 0 })),
});
const port = (bindings: Partial<ControllerPort['bindings']>): ControllerPort => ({
  connected: true, vibration: true, bindings: { ...Object.fromEntries(ps2Buttons.map(button => [button, []])), ...bindings } as ControllerPort['bindings'],
});

test('botões, gatilhos e analógicos usam os nomes do PCSX2', () => {
  assert.deepEqual(padInputs([pad({ 0: 1, 9: 1, 16: 1 })]), ['SDL-0/FaceSouth', 'SDL-0/Start', 'SDL-0/Guide']);
  assert.deepEqual(padInputs([pad({ 6: .2, 7: .8 })]), ['SDL-0/+RightTrigger']);
  assert.deepEqual(padInputs([pad({}, [-1, .3, 0, 1])]), ['SDL-0/-LeftX', 'SDL-0/+RightY']);
});

test('os controles são contados na ordem em que estão conectados', () => {
  assert.deepEqual(padInputs([null, pad(), null, pad({ 1: 1 })]), ['SDL-1/FaceEast']);
  assert.deepEqual(padInputs([pad({ 0: 1 }, [1, 0, 0, 0], '')]), []);
});

test('teclas usam os nomes do PCSX2, inclusive no teclado numérico', () => {
  const name = (key: string, code = '') => keyInput({ key, code });
  assert.deepEqual(['k', 'K', '7', 'Enter', ' ', 'ArrowUp', ';', 'ç', 'F12'].map(key => name(key)),
    ['Keyboard/K', 'Keyboard/K', 'Keyboard/7', 'Keyboard/Return', 'Keyboard/Space', 'Keyboard/Up', 'Keyboard/Semicolon', 'Keyboard/Ccedilla', 'Keyboard/F12']);
  assert.deepEqual([name('4', 'Numpad4'), name('ArrowLeft', 'Numpad4'), name('Enter', 'NumpadEnter'), name('+', 'NumpadAdd')],
    ['Keyboard/Numpad4', 'Keyboard/Left', 'Keyboard/NumpadEnter', 'Keyboard/NumpadPlus']);
  assert.deepEqual(['F11', 'Escape', 'Meta', 'Dead'].map(key => name(key)), [null, null, null, null]);
});

test('trocar o controle preserva o teclado', () => {
  const current = port({ Cross: ['SDL-0/FaceSouth', 'Keyboard/K'] });
  assert.deepEqual(assign(current, 'Cross', 'pad', 'SDL-0/FaceEast').bindings.Cross, ['SDL-0/FaceEast', 'Keyboard/K']);
  assert.deepEqual(assign(current, 'Cross', 'keyboard', null).bindings.Cross, ['SDL-0/FaceSouth']);
  assert.deepEqual([...repeatedInputs(port({ Cross: ['Keyboard/K'], Circle: ['Keyboard/K', 'Keyboard/L'] }))], ['Keyboard/K']);
});

test('comandos desconhecidos aparecem como estão no PCSX2', () => {
  assert.deepEqual(['SDL-0/FaceSouth', 'SDL-1/-LeftY', 'Keyboard/Return', 'Keyboard/Numpad4', 'XInput-0/A', 'SDL-0/Back & SDL-0/Start'].map(inputLabel),
    ['A / ✕', 'Analógico esq. ↑ (controle 2)', 'Enter', 'Num 4', 'XInput-0/A', 'SDL-0/Back & SDL-0/Start']);
});
