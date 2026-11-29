import { execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import { mkdir, mkdtemp, realpath, rename, rm, stat } from 'node:fs/promises';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { Arch, Platform, build } from 'electron-builder';

if (process.platform !== 'win32' || process.arch !== 'x64') {
  throw new Error('Use Node.js x64 no Windows para gerar o executável portátil.');
}

const require = createRequire(import.meta.url);
const root = await realpath(fileURLToPath(new URL('../', import.meta.url)));
const buildDirectory = join(root, 'build-app');
const releaseDirectory = join(root, 'dist');
const brand = join(root, 'src/presentation/renderer/assets/brand');
const { productName } = require('../package.json');
const executable = productName + '.exe';

function createPortable(runtime, archive, launcher) {
  const windows = process.env.SystemRoot ?? 'C:/Windows';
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

  const compiler = join(windows, 'Microsoft.NET/Framework64/v4.0.30319/csc.exe');
  execFileSync(compiler, [
    '/nologo', '/optimize+', '/target:winexe', '/platform:x64',
    '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll',
    '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
    '/win32icon:' + join(brand, 'controller.ico'),
    '/resource:' + join(brand, 'controller.ico') + ',EmulaGames.Icon',
    '/resource:' + join(brand, 'controller.png') + ',EmulaGames.Controller',
    '/resource:' + archive + ',EmulaGames.Runtime', '/out:' + launcher,
    join(root, 'src/infrastructure/windows/native/portable-launcher/PortableLauncher.cs'),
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
const packaged = join(working, 'packaged');
const prepared = join(working, 'publish');
const previous = join(working, 'previous');
let retainPrevious = false;

try {
  await build({
    projectDir: root,
    targets: Platform.WINDOWS.createTarget(['dir'], Arch.x64),
    publish: 'never',
    config: {
      appId: 'local.emulagames.desktop',
      directories: { output: packaged },
      npmRebuild: false,
      electronDist: dirname(require('electron')),
      files: ['build-app/desktop/**/*', '!build-app/desktop/window-bridge.exe'],
      extraResources: [{ from: 'build-app/desktop/window-bridge.exe', to: 'window-bridge.exe' }],
      win: { executableName: productName, icon: join(brand, 'controller.ico'), signExecutable: false },
    },
  });
  const runtime = join(packaged, 'win-unpacked');
  await stat(join(runtime, executable));
  await stat(join(runtime, 'resources', 'app.asar'));
  await stat(join(runtime, 'resources', 'window-bridge.exe'));
  await mkdir(prepared);
  createPortable(runtime, join(working, 'runtime.zip'), join(prepared, executable));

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
  console.log(join(releaseDirectory, executable));
} finally {
  if (!retainPrevious && await checkDirectory(working)) {
    await rm(working, { recursive: true, force: true, maxRetries: 3 });
  }
}
