import type { ControllerPort, Ps2Button } from '../../../domain/controls';
import { ps2Buttons } from '../../../domain/controls';

export type InputKind = 'pad' | 'keyboard';

type Pad = { mapping: string; axes: readonly number[]; buttons: readonly { pressed: boolean; value: number }[] };

const padButtons = [
  'FaceSouth', 'FaceEast', 'FaceWest', 'FaceNorth', 'LeftShoulder', 'RightShoulder', '+LeftTrigger', '+RightTrigger',
  'Back', 'Start', 'LeftStick', 'RightStick', 'DPadUp', 'DPadDown', 'DPadLeft', 'DPadRight', 'Guide',
];
const padAxes = ['LeftX', 'LeftY', 'RightX', 'RightY'];

const padLabels: Record<string, string> = {
  FaceSouth: 'A / ✕', FaceEast: 'B / ○', FaceWest: 'X / □', FaceNorth: 'Y / △', LeftShoulder: 'LB / L1', RightShoulder: 'RB / R1',
  '+LeftTrigger': 'LT / L2', '+RightTrigger': 'RT / R2', Back: 'Select', Start: 'Start', Guide: 'Botão central',
  LeftStick: 'Apertar analógico esquerdo', RightStick: 'Apertar analógico direito',
  DPadUp: 'Direcional ↑', DPadDown: 'Direcional ↓', DPadLeft: 'Direcional ←', DPadRight: 'Direcional →',
  '-LeftY': 'Analógico esq. ↑', '+LeftY': 'Analógico esq. ↓', '-LeftX': 'Analógico esq. ←', '+LeftX': 'Analógico esq. →',
  '-RightY': 'Analógico dir. ↑', '+RightY': 'Analógico dir. ↓', '-RightX': 'Analógico dir. ←', '+RightX': 'Analógico dir. →',
};

// PCSX2 names the keys after Qt.
const keys: Record<string, string> = {
  ArrowUp: 'Up', ArrowDown: 'Down', ArrowLeft: 'Left', ArrowRight: 'Right', Enter: 'Return', ' ': 'Space', Backspace: 'Backspace', Tab: 'Tab',
  Shift: 'Shift', Control: 'Control', Alt: 'Alt', Home: 'Home', End: 'End', PageUp: 'PageUp', PageDown: 'PageDown', Insert: 'Insert', Delete: 'Delete',
  ',': 'Comma', '.': 'Period', ';': 'Semicolon', '/': 'Slash', '\\': 'Backslash', '-': 'Minus', '=': 'Equal', '[': 'BracketLeft', ']': 'BracketRight',
  '\'': 'Apostrophe', '`': 'QuoteLeft', '+': 'Plus', '*': 'Asterisk', 'ç': 'Ccedilla',
};
const keyLabels: Record<string, string> = {
  Up: '↑', Down: '↓', Left: '←', Right: '→', Return: 'Enter', Space: 'Espaço', Control: 'Ctrl', Ccedilla: 'Ç',
  Comma: ',', Period: '.', Semicolon: ';', Slash: '/', Backslash: '\\', Minus: '-', Equal: '=', BracketLeft: '[', BracketRight: ']',
  Apostrophe: '\'', QuoteLeft: '`', Plus: '+', Asterisk: '*',
};

export function keyInput(event: { key: string; code: string }): string | null {
  const key = event.key.length === 1 ? event.key.toLowerCase() : event.key;
  // EmulaGames uses F11 to leave the fullscreen.
  const name = /^[a-z0-9]$/.test(key) ? key.toUpperCase() : /^F([1-9]|1[02])$/.test(key) ? key : keys[key];
  if (!name) return null;
  if (!event.code.startsWith('Numpad')) return 'Keyboard/' + name;
  if (key === 'Enter') return 'Keyboard/NumpadEnter';
  // With Num Lock off, these keys work as the arrows and the others.
  return 'Keyboard/' + (key.length === 1 ? 'Numpad' : '') + name;
}

// Only the standard layout tells which button is which.
export const isSupported = (pad: Pick<Pad, 'mapping'>) => pad.mapping === 'standard';

export function padInputs(pads: readonly (Pad | null)[]): string[] {
  return pads.filter(pad => !!pad).flatMap((pad, index) => {
    if (!isSupported(pad)) return [];
    const device = 'SDL-' + index + '/';
    return [
      ...padButtons.filter((_name, button) => (pad.buttons[button]?.value ?? 0) > .5 || pad.buttons[button]?.pressed && !/Trigger/.test(padButtons[button]!)),
      ...padAxes.flatMap((name, axis) => Math.abs(pad.axes[axis] ?? 0) > .6 ? [(pad.axes[axis]! < 0 ? '-' : '+') + name] : []),
    ].map(name => device + name);
  });
}

export const inputKind = (input: string): InputKind => input.startsWith('Keyboard/') ? 'keyboard' : 'pad';

export function inputLabel(input: string) {
  const [, device, number, name] = /^(SDL|Keyboard)(?:-(\d+))?\/([^&]+)$/.exec(input) ?? [];
  // Combinations and other devices can only be made in PCSX2, so they appear as they are.
  if (!name) return input;
  if (device === 'Keyboard') {
    const key = name.replace(/^Numpad(?=.)/, '');
    return (key === name ? '' : 'Num ') + (keyLabels[key] ?? key);
  }
  const label = padLabels[name];
  return label ? label + (number === '0' ? '' : ' (controle ' + (Number(number) + 1) + ')') : input;
}

// The keyboard and the controller are changed separately, so assigning one keeps the other.
export function assign(port: ControllerPort, button: Ps2Button, kind: InputKind, input: string | null): ControllerPort {
  const others = port.bindings[button].filter(item => inputKind(item) !== kind);
  const inputs = !input ? others : kind === 'pad' ? [input, ...others] : [...others, input];
  return { ...port, bindings: { ...port.bindings, [button]: inputs } };
}

export function repeatedInputs(port: ControllerPort) {
  const inputs = ps2Buttons.flatMap(button => port.bindings[button]);
  return new Set(inputs.filter((input, index) => inputs.indexOf(input) !== index));
}
