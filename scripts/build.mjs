import { execFileSync } from 'node:child_process';
import { copyFile, mkdir, stat } from 'node:fs/promises';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { build, context } from 'esbuild';

const root = fileURLToPath(new URL('../', import.meta.url));
const web = process.argv.includes('--web');
const output = join(root, web ? 'dist-web' : 'build-app/desktop');
const renderer = 'src/presentation/renderer';
const brand = join(root, renderer, 'assets/brand');
const gameWindow = join(root, 'src/native/game-window');

await mkdir(output, { recursive: true });
await Promise.all([
  copyFile(join(root, renderer, 'index.html'), join(output, 'index.html')),
  copyFile(join(brand, 'controller.png'), join(output, 'controller.png')),
]);

const frontend = {
  absWorkingDir: root,
  entryPoints: { app: renderer + '/main.tsx' },
  bundle: true,
  outdir: output,
  jsx: 'automatic',
  target: 'chrome130',
  define: { 'process.env.NODE_ENV': '"production"' },
};

if (web) {
  const server = await context(frontend);
  const { hosts, port } = await server.serve({
    host: '127.0.0.1',
    port: 4173,
    servedir: output,
  });
  console.log('Interface Web em http://' + hosts[0] + ':' + port);
} else {
  if (process.platform !== 'win32') {
    throw new Error('A versão desktop requer Windows. Use npm run web para visualizar a interface.');
  }

  const framework = process.arch === 'ia32' ? 'Framework' : 'Framework64';
  const compiler = join(process.env.SystemRoot ?? 'C:/Windows', 'Microsoft.NET', framework, 'v4.0.30319', 'csc.exe');
  await stat(compiler);
  await build(frontend);
  execFileSync(compiler, [
    '/nologo', '/optimize+', '/target:exe', '/platform:anycpu',
    '/out:' + join(output, 'window-bridge.exe'), join(gameWindow, 'WindowBridge.cs'),
    join(gameWindow, 'WindowProjection.cs'), join(gameWindow, 'ProcessTree.cs'), join(gameWindow, 'KeyPress.cs'),
  ], { stdio: 'inherit', windowsHide: true });
  // The project copies the interface and the bridge above to its own output.
  execFileSync('dotnet', ['build', join(root, 'src/desktop'), '-c', 'Release', '--nologo', '-v', 'quiet'], { stdio: 'inherit', windowsHide: true });
}
