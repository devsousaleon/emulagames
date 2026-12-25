import { rm } from 'node:fs/promises';
import { join } from 'node:path';
import type { UpdateAdapters } from '../../application/updates/app-updates';
import { writeAtomic } from '../filesystem/files';
import { authorization, downloadRelease, latestRelease } from './github-releases';
import type { Fetch } from './github-releases';

export type ResolveRedirect = (url: string, headers: Record<string, string>, signal: AbortSignal) => Promise<string>;

export function createPortableUpdates(
  fetch: Fetch, resolveRedirect: ResolveRedirect, getToken: () => string | null, userData: string, requestFile: string,
): UpdateAdapters {
  const directory = join(userData, 'updates');
  return {
    latest: () => latestRelease(fetch, getToken()),
    download(release, progress) {
      const token = getToken();
      const authorized: Fetch = async (url, init) => {
        const headers = { Accept: 'application/octet-stream', ...authorization(token!) };
        return fetch(await resolveRedirect(url, headers, init.signal), init);
      };
      return downloadRelease(token ? authorized : fetch, directory, release, progress);
    },
    prune: () => rm(directory, { recursive: true, force: true }).catch(() => {}),
    requestInstall: (file, { sha256 }, restart) =>
      writeAtomic(requestFile, [file, sha256, restart ? 'restart' : 'exit'].join('\n')),
  };
}
