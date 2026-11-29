import { constants } from 'node:fs';
import { copyFile, mkdir, readFile, readdir, rename, stat, utimes, writeFile } from 'node:fs/promises';
import { basename, dirname, join } from 'node:path';
import type { BiosOption, Settings } from '../../../../domain/settings';
import { gameDirectories } from '../directories';

async function copyNewer(source: string, destination: string) {
  const current = await stat(source);
  const previous = await stat(destination).catch(() => null);
  if (previous?.size === current.size && Math.abs(previous.mtimeMs - current.mtimeMs) < 10) return;
  await copyFile(source, destination);
  await utimes(destination, current.atime, current.mtime);
}

async function syncFolder(source: string, destination: string) {
  const entries = await readdir(source, { withFileTypes: true }).catch(error => {
    if (error.code === 'ENOENT') return [];
    throw error;
  });
  if (!entries.length) return;
  await mkdir(destination, { recursive: true });
  for (const entry of entries) {
    const from = join(source, entry.name);
    const to = join(destination, entry.name);
    if (entry.isDirectory()) await syncFolder(from, to);
    if (entry.isFile()) await copyNewer(from, to);
  }
}

function setSetting(ini: string, section: string, key: string, value: string) {
  const lines = ini.split(/\r?\n/);
  const start = lines.findIndex(line => line.trim() === '[' + section + ']');
  if (start === -1) return [...lines, '[' + section + ']', key + ' = ' + value, ''].join('\r\n');
  const next = lines.findIndex((line, index) => index > start && /^\[.*\]\s*$/.test(line));
  const end = next === -1 ? lines.length : next;
  const row = lines.findIndex((line, index) => index > start && index < end && line.split('=')[0].trim() === key);
  if (row === -1) lines.splice(start + 1, 0, key + ' = ' + value);
  else lines[row] = key + ' = ' + value;
  return lines.join('\r\n');
}

export async function preparePcsx2(data: string, settings: Settings, options: BiosOption[]) {
  const profile = join(data, 'pcsx2');
  const source = dirname(settings.ps2Executable);
  const executable = join(profile, basename(settings.ps2Executable));
  const biosFolder = join(profile, 'bios');
  const iniFolder = join(profile, 'inis');
  await Promise.all([mkdir(biosFolder, { recursive: true }), mkdir(iniFolder, { recursive: true })]);

  // PCSX2 2.3.455 selects its portable data directory from the executable location.
  const files = await readdir(source, { withFileTypes: true });
  for (const entry of files) {
    if (entry.isFile() && (/\.dll$/i.test(entry.name) || /^qt\.conf$/i.test(entry.name))) {
      await copyNewer(join(source, entry.name), join(profile, entry.name));
    }
  }
  await copyNewer(settings.ps2Executable, executable);
  for (const resource of ['QtPlugins', 'resources', 'translations', 'docs', 'utils']) {
    await syncFolder(join(source, resource), join(profile, resource));
  }
  await writeFile(join(profile, 'portable.ini'), '');

  const biosNames = new Set(options.map(option => option.file.toLowerCase()));
  const biosStems = new Set(options.map(option => option.file.replace(/\.[^.]+$/, '').toLowerCase()));
  const biosFiles = await readdir(settings.ps2BiosDirectory, { withFileTypes: true });
  for (const entry of biosFiles) {
    const file = entry.name.toLowerCase();
    const companion = /^(.+)\.(nvm|mec|erom|rom[12])$/.exec(file);
    const from = join(settings.ps2BiosDirectory, entry.name);
    const to = join(biosFolder, entry.name);
    if (!entry.isFile()) continue;
    if (biosNames.has(file) || /^rom[12]\.bin$/.test(file)) {
      await copyNewer(from, to);
    } else if (companion && biosStems.has(companion[1])) {
      await copyFile(from, to, constants.COPYFILE_EXCL).catch(error => {
        if (error.code !== 'EEXIST') throw error;
      });
    }
  }

  const iniPath = join(iniFolder, 'PCSX2.ini');
  let ini = await readFile(iniPath, 'utf8').catch(error => {
    if (error.code === 'ENOENT') return '';
    throw error;
  });
  const updates = [
    ['UI', 'SettingsVersion', '1'],
    ['UI', 'SetupWizardIncomplete', 'false'],
    ['UI', 'StartFullscreen', 'false'],
    ['UI', 'DoubleClickTogglesFullscreen', 'false'],
    ['UI', 'RenderToSeparateWindow', 'false'],
    ['UI', 'HideMainWindowWhenRunning', 'false'],
    ['AutoUpdater', 'CheckAtStartup', 'false'],
    ['Folders', 'Bios', 'bios'],
    ['Filenames', 'BIOS', settings.ps2BiosFile],
  ];
  for (const [section, key, value] of updates) ini = setSetting(ini, section, key, value);
  if (!/^\[GameList\][\t ]*\r?$/m.test(ini)) ini += '\r\n[GameList]\r\n';
  ini = ini.replace(/^\[GameList\][\t ]*\r?\n([\s\S]*?)(?=^\[|(?![\s\S]))/m, (_section, body: string) => {
    const retained = body.replace(/^[\t ]*(?:Paths|RecursivePaths)[\t ]*=.*(?:\r?\n|$)/gm, '');
    const paths = gameDirectories(settings, 'ps2').map(path => 'RecursivePaths = ' + path + '\r\n').join('');
    return '[GameList]\r\n' + paths + retained;
  });
  const temporary = iniPath + '.tmp';
  await writeFile(temporary, ini, 'utf8');
  await rename(temporary, iniPath);

  return { executable, cwd: profile };
}
