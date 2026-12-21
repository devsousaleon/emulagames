import { mkdir, readFile, rename, writeFile } from 'node:fs/promises';
import { basename, dirname, isAbsolute, join } from 'node:path';
import { platformIds } from '../../domain/games';
import { settingKeys } from '../../domain/settings';
import type { Settings } from '../../domain/settings';
import { isDisplayMode } from '../../domain/session';
import { legacyPs2Directories } from '../games/consoles/ps2/legacy-directories';
import { isWindowsExecutable } from '../games/pc/catalog';

type PreferencesPaths = { settingsFile: string; home: string; documents: string };

export function createSettingsStore({ settingsFile, home, documents }: PreferencesPaths) {
  async function load(): Promise<Settings> {
    const files = join(home, 'Desktop', 'Arquivos');
    const defaults: Settings = {
      ps2Executable: join(files, 'emulador ps2', 'PlayStation 2', 'pcsx2-qt.exe'),
      ps2BiosDirectory: join(files, 'emulador ps2', 'BIOS'),
      ps2BiosFile: 'scph39001.bin',
      ps3Executable: join(files, 'emulador ps3', 'rpcs3.exe'),
      snesExecutable: 'C:\\Games\\Super Nintendo\\Emulador\\zsnesw.exe',
      gameDirectories: {
        ps2: await legacyPs2Directories(documents),
        ps3: [],
        snes: [],
        pc: [],
      },
      pcExecutables: {},
      gameDisplayModes: {},
      favorites: [],
      playStats: {},
    };
    try {
      const saved = JSON.parse(await readFile(settingsFile, 'utf8'));
      for (const key of settingKeys) {
        if (typeof saved[key] === 'string' && isAbsolute(saved[key])) defaults[key] = saved[key];
      }
      if (typeof saved.ps2BiosFile === 'string' && basename(saved.ps2BiosFile) === saved.ps2BiosFile) {
        defaults.ps2BiosFile = saved.ps2BiosFile;
      }
      for (const id of platformIds) {
        const directories = saved.gameDirectories?.[id];
        if (Array.isArray(directories)) {
          const valid = directories.filter(path => typeof path === 'string' && isAbsolute(path));
          defaults.gameDirectories[id] = id === 'snes' ? valid.slice(0, 1) : valid;
        }
      }
      for (const [id, file] of Object.entries(saved.pcExecutables ?? {})) {
        if (/^[0-9a-f]{24}$/.test(id) && typeof file === 'string' && isAbsolute(file) && isWindowsExecutable(file)) {
          defaults.pcExecutables[id] = file;
        }
      }
      for (const [id, mode] of Object.entries(saved.gameDisplayModes ?? {})) {
        if (/^[0-9a-f]{24}$/.test(id) && isDisplayMode(mode)) defaults.gameDisplayModes[id] = mode;
      }
      if (Array.isArray(saved.favorites)) {
        defaults.favorites = [...new Set(saved.favorites.filter((id: unknown) => typeof id === 'string' && /^[0-9a-f]{24}$/.test(id)))] as string[];
      }
      for (const [id, record] of Object.entries(saved.playStats ?? {})) {
        const { lastPlayed, seconds } = (record ?? {}) as Record<string, unknown>;
        if (/^[0-9a-f]{24}$/.test(id) && Number.isFinite(lastPlayed) && Number.isFinite(seconds) && (seconds as number) >= 0) {
          defaults.playStats[id] = { lastPlayed: lastPlayed as number, seconds: Math.round(seconds as number) };
        }
      }
    } catch (error) {
      if ((error as NodeJS.ErrnoException).code !== 'ENOENT') {
        console.warn('Falha ao ler as preferências:', error instanceof Error ? error.message : String(error));
      }
    }
    return defaults;
  }

  async function save(settings: Settings) {
    await mkdir(dirname(settingsFile), { recursive: true });
    const temporary = settingsFile + '.tmp';
    await writeFile(temporary, JSON.stringify(settings, null, 2), 'utf8');
    await rename(temporary, settingsFile);
  }

  return { load, save };
}
