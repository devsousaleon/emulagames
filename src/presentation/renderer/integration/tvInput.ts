export type TvCommand = 'left' | 'right' | 'up' | 'down' | 'previous' | 'next' | 'letter-previous' | 'letter-next'
  | 'play' | 'favorite' | 'back' | 'menu';

const keys: Record<string, TvCommand> = {
  ArrowLeft: 'left', ArrowRight: 'right', ArrowUp: 'up', ArrowDown: 'down',
  PageUp: 'previous', PageDown: 'next', q: 'previous', e: 'next', a: 'letter-previous', d: 'letter-next',
  Enter: 'play', ' ': 'play', f: 'favorite', m: 'menu', Escape: 'back', Backspace: 'back',
};

const repeatable = new Set<TvCommand>(['left', 'right', 'up', 'down', 'letter-previous', 'letter-next']);

export function keyCommand(key: string, repeat: boolean, onButton: boolean): TvCommand | null {
  // Enter and Space activate a focused button instead of starting the selected game.
  if (onButton && (key === 'Enter' || key === ' ')) return null;
  const command = keys[key.length === 1 ? key.toLowerCase() : key];
  if (!command || repeat && !repeatable.has(command)) return null;
  return command;
}

const buttons: [number, TvCommand][] = [
  [0, 'play'], [1, 'back'], [3, 'favorite'], [4, 'previous'], [5, 'next'], [6, 'letter-previous'], [7, 'letter-next'],
  [9, 'menu'], [12, 'up'], [13, 'down'], [14, 'left'], [15, 'right'],
];

const repeatDelay = 400;
const repeatInterval = 120;
const fastRepeatAfter = 1500;
const fastRepeatInterval = 50;

type Pad = { index: number; axes: readonly number[]; buttons: readonly { pressed: boolean }[] };
type Hold = { since: number; next: number };

function stickCommand(axes: readonly number[]): TvCommand | null {
  const x = axes[0] ?? 0;
  const y = axes[1] ?? 0;
  // Only the dominant axis counts, so a slightly tilted stick does not move in two directions.
  if (Math.max(Math.abs(x), Math.abs(y)) <= .6) return null;
  if (Math.abs(x) >= Math.abs(y)) return x > 0 ? 'right' : 'left';
  return y > 0 ? 'down' : 'up';
}

// Each controller keeps its own held state, so an idle one never releases the stick of another.
export function createGamepadReader() {
  let held = new Map<string, Hold>();
  return (pads: readonly (Pad | null)[], now: number) => {
    const current = new Map<string, Hold>();
    const commands: TvCommand[] = [];
    const press = (key: string, command: TvCommand) => {
      const hold = held.get(key);
      if (!hold) {
        current.set(key, { since: now, next: now + repeatDelay });
        commands.push(command);
      } else if (repeatable.has(command) && now >= hold.next) {
        const interval = now - hold.since >= fastRepeatAfter ? fastRepeatInterval : repeatInterval;
        current.set(key, { since: hold.since, next: now + interval });
        commands.push(command);
      } else current.set(key, hold);
    };
    for (const pad of pads) {
      if (!pad) continue;
      for (const [button, command] of buttons) {
        if (pad.buttons[button]?.pressed) press(pad.index + ':' + button, command);
      }
      const direction = stickCommand(pad.axes);
      if (direction) press(pad.index + ':stick-' + direction, direction);
    }
    held = current;
    return commands;
  };
}
