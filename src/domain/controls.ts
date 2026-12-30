export const controlsConsoles = ['ps2', 'ps3', 'snes'] as const;
export type ControlsConsole = typeof controlsConsoles[number];

export const controlButtons = [
  'Up', 'Down', 'Left', 'Right', 'A', 'B', 'X', 'Y', 'L', 'R', 'Triangle', 'Circle', 'Cross', 'Square', 'L1', 'L2', 'L3', 'R1', 'R2', 'R3',
  'Select', 'Start', 'Analog', 'PS', 'LUp', 'LDown', 'LLeft', 'LRight', 'RUp', 'RDown', 'RLeft', 'RRight',
] as const;
export type ControlButton = typeof controlButtons[number];

export interface ControllerPort {
  connected: boolean;
  vibration: boolean;
  /** Inputs in the format of PCSX2, such as SDL-0/FaceSouth or Keyboard/K. ares uses the physical keys, such as Keyboard/KeyK. */
  bindings: Partial<Record<ControlButton, string[]>>;
  /** Present when each player uses a single device: SDL-0, Keyboard or a name known only by the emulator. */
  device?: string | null;
  /** Percentage of the movement of the sticks that is ignored. Absent when the emulator does not have it. */
  deadZone?: number | null;
  /** Percentage of the force that the game asks for. */
  vibrationStrength?: number;
}

export interface Controls {
  ports: ControllerPort[];
  /** One per player, or controller and keyboard when each player uses a single device. */
  defaults: ControllerPort[];
  /** The game has its own configuration instead of the general one. */
  own?: boolean;
}
