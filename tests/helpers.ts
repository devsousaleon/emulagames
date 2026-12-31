import { defaultHotkeys, noChoices } from '../src/domain/settings';
import type { Settings } from '../src/domain/settings';
import type { Snapshot } from '../src/shared/desktop-api';

export const id = (letter: string) => letter.repeat(24);

export function makeState(): Snapshot {
  const settings: Settings = {
    startMode: 'desktop', ps2Executable: '', ps2External: false, ps2BiosDirectory: '', ps2BiosFile: '', ps3Executable: '', ps3External: false,
    gameDirectories: { ps2: [], ps3: [], snes: [], pc: [] },
    pcExecutables: {}, gameDisplayModes: {}, general: noChoices, consoleGeneral: {}, gameGeneral: {}, hotkeys: defaultHotkeys, favorites: [], playStats: {},
  };
  return {
    settings, bios: [], games: [], installed: { ps2: false, ps3: false, snes: false }, bundled: {},
    ps3Firmware: false, ps3Folder: '', session: null, notice: '', version: '0.2.0', portable: false, update: { phase: 'idle' }, updateTokenSaved: false,
  };
}
