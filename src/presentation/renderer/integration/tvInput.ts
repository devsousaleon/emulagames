export type TvCommand = 'left' | 'right' | 'previous' | 'next' | 'play' | 'favorite' | 'back';

const keys: Record<string, TvCommand> = {
  ArrowLeft: 'left', ArrowRight: 'right', PageUp: 'previous', PageDown: 'next', q: 'previous', e: 'next',
  Enter: 'play', ' ': 'play', f: 'favorite', Escape: 'back', Backspace: 'back',
};

export function keyCommand(key: string, repeat: boolean, onButton: boolean): TvCommand | null {
  // Enter and Space activate a focused button instead of starting the selected game.
  if (onButton && (key === 'Enter' || key === ' ')) return null;
  const command = keys[key.length === 1 ? key.toLowerCase() : key];
  if (!command || repeat && (command === 'play' || command === 'back' || command === 'favorite')) return null;
  return command;
}

const buttons: [number, TvCommand][] = [
  [0, 'play'], [1, 'back'], [3, 'favorite'], [4, 'previous'], [5, 'next'], [14, 'left'], [15, 'right'],
];

type Pad = { index: number; axes: readonly number[]; buttons: readonly { pressed: boolean }[] };

// Each controller keeps its own held state, so an idle one never releases the stick of another.
export function createGamepadReader() {
  let held = new Set<string>();
  return (pads: readonly (Pad | null)[]) => {
    const current = new Set<string>();
    const commands: TvCommand[] = [];
    const press = (key: string, command: TvCommand) => {
      current.add(key);
      if (!held.has(key)) commands.push(command);
    };
    for (const pad of pads) {
      if (!pad) continue;
      for (const [button, command] of buttons) {
        if (pad.buttons[button]?.pressed) press(pad.index + ':' + button, command);
      }
      const axis = pad.axes[0] ?? 0;
      if (axis > .6) press(pad.index + ':axis-right', 'right');
      else if (axis < -.6) press(pad.index + ':axis-left', 'left');
    }
    held = current;
    return commands;
  };
}
