import { dirname, join } from 'node:path';
import type { Settings } from '../../../domain/settings';
import { isFile } from '../../filesystem/files';

export async function detectInstallations(settings: Settings) {
  const [ps2, ps3, snes, ps3Firmware] = await Promise.all([
    isFile(settings.ps2Executable),
    isFile(settings.ps3Executable),
    isFile(settings.snesExecutable),
    isFile(join(dirname(settings.ps3Executable), 'dev_flash', 'vsh', 'module', 'vsh.self')),
  ]);
  return { installed: { ps2, ps3, snes }, ps3Firmware };
}
