import { mkdtemp, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import type { TestContext } from 'node:test';
import type { Settings } from '../src/domain/settings';
import type { Snapshot } from '../src/shared/desktop-api';

export const id = (letter: string) => letter.repeat(24);

export function makeState(): Snapshot {
  const settings: Settings = {
    startMode: 'desktop', ps2Executable: '', ps2BiosDirectory: '', ps2BiosFile: '', ps3Executable: '', snesExecutable: '',
    gameDirectories: { ps2: [], ps3: [], snes: [], pc: [] },
    pcExecutables: {}, gameDisplayModes: {}, favorites: [], playStats: {},
  };
  return {
    settings, bios: [], games: [], installed: { ps2: false, ps3: false, snes: false },
    ps3Firmware: false, session: null, notice: '', version: '0.2.0', update: { phase: 'idle' }, updateTokenSaved: false,
  };
}

export async function temporaryDirectory(context: TestContext) {
  const directory = await mkdtemp(join(tmpdir(), 'emulagames-test-'));
  context.after(() => rm(directory, { recursive: true, force: true, maxRetries: 3 }));
  return directory;
}
