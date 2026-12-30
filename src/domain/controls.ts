export const ps2Buttons = [
  'Up', 'Down', 'Left', 'Right', 'Triangle', 'Circle', 'Cross', 'Square', 'L1', 'L2', 'L3', 'R1', 'R2', 'R3',
  'Select', 'Start', 'Analog', 'LUp', 'LDown', 'LLeft', 'LRight', 'RUp', 'RDown', 'RLeft', 'RRight',
] as const;
export type Ps2Button = typeof ps2Buttons[number];

export interface ControllerPort {
  connected: boolean;
  vibration: boolean;
  /** Inputs in the format of PCSX2, such as SDL-0/FaceSouth or Keyboard/K. */
  bindings: Record<Ps2Button, string[]>;
}

export interface Ps2Controls {
  ports: ControllerPort[];
  defaults: ControllerPort[];
}
