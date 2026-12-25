import { spawnSync } from 'node:child_process';
import { mkdir, readdir, rm } from 'node:fs/promises';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { build } from 'esbuild';

const root = fileURLToPath(new URL('../', import.meta.url));
const output = join(root, 'build-app/tests');
const tests = (await readdir(join(root, 'tests'))).filter(file => file.endsWith('.test.ts'));

await rm(output, { recursive: true, force: true });
await mkdir(output, { recursive: true });
await build({
  absWorkingDir: root,
  entryPoints: tests.map(file => 'tests/' + file),
  bundle: true,
  platform: 'node',
  format: 'cjs',
  target: 'node24',
  sourcemap: 'inline',
  alias: { electron: './tests/electron-stub.ts' },
  outExtension: { '.js': '.cjs' },
  outdir: output,
});
const { status } = spawnSync(process.execPath, [
  '--enable-source-maps', '--test', ...tests.map(file => join(output, file.replace(/\.ts$/, '.cjs'))),
], { stdio: 'inherit' });
process.exitCode = status ?? 1;
