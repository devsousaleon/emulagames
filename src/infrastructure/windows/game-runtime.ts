import { spawn } from 'node:child_process';
import { createInterface } from 'node:readline';
import type { GameRuntime } from '../../application/sessions/game-sessions';

export function createWindowsGameRuntime(bridgeExecutable: string, getWindowHandle: () => Buffer): GameRuntime {
  return {
    start(plan, events) {
      const child = spawn(plan.installation.executable, plan.args, {
        cwd: plan.installation.cwd, stdio: 'ignore', detached: plan.platform === 'pc',
      });
      child.once('error', (error: NodeJS.ErrnoException) => events.failed(error.message, error.code));
      child.once('exit', events.exited);
      child.once('spawn', () => {
        if (plan.platform === 'pc') child.unref();
        if (child.pid) events.ready(child.pid);
        else events.failed('O processo não retornou um identificador.');
      });
    },

    openBridge(pid, plan, display, events) {
      const handle = getWindowHandle();
      const value = handle.length === 8 ? handle.readBigUInt64LE() : BigInt(handle.readUInt32LE());
      const bridge = spawn(bridgeExecutable, [String(pid), String(value), plan.platform, plan.mode, display], {
        stdio: 'pipe', windowsHide: true,
      });
      bridge.stdin.on('error', () => {});
      bridge.stderr.on('data', data => console.warn('Integração de janelas:', String(data).trim()));
      createInterface({ input: bridge.stdout }).on('line', events.line);
      bridge.once('error', events.unavailable);
      bridge.once('exit', events.unavailable);

      return {
        send(line) { if (bridge.stdin.writable) bridge.stdin.write(line + '\n'); },
        close() { if (bridge.stdin.writable) bridge.stdin.end('exit\n'); },
      };
    },
  };
}
