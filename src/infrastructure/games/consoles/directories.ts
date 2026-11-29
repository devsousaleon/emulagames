import { dirname, join } from 'node:path';
import type { ConsoleId } from '../../../domain/games';
import { executables } from '../../../domain/settings';
import type { Settings } from '../../../domain/settings';

export function gameDirectories(settings: Settings, consoleId: ConsoleId) {
  const configured = settings.gameDirectories[consoleId];
  const directory = dirname(settings[executables[consoleId]]);
  if (consoleId === 'snes') return configured;
  if (consoleId === 'ps2') {
    return configured.length ? configured : [join(directory, 'games'), join(dirname(directory), 'jogos')];
  }
  const installed = join(directory, 'dev_hdd0', 'game');
  return configured.length ? [...configured, installed] :
    [join(directory, 'jogos'), join(directory, 'games'), installed];
}
