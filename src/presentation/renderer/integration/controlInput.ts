import type { ControlButton, ControllerPort } from '../../../domain/controls';
import { controlButtons } from '../../../domain/controls';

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
  ArrowUp: '↑', ArrowDown: '↓', ArrowLeft: '←', ArrowRight: '→', Quote: '\'', Backquote: '`', Multiply: '*', Add: '+', Subtract: '-', Divide: '/', Decimal: ',',
  ShiftLeft: 'Shift esquerdo', ShiftRight: 'Shift direito', ControlLeft: 'Ctrl esquerdo', ControlRight: 'Ctrl direito', AltLeft: 'Alt', AltRight: 'Alt Gr',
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

// ares reads the position of the key, whatever is written on it.
export const physicalKeyInput = (event: { code: string }): string | null =>
  !event.code || /^(Escape|F11|Meta.*|Unidentified)$/.test(event.code) ? null : 'Keyboard/' + event.code;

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

export function inputLabel(input: string): string {
  if (input.includes(' & ')) return input.split(' & ').map(inputLabel).join(' + ');
  const [, device, number, name] = /^(SDL|DualSense|DualShock4|Keyboard)(?:-(\d+))?\/([^&]+)$/.exec(input) ?? [];
  // Other devices can only be chosen in the emulator, so their inputs appear as they are.
  if (!name) return input.replace(/^Other\//, '');
  if (device === 'Keyboard') {
    const key = name.replace(/^(?:Numpad(?=.)|(?:Key|Digit)(?=.$))/, '');
    return (name.startsWith('Numpad') ? 'Num ' : '') + (keyLabels[key] ?? key);
  }
  const label = padLabels[name];
  return label ? label + (number === '0' || device !== 'SDL' ? '' : ' (controle ' + (Number(number) + 1) + ')') : input;
}

// The keyboard and the controller are changed separately, so assigning one keeps the other.
export function assign(port: ControllerPort, button: ControlButton, kind: InputKind, input: string | null): ControllerPort {
  const others = port.device ? [] : (port.bindings[button] ?? []).filter(item => inputKind(item) !== kind);
  // Any controller can be used to choose the button of the one that belongs to the player.
  if (input && kind === 'pad' && port.device) input = input.replace(padDevice, port.device);
  const inputs = !input ? others : kind === 'pad' ? [input, ...others] : [...others, input];
  return { ...port, bindings: { ...port.bindings, [button]: inputs } };
}

// RPCS3 supports the PlayStation controllers by their model. The others follow the format of the Xbox controller.
const padDevice = /\b(?:SDL|DualSense|DualShock4)-\d+/g;
const isPad = (device: string) => device.search(padDevice) === 0;

/** The name of the button without the controller, because any one shows which button is which. */
export const withoutDevice = (input: string) => input.replace(padDevice, '');

const playStationModels: Record<string, 'DualSense' | 'DualShock4'> = { '0ce6': 'DualSense', '0df2': 'DualSense', '05c4': 'DualShock4', '09cc': 'DualShock4', '0ba0': 'DualShock4' };

/** The browser tells the manufacturer and the model in the name, such as "Vendor: 054c Product: 0ce6". */
export const playStationModel = (id: string) => playStationModels[/vendor: 054c product: ([0-9a-f]{4})/i.exec(id)?.[1]?.toLowerCase() ?? ''];

/** Changing between controllers keeps the buttons. A different kind of device starts with its default ones. */
export function onDevice(port: ControllerPort, device: string, defaults: ControllerPort[]): ControllerPort {
  const source = port.device && isPad(port.device) && isPad(device) ? port : defaults.find(item => isPad(item.device ?? '') === isPad(device)) ?? port;
  const bindings = Object.fromEntries(Object.entries(source.bindings).map(([button, inputs]) => [button, inputs.map(input => input.replace(padDevice, device))]));
  return { ...port, device, bindings };
}

export function repeatedInputs(port: ControllerPort) {
  const inputs = controlButtons.flatMap(button => port.bindings[button] ?? []);
  return new Set(inputs.filter((input, index) => inputs.indexOf(input) !== index));
}
