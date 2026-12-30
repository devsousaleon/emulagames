import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { ControllerPort } from '../src/domain/controls';
import { controlButtons } from '../src/domain/controls';
import { assign, inputLabel, keyInput, onDevice, padInputs, physicalKeyInput, playStationModel, repeatedInputs, withoutDevice } from '../src/presentation/renderer/integration/controlInput';

const pad = (values: Record<number, number> = {}, axes = [0, 0, 0, 0], mapping = 'standard') => ({
  mapping, axes, buttons: Array.from({ length: 17 }, (_, button) => ({ value: values[button] ?? 0, pressed: (values[button] ?? 0) > 0 })),
});
const port = (bindings: Partial<ControllerPort['bindings']>): ControllerPort => ({
  connected: true, vibration: true, bindings: { ...Object.fromEntries(controlButtons.map(button => [button, []])), ...bindings } as ControllerPort['bindings'],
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
    ['A / ✕', 'Analógico esq. ↑ (controle 2)', 'Enter', 'Num 4', 'XInput-0/A', 'Select + Start']);
});

test('o PS3 usa um dispositivo por jogador', () => {
  const pad = { ...port({ Cross: ['SDL-0/FaceSouth'], PS: ['SDL-0/Back & SDL-0/Start', 'SDL-0/Guide'] }), device: 'SDL-0' };
  const keyboard = { ...port({ Cross: ['Keyboard/X'] }), device: 'Keyboard' };
  const second = onDevice(assign(pad, 'Cross', 'pad', 'SDL-3/FaceEast'), 'SDL-1', [pad, keyboard]);
  assert.deepEqual([second.device, second.bindings.Cross, second.bindings.PS], ['SDL-1', ['SDL-1/FaceEast'], ['SDL-1/Back & SDL-1/Start', 'SDL-1/Guide']]);
  assert.deepEqual(onDevice(second, 'Keyboard', [pad, keyboard]).bindings.Cross, ['Keyboard/X']);
  assert.deepEqual(onDevice(keyboard, 'SDL-2', [pad, keyboard]).bindings.Cross, ['SDL-2/FaceSouth']);
  assert.equal(inputLabel('SDL-0/Back & SDL-0/Start'), 'Select + Start');
});

test('o PS3 reconhece os controles de PlayStation', () => {
  assert.deepEqual(['DualSense Wireless Controller (STANDARD GAMEPAD Vendor: 054c Product: 0ce6)', 'Wireless Controller (Vendor: 054C Product: 09CC)', 'Xbox 360 Controller (XInput STANDARD GAMEPAD)'].map(playStationModel),
    ['DualSense', 'DualShock4', undefined]);
  const pad = { ...port({ Cross: ['SDL-0/FaceSouth'], PS: ['SDL-0/Back & SDL-0/Start'] }), device: 'SDL-0' };
  const sony = onDevice(pad, 'DualSense-0', [pad]);
  assert.deepEqual([sony.device, sony.bindings.Cross, sony.bindings.PS], ['DualSense-0', ['DualSense-0/FaceSouth'], ['DualSense-0/Back & DualSense-0/Start']]);
  assert.deepEqual(assign(sony, 'Cross', 'pad', 'SDL-1/FaceEast').bindings.Cross, ['DualSense-0/FaceEast']);
  assert.deepEqual(['DualSense-0/FaceSouth', 'DualShock4-1/Back & DualShock4-1/Start'].map(inputLabel), ['A / ✕', 'Select + Start']);
  assert.equal(withoutDevice('DualSense-0/Back & DualSense-0/Start'), withoutDevice('SDL-2/Back & SDL-2/Start'));
});

test('o Super Nintendo usa a posição da tecla', () => {
  assert.deepEqual(['KeyK', 'ShiftRight', 'F11', 'Escape'].map(code => physicalKeyInput({ code })), ['Keyboard/KeyK', 'Keyboard/ShiftRight', null, null]);
  assert.deepEqual(['KeyK', 'Digit7', 'ShiftRight', 'Numpad4', 'NumpadAdd', 'ArrowUp'].map(key => inputLabel('Keyboard/' + key)), ['K', '7', 'Shift direito', 'Num 4', 'Num +', '↑']);
  const mixed = { ...port({ A: ['SDL-0/FaceSouth'] }), device: 'Keyboard' };
  assert.deepEqual(assign(mixed, 'A', 'keyboard', 'Keyboard/KeyK').bindings.A, ['Keyboard/KeyK']);
});
