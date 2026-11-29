import { constants } from 'node:fs';
import { copyFile, mkdir } from 'node:fs/promises';
import { basename, dirname, join, resolve, sep } from 'node:path';
import type { Settings } from '../../../../domain/settings';
import { readOptional, writeAtomic } from '../../../filesystem/files';

function setZsnesValue(configuration: string, name: string, value: string) {
  const row = new RegExp('^' + name + '=.*$', 'm');
  const text = name + '=' + value;
  return row.test(configuration)
    ? configuration.replace(row, () => text)
    : configuration + '\r\n' + text + '\r\n';
}

function encodeZsnesPath(path: string) {
  const absolute = resolve(path);
  const value = absolute.endsWith(sep) ? absolute : absolute + sep;
  if (/[^\x20-\xff]|"/.test(value) || value.length >= 240) {
    throw new Error('O ZSNES requer um caminho de ROM curto e compatível com Windows ANSI.');
  }
  return '"' + value.replaceAll('\\', '\\\\') + '"';
}

export async function prepareZsnes(data: string, settings: Settings) {
  const source = dirname(settings.snesExecutable);
  const profile = join(data, 'zsnes');
  const executable = join(profile, basename(settings.snesExecutable));
  await mkdir(profile, { recursive: true });
  await copyFile(settings.snesExecutable, executable);
  for (const filename of ['zinput.cfg', 'zmovie.cfg', 'zfont.txt']) {
    await copyFile(join(source, filename), join(profile, filename), constants.COPYFILE_EXCL).catch(error => {
      if (error.code !== 'ENOENT' && error.code !== 'EEXIST') throw error;
    });
  }

  const config = join(profile, 'zsnesw.cfg');
  const stored = await readOptional(config, 'latin1');
  let current = stored;
  if (current === null) {
    current = await readOptional(join(source, 'zsnesw.cfg'), 'latin1') ?? '';
    current = setZsnesValue(current, 'cvidmode', '5');
    for (const field of ['SRAMPath', 'SnapPath', 'SPCPath']) current = setZsnesValue(current, field, '""');
  }
  const directory = settings.gameDirectories.snes[0];
  const value = encodeZsnesPath(directory ?? profile);
  const updated = setZsnesValue(current, 'ROMPath', value);
  if (stored !== updated) {
    await writeAtomic(config, updated, 'latin1');
  }
  return { executable, cwd: profile };
}
