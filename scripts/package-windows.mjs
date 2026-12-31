import { execFileSync } from 'node:child_process';
import { cp, link, mkdir, mkdtemp, readFile, realpath, rename, rm, stat, writeFile } from 'node:fs/promises';
import { basename, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { packEmulators } from './emulators.mjs';

if (process.platform !== 'win32' || process.arch !== 'x64') {
  throw new Error('Use Node.js x64 no Windows para gerar o executável portátil.');
}

const root = await realpath(fileURLToPath(new URL('../', import.meta.url)));
const buildDirectory = join(root, 'build-app');
const releaseDirectory = join(root, 'dist');
const brand = join(root, 'src/presentation/renderer/assets/brand');
const application = join(buildDirectory, 'dotnet/bin/EmulaGames.Desktop/release');
const executable = 'EmulaGames.exe';
// The same file installs EmulaGames when it has this name.
const setup = 'EmulaGames-Setup.exe';
const windows = process.env.SystemRoot ?? 'C:/Windows';
const compiler = join(windows, 'Microsoft.NET/Framework64/v4.0.30319/csc.exe');

function createPortable(runtime, archive, launcher, emulators, version) {
  const powershell = join(windows, 'System32/WindowsPowerShell/v1.0/powershell.exe');
  execFileSync(powershell, [
    '-NoProfile', '-NonInteractive', '-Command',
    'Add-Type -AssemblyName System.IO.Compression.FileSystem; ' +
      '[IO.Compression.ZipFile]::CreateFromDirectory($env:EMULAGAMES_RUNTIME, $env:EMULAGAMES_ARCHIVE)',
  ], {
    env: { ...process.env, EMULAGAMES_RUNTIME: runtime, EMULAGAMES_ARCHIVE: archive },
    stdio: 'inherit',
    windowsHide: true,
  });

  execFileSync(compiler, [
    '/nologo', '/optimize+', '/target:winexe', '/platform:x64',
    '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll',
    '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
    '/win32icon:' + join(brand, 'controller.ico'),
    '/resource:' + join(brand, 'controller.ico') + ',EmulaGames.Icon',
    '/resource:' + join(brand, 'controller.png') + ',EmulaGames.Controller',
    '/resource:' + archive + ',EmulaGames.Runtime',
    ...emulators.map(({ name, file }) => '/resource:' + file + ',' + name), '/out:' + launcher,
    ...['PortableLauncher.cs', 'Installer.cs'].map(file => join(root, 'src/native/portable-launcher', file)), version,
  ], { stdio: 'inherit', windowsHide: true });
}

async function checkDirectory(path) {
  const resolved = await realpath(path).catch(error => {
    if (error.code === 'ENOENT') return null;
    throw error;
  });
  if (resolved && resolved !== path) {
    throw new Error('O diretório precisa estar dentro do projeto: ' + path);
  }
  return resolved;
}

await checkDirectory(buildDirectory);
await mkdir(buildDirectory, { recursive: true });
const working = await mkdtemp(join(buildDirectory, 'portable-'));
const runtime = join(working, 'runtime');
const prepared = join(working, 'publish');
const previous = join(working, 'previous');
let retainPrevious = false;

try {
  // Symbols and the controls for the other interface toolkit are not used by the application.
  await cp(application, runtime, {
    recursive: true,
    filter: file => !file.endsWith('.pdb') && !file.endsWith('.Wpf.dll') && basename(file) !== 'runtimes',
  });
  for (const file of [executable, 'window-bridge.exe', 'WebView2Loader.dll', 'ui/index.html', 'ui/app.js']) await stat(join(runtime, file));
  await mkdir(prepared);
  const versionFile = join(working, 'Version.cs');
  const { version } = JSON.parse(await readFile(join(root, 'package.json'), 'utf8'));
  await writeFile(versionFile, `[assembly: System.Reflection.AssemblyVersion("${version}")]\n[assembly: System.Reflection.AssemblyFileVersion("${version}")]\n`);
  createPortable(runtime, join(working, 'runtime.zip'), join(prepared, executable), await packEmulators(root, compiler), versionFile);
  await link(join(prepared, executable), join(prepared, setup));

  if (await checkDirectory(releaseDirectory)) {
    await rename(releaseDirectory, previous);
    retainPrevious = true;
  }
  try {
    await rename(prepared, releaseDirectory);
    retainPrevious = false;
  } catch (error) {
    if (retainPrevious) {
      await rename(previous, releaseDirectory);
      retainPrevious = false;
    }
    throw error;
  }
  console.log(join(releaseDirectory, setup));
  console.log(join(releaseDirectory, executable));
} finally {
  if (!retainPrevious && await checkDirectory(working)) {
    await rm(working, { recursive: true, force: true, maxRetries: 3 });
  }
}
