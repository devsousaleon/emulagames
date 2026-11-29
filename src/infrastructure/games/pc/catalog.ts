import { realpath } from 'node:fs/promises';
import { basename, dirname, extname, isAbsolute, join, relative, resolve, sep } from 'node:path';
import { consoleIds } from '../../../domain/games';
import type { PcGame } from '../../../domain/games';
import { executables } from '../../../domain/settings';
import type { Settings } from '../../../domain/settings';
import { isFile, listing } from '../../filesystem/files';
import { gameId } from '../game-id';

const utilityNames = /^(?:unins|eauninstall|setup(?:reg)?|settings|config(?:uration)?|3dsetup|dx(?:web)?setup|vcredist|easyinfo|ereg|crash(?:report|pad|handler)|unitycrash)|[_ -]uninst(?:all)?$|[_ -]code$/i;
const utilityFolder = /^(?:[_-]?redist|_commonredist|support|system|install(?:er)?s?|uninstall|3dsetup|directx|emulador(?:es)?|emulators?)$/i;

export const isWindowsExecutable = (file: string) => extname(file).toLowerCase() === '.exe';

export async function isPcExecutable(directory: string, file: string) {
  if (!isAbsolute(file) || !isWindowsExecutable(file) || !await isFile(file)) return false;
  try {
    const [canonicalFolder, canonicalFile] = await Promise.all([realpath(directory), realpath(file)]);
    const inside = relative(canonicalFolder, canonicalFile);
    return inside !== '' && inside !== '..' && !inside.startsWith('..' + sep) && !isAbsolute(inside);
  } catch {
    return false;
  }
}

export async function scanPcGames(settings: Settings) {
  const games: PcGame[] = [];
  const seen = new Set<string>();
  const emulators = new Set(consoleIds.map(id => resolve(settings[executables[id]]).toLowerCase()));

  async function visit(directory: string, explicit = false) {
    const key = directory.toLowerCase();
    if (seen.has(key)) return;
    seen.add(key);
    const entries = await listing(directory);
    const executablesHere = entries
      .filter(entry => entry.isFile() && isWindowsExecutable(entry.name))
      .map(entry => join(directory, entry.name))
      .filter(file => !emulators.has(file.toLowerCase()));
    const candidates = executablesHere.filter(file => !utilityNames.test(basename(file, extname(file))));
    const id = gameId('pc', directory);
    const chosen = settings.pcExecutables[id];
    const validChoice = chosen && await isPcExecutable(directory, chosen);
    if (candidates.length || validChoice || (explicit && executablesHere.length)) {
      games.push({
        id,
        console: 'pc',
        name: basename(directory) || directory,
        path: directory,
        executable: validChoice ? chosen : !chosen && candidates.length === 1 ? candidates[0] : null,
      });
      return;
    }
    for (const entry of entries) {
      if (entry.isDirectory() && !entry.name.startsWith('.') && !entry.name.startsWith('$') && !utilityFolder.test(entry.name)) {
        await visit(join(directory, entry.name));
      }
    }
  }

  // Read explicit game folders first so overlapping roots still produce one entry per folder.
  const roots = settings.gameDirectories.pc.map(directory => resolve(directory)).sort((a, b) => b.length - a.length);
  for (const directory of roots) await visit(directory, true);
  return games;
}

export async function resolvePcGame(game: PcGame) {
  const file = game.executable;
  if (!file || !await isPcExecutable(game.path, file)) {
    throw new Error('Selecione um executável disponível para ' + game.name + '.');
  }
  return { executable: file, cwd: dirname(file) };
}
