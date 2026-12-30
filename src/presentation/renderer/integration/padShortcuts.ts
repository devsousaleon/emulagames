import type { PadAction } from '../../../domain/session';

const select = 8;
// Games use these buttons too, so each combination has to be held, and any other button cancels it.
const combinations: { button: number; action: PadAction; time: number }[] = [
  { button: 5, action: 'save', time: 250 },
  { button: 4, action: 'load', time: 250 },
  { button: 9, action: 'quit', time: 1000 },
];

type Pad = { index: number; mapping: string; buttons: readonly { pressed: boolean }[] };
type Hold = { action: PadAction | null; since: number; done: boolean };

export function createShortcutReader() {
  const holds = new Map<number, Hold>();
  return (pads: readonly (Pad | null)[], now: number) => {
    const actions: PadAction[] = [];
    for (const pad of pads) {
      // Without the standard positions, the numbers belong to unknown buttons.
      if (pad?.mapping !== 'standard') continue;
      const pressed = pad.buttons.flatMap((button, index) => button.pressed ? [index] : []);
      const combination = pressed.length === 2 && pressed.includes(select) ? combinations.find(({ button }) => pressed.includes(button)) : undefined;
      const action = combination?.action ?? null;
      let hold = holds.get(pad.index);
      if (hold?.action !== action) holds.set(pad.index, hold = { action, since: now, done: false });
      if (combination && hold && !hold.done && now - hold.since >= combination.time) {
        hold.done = true;
        actions.push(combination.action);
      }
    }
    return actions;
  };
}
