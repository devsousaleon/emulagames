import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdir, mkdtemp, readFile, rename, rm, stat, writeFile } from 'node:fs/promises';
import { join } from 'node:path';

// Changing anything here generates a new package. The hash comes from the official Release.
const pcsx2 = {
  name: 'pcsx2',
  version: '2.8.2',
  url: 'https://github.com/PCSX2/pcsx2/releases/download/v2.8.2/pcsx2-v2.8.2-windows-x64-Qt.7z',
  sha256: '7dfc829ca1994cc1045ac49f05e39b6cf968b72e6a374c40e05c2a2b4ac200b4',
  // EmulaGames replaces the updater, and the media libraries only record videos.
  exclude: ['updater.exe', 'utils', 'docs/GameIndex.pdf', 'avcodec-*.dll', 'avformat-*.dll', 'avutil-*.dll', 'swresample-*.dll', 'swscale-*.dll'],
  languages: ['pcsx2-qt_pt-BR.qm', 'qt_pt_BR.qm'],
  required: ['pcsx2-qt.exe', 'qt.conf', 'QtPlugins/platforms/qwindows.dll', 'resources/GameIndex.yaml', 'docs/GPL.html', 'docs/ThirdPartyLicenses.html'],
};

// ares is only used for the Super Nintendo, so the image filters and the data of the other systems stay out.
const ares = {
  name: 'ares',
  version: '148',
  url: 'https://github.com/ares-emulator/ares/releases/download/v148/ares-windows-x64.zip',
  sha256: 'fa97958e1d359e3fe254353f87b6508f2762a959d7eb264c69965ad002037298',
  folder: 'ares-v148',
  include: ['ares.exe', 'SDL3.dll', 'Database/Super Famicom.bml', 'Database/Super Famicom Boards.bml'],
  // The official package does not have the license, which must accompany the program.
  license: {
    file: 'LICENSE.txt',
    url: 'https://raw.githubusercontent.com/ares-emulator/ares/v148/LICENSE',
    sha256: 'a1053dec5f15ee7c851abf7716634344b9d5740b414bf5893802f9910fdc7a97',
  },
  required: ['ares.exe', 'SDL3.dll', 'Database/Super Famicom.bml', 'LICENSE.txt'],
};

const windows = process.env.SystemRoot ?? 'C:/Windows';
const options = { stdio: 'inherit', windowsHide: true };
const exists = file => stat(file).then(() => true, () => false);
const hash = data => createHash('sha256').update(data).digest('hex');

async function download({ url, sha256 }, file) {
  if (await exists(file) && hash(await readFile(file)) === sha256) return;
  console.log('Baixando ' + url);
  const response = await fetch(url);
  if (!response.ok) throw new Error('Não foi possível baixar o emulador: ' + response.status);
  const data = Buffer.from(await response.arrayBuffer());
  if (hash(data) !== sha256) throw new Error('O arquivo baixado não passou na verificação de integridade: ' + url);
  await writeFile(file, data);
}

async function extract(emulator, archive, program) {
  const tar = join(windows, 'System32/tar.exe');
  if (emulator.include) {
    const files = emulator.include.map(file => emulator.folder + '/' + file);
    execFileSync(tar, ['-xf', archive, '-C', program, '--strip-components', '1', ...files], options);
    await download(emulator.license, join(program, emulator.license.file));
    return;
  }
  execFileSync(tar, ['-xf', archive, '-C', program, ...emulator.exclude.flatMap(item => ['--exclude', item]), '--exclude', 'translations'], options);
  execFileSync(tar, ['-xf', archive, '-C', program, ...emulator.languages.map(file => 'translations/' + file)], options);
}

async function pack(emulator, cache, packer, compiler) {
  const recipe = hash(JSON.stringify(emulator) + await readFile(packer, 'utf8')).slice(0, 12);
  const file = join(cache, emulator.name + '-' + emulator.version + '-' + recipe + '.pack');
  const resource = { name: emulator.name + '-' + emulator.version + '.pack', file };
  if (await exists(file)) return resource;

  const archive = join(cache, emulator.url.split('/').pop());
  await download(emulator, archive);
  const working = await mkdtemp(join(cache, 'pack-'));
  try {
    const program = join(working, 'program');
    await mkdir(program);
    await extract(emulator, archive, program);
    for (const item of emulator.required) await stat(join(program, item));

    console.log('Compactando ' + emulator.name + ' ' + emulator.version + '. Isso ocorre uma vez por versão.');
    const zip = join(working, 'program.zip');
    execFileSync(join(windows, 'System32/WindowsPowerShell/v1.0/powershell.exe'), [
      '-NoProfile', '-NonInteractive', '-Command',
      // Files stored without compression let the packer compare them with each other.
      'Add-Type -AssemblyName System.IO.Compression.FileSystem; ' +
        "[IO.Compression.ZipFile]::CreateFromDirectory($env:EMULAGAMES_PROGRAM, $env:EMULAGAMES_ZIP, 'NoCompression', $false)",
    ], { ...options, env: { ...process.env, EMULAGAMES_PROGRAM: program, EMULAGAMES_ZIP: zip } });
    const tool = join(working, 'emulator-pack.exe');
    execFileSync(compiler, ['/nologo', '/optimize+', '/target:exe', '/platform:x64', '/out:' + tool, packer], options);
    execFileSync(tool, [zip, join(working, 'result')], options);
    await rename(join(working, 'result'), file);
  } finally {
    await rm(working, { recursive: true, force: true, maxRetries: 3 });
  }
  return resource;
}

// Returns the resource name and the file of each emulator that the portable executable includes.
export async function packEmulators(root, compiler) {
  const cache = join(root, '.emulators');
  const packer = join(root, 'src/native/emulator-pack/EmulatorPack.cs');
  await mkdir(cache, { recursive: true });
  const resources = [];
  for (const emulator of [pcsx2, ares]) resources.push(await pack(emulator, cache, packer, compiler));
  return resources;
}
