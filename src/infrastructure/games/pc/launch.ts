import { basename } from 'node:path';
import type { LaunchPlan } from '../../../application/sessions/game-sessions';
import type { PcGame } from '../../../domain/games';
import { resolvePcGame } from './catalog';

export async function planPcLaunch(game: PcGame): Promise<LaunchPlan> {
  const installation = await resolvePcGame(game);
  return {
    platform: 'pc', mode: 'game', label: game.name, application: game.name,
    installation, args: [], gameId: game.id,
    directWindow: basename(installation.executable).toLowerCase() === 'pes2020.exe',
  };
}
