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

// Returns the resource name and the file of each emulator that the portable executable includes.
export async function packEmulators(root, compiler) {
  const cache = join(root, '.emulators');
  const packer = join(root, 'src/native/emulator-pack/EmulatorPack.cs');
  await mkdir(cache, { recursive: true });
  const recipe = hash(JSON.stringify(pcsx2) + await readFile(packer, 'utf8')).slice(0, 12);
  const pack = join(cache, pcsx2.name + '-' + pcsx2.version + '-' + recipe + '.pack');
  const resource = { name: pcsx2.name + '-' + pcsx2.version + '.pack', file: pack };
  if (await exists(pack)) return [resource];

  const archive = join(cache, pcsx2.url.split('/').pop());
  await download(pcsx2, archive);
  const working = await mkdtemp(join(cache, 'pack-'));
  try {
    const program = join(working, 'program');
    await mkdir(program);
    const tar = join(windows, 'System32/tar.exe');
    execFileSync(tar, ['-xf', archive, '-C', program, ...pcsx2.exclude.flatMap(item => ['--exclude', item]), '--exclude', 'translations'], options);
    execFileSync(tar, ['-xf', archive, '-C', program, ...pcsx2.languages.map(file => 'translations/' + file)], options);
    for (const file of pcsx2.required) await stat(join(program, file));

    console.log('Compactando o PCSX2 ' + pcsx2.version + '. Isso ocorre uma vez por versão.');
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
    await rename(join(working, 'result'), pack);
  } finally {
    await rm(working, { recursive: true, force: true, maxRetries: 3 });
  }
  return [resource];
}
