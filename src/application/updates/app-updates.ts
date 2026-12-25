import { isNewerVersion } from '../../domain/update';
import type { Release, UpdateStatus } from '../../domain/update';

export interface UpdateAdapters {
  latest(): Promise<Release>;
  // Only resolves with a file whose content matches the hash of the release.
  download(release: Release, progress: (percent: number) => void): Promise<string>;
  prune(): Promise<void>;
  // The portable launcher reads this request after the application exits.
  requestInstall(file: string, release: Release, restart: boolean): Promise<void>;
}

const firstCheck = 10_000;
const checkInterval = 6 * 60 * 60 * 1000;
const retryDuringGame = 10 * 60 * 1000;

export function createAppUpdates(
  state: { version: string; update: UpdateStatus },
  adapters: UpdateAdapters | null,
  gameActive: () => boolean,
  quit: () => void,
  publish: () => void,
) {
  let ready: { file: string; release: Release } | null = null;
  let running = false;
  let installing = false;
  let timer: ReturnType<typeof setTimeout> | undefined;

  function report(update: UpdateStatus) {
    state.update = update;
    publish();
  }

  // Failures stay in the update status, so they never interrupt the use of the application.
  async function check() {
    if (!adapters || running || ready) return;
    running = true;
    try {
      report({ phase: 'checking' });
      const release = await adapters.latest();
      if (!isNewerVersion(release.version, state.version)) {
        await adapters.prune();
        report({ phase: 'current' });
        return;
      }
      const { version } = release;
      report({ phase: 'downloading', version, percent: 0 });
      const file = await adapters.download(release, percent => report({ phase: 'downloading', version, percent }));
      await adapters.requestInstall(file, release, false);
      ready = { file, release };
      report({ phase: 'ready', version });
    } catch (error) {
      report({ phase: 'failed', detail: error instanceof Error ? error.message : String(error) });
    } finally {
      running = false;
    }
  }

  function schedule(delay: number) {
    timer = setTimeout(async () => {
      if (gameActive()) return schedule(retryDuringGame);
      await check();
      schedule(checkInterval);
    }, delay);
  }

  async function installNow() {
    if (!adapters || !ready) throw new Error('Nenhuma atualização está pronta para instalar.');
    const { file, release } = ready;
    const assertIdle = () => {
      if (gameActive()) throw new Error('Encerre o jogo antes de instalar a atualização.');
    };
    assertIdle();
    if (installing) return;
    installing = true;
    try {
      await adapters.requestInstall(file, release, true);
      try {
        // A game may have started while the request was being written.
        assertIdle();
      } catch (error) {
        await adapters.requestInstall(file, release, false);
        throw error;
      }
      quit();
    } finally {
      installing = false;
    }
  }

  return {
    check, installNow,
    start() { if (adapters && !timer) schedule(firstCheck); },
    stop() { clearTimeout(timer); },
  };
}
