import { execFile } from 'node:child_process';
import { join } from 'node:path';
import { promisify } from 'node:util';

export async function shutdownComputer() {
  // A delay would make Windows force other programs to close, losing unsaved work.
  await promisify(execFile)(join(process.env.SystemRoot ?? 'C:\\Windows', 'System32', 'shutdown.exe'), ['/s', '/t', '0'], { windowsHide: true });
}
