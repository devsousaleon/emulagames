import { basename, dirname, extname, resolve } from 'node:path';
import type { LaunchPlan } from '../../../application/sessions/game-sessions';
import { systems } from '../../../domain/games';
import type { ConsoleId } from '../../../domain/games';
import { executables } from '../../../domain/settings';
import type { Settings } from '../../../domain/settings';
import type { LaunchMode } from '../../../domain/session';
import { isFile } from '../../filesystem/files';
import { gameId } from '../game-id';
import { scanGames } from './catalog';
import { discoverBios } from './ps2/bios';
import { preparePcsx2 } from './ps2/profile';
import { syncRpcs3Games } from './ps3/registration';
import { prepareZsnes } from './snes/profile';

export async function planConsoleLaunch(
  settings: Settings, data: string, id: ConsoleId, mode: LaunchMode, gamePath?: string, suppliedName?: string,
): Promise<LaunchPlan> {
  if (id !== 'ps2' && mode === 'bios') throw new Error('Este modo de inicialização está disponível apenas no PS2.');
  const original = settings[executables[id]];
  const emulator = systems[id].emulator;
  if (!(await isFile(original))) {
    throw new Error('Executável do ' + emulator + ' indisponível. Selecione-o em Configurações.');
  }
  if (mode === 'game' && (!gamePath || !(await isFile(gamePath)))) {
    throw new Error('O arquivo do jogo está indisponível. Atualize a biblioteca ou escolha outro arquivo.');
  }

  let installation = { executable: original, cwd: dirname(original) };
  let args: string[] = [];
  if (id === 'ps2') {
    const bios = await discoverBios(settings.ps2BiosDirectory);
    if (!bios.some(item => item.file === settings.ps2BiosFile)) {
      throw new Error('Selecione uma BIOS do PS2 em Configurações.');
    }
    installation = await preparePcsx2(data, settings, bios);
    if (mode === 'bios') args = ['-nofullscreen', '-bios'];
    else if (gamePath) args = ['-nofullscreen', '--', gamePath];
  } else if (id === 'ps3') {
    await syncRpcs3Games(data, original, await scanGames(settings, 'ps3'));
    if (gamePath) args = ['--no-gui', gamePath];
  } else {
    installation = await prepareZsnes(data, settings);
    if (gamePath) args = [resolve(gamePath)];
  }

  const label = suppliedName ?? (gamePath ? basename(gamePath, extname(gamePath)) :
    mode === 'bios' ? 'Menu da BIOS' : 'Interface do ' + emulator);
  return {
    platform: id, mode, label, application: emulator, installation, args,
    gameId: gamePath ? gameId(id, gamePath) : undefined,
  };
}
