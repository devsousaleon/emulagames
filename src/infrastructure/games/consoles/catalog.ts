import { basename, extname, join, resolve, dirname } from 'node:path';
import { consoleIds } from '../../../domain/games';
import type { ConsoleId, Game } from '../../../domain/games';
import type { Settings } from '../../../domain/settings';
import { listing } from '../../filesystem/files';
import { gameId } from '../game-id';
import { gameDirectories } from './directories';
import { readAudioTrackFiles } from './ps2/cue-sheet';
import { findPs3Boot, ps3IsoMetadata } from './ps3/metadata';

export const extensions: Record<ConsoleId, string[]> = {
  ps2: ['iso', 'chd', 'cso', 'zso', 'gz', 'bin', 'img', 'mdf', 'elf', 'dump'],
  ps3: ['iso', 'bin', 'elf', 'self'],
  snes: ['sfc', 'smc', 'fig', 'swc', 'zip', 'gz', 'jma'],
};

function gameRecord(consoleId: ConsoleId, path: string, format: string, title?: string, nativeEntry?: Game['nativeEntry']): Game {
  return {
    id: gameId(consoleId, path),
    console: consoleId,
    path,
    format,
    name: title ?? basename(path, extname(path)),
    nativeEntry,
  };
}

export async function scanGames(settings: Settings, selected?: ConsoleId) {
  const games = new Map<string, Game>();
  await Promise.all((selected ? [selected] : consoleIds).map(async consoleId => {
    const seen = new Set<string>();
    const installed = resolve(dirname(settings.ps3Executable), 'dev_hdd0', 'game').toLowerCase();
    async function visit(directory: string) {
      const key = resolve(directory).toLowerCase();
      if (seen.has(key)) return;
      seen.add(key);
      const entries = await listing(directory);
      if (!entries.length) return;

      if (consoleId === 'ps3' && entries.some(entry => /^(PS3_GAME|USRDIR)$/i.test(entry.name))) {
        const game = await findPs3Boot(directory);
        if (game) {
          const nativeEntry = game.serial && !key.startsWith(installed + '\\')
            ? { serial: game.serial, path: directory } : undefined;
          const record = gameRecord(consoleId, game.executable, 'PS3_GAME', game.title ?? basename(directory), nativeEntry);
          games.set(record.id, record);
        }
        // Disc data and installed game files may contain unrelated executables.
        return;
      }
      // PCSX2 opens the image itself, so cue sheets only tell which files are audio tracks.
      const sheets = consoleId === 'ps2' ? entries.filter(entry => entry.isFile() && /\.cue$/i.test(entry.name)) : [];
      const audioTracks = new Set((await Promise.all(sheets.map(entry => readAudioTrackFiles(join(directory, entry.name)))))
        .flat().map(name => name.toLowerCase()));
      for (const entry of entries) {
        const path = join(directory, entry.name);
        if (entry.isDirectory() && !entry.name.startsWith('.') && !entry.name.startsWith('$')) {
          await visit(path);
        } else if (entry.isFile()) {
          const extension = extname(entry.name).slice(1).toLowerCase();
          const image = consoleId === 'ps3'
            ? extension === 'iso' || (['elf', 'self', 'bin'].includes(extension) && /^eboot\./i.test(entry.name))
            : extensions[consoleId].includes(extension) && !audioTracks.has(entry.name.toLowerCase());
          if (image) {
            const metadata = consoleId === 'ps3' && extension === 'iso' ? await ps3IsoMetadata(path) : {};
            const record = gameRecord(consoleId, path, extension.toUpperCase(), metadata.title,
              metadata.serial ? { serial: metadata.serial, path } : undefined);
            games.set(record.id, record);
          }
        }
      }
    }
    for (const root of gameDirectories(settings, consoleId)) {
      await visit(root);
    }
  }));
  return [...games.values()].sort((left, right) => left.name.localeCompare(right.name, 'pt-BR'));
}
