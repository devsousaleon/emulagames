import type { LibraryGame } from '../../../domain/games';
import type { Snapshot } from '../../../shared/desktop-api';

// Dados fictícios exibidos apenas na prévia Web aberta com ?demo, para revisar o layout sem os emuladores.
export function demoSnapshot(base: Snapshot): Snapshot {
  const games: LibraryGame[] = [
    ['ps2', 'Shadow of the Colossus', 'iso'], ['ps2', 'Okami', 'iso'], ['ps2', 'Ico', 'chd'], ['ps2', 'Kingdom Hearts', 'iso'],
    ['ps3', 'Demon’s Souls', 'pasta'], ['ps3', 'Journey', 'pkg'], ['ps3', 'Valkyria Chronicles', 'iso'],
    ['snes', 'Chrono Trigger', 'sfc'], ['snes', 'Super Metroid', 'sfc'], ['snes', 'EarthBound', 'sfc'], ['snes', 'Secret of Mana', 'sfc'],
  ].map(([console, name, format], index) => ({
    id: index.toString(16).padStart(24, '0'), console: console as 'ps2', name, format, path: 'D:\\Jogos\\' + name,
  }));
  games.push(
    { id: 'a'.repeat(24), console: 'pc', name: 'Hollow Knight', path: 'D:\\Jogos\\PC\\Hollow Knight', executable: 'D:\\Jogos\\PC\\Hollow Knight\\hollow_knight.exe' },
    { id: 'b'.repeat(24), console: 'pc', name: 'Celeste', path: 'D:\\Jogos\\PC\\Celeste', executable: null },
  );
  const hour = 60 * 60 * 1000;
  const now = Date.now();
  return {
    ...base,
    games: games.sort((left, right) => left.name.localeCompare(right.name, 'pt-BR')),
    installed: { ps2: true, ps3: true, snes: true },
    bundled: { ps2: '2.8.2', snes: '148-1', ps3: '0.0.44-20806-43cc2751' },
    ps3Firmware: true,
    ps3Folder: 'C:\\Emuladores\\RPCS3',
    version: '0.4.0',
    portable: true,
    update: { phase: 'ready', version: '0.5.0' },
    settings: {
      ...base.settings,
      ps2Executable: 'C:\\Emuladores\\PCSX2\\pcsx2-qt.exe', ps3Executable: 'C:\\Emuladores\\RPCS3\\rpcs3.exe',
      ps2BiosDirectory: 'C:\\Emuladores\\PCSX2\\bios',
      gameDirectories: { ps2: ['D:\\Jogos\\PS2'], ps3: ['D:\\Jogos\\PS3'], snes: ['D:\\Jogos\\SNES'], pc: ['D:\\Jogos\\PC'] },
      favorites: ['0'.repeat(24), (7).toString(16).padStart(24, '0')],
      playStats: {
        ['0'.repeat(24)]: { lastPlayed: now - 20 * hour, seconds: 45600 },
        [(4).toString(16).padStart(24, '0')]: { lastPlayed: now - 70 * hour, seconds: 9000 },
        [(7).toString(16).padStart(24, '0')]: { lastPlayed: now - 8 * 24 * hour, seconds: 30000 },
        ['a'.repeat(24)]: { lastPlayed: now - 9 * 24 * hour, seconds: 4000 },
        [(1).toString(16).padStart(24, '0')]: { lastPlayed: now - 15 * 24 * hour, seconds: 7200 },
      },
    },
  };
}
