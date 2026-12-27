import { createHash } from 'node:crypto';
import { createReadStream } from 'node:fs';
import { mkdir, open, rename, rm } from 'node:fs/promises';
import { join } from 'node:path';
import { normalizeVersion } from '../../domain/update';
import type { Release } from '../../domain/update';

// As versões são publicadas em Releases. O código de acesso só é necessário se o repositório for privado.
export const updateRepository = 'devsousaleon/emulagames';
const assetName = 'EmulaGames.exe';
const maximumSize = 1024 * 1024 * 1024;
const stallTimeout = 30_000;

export type Fetch = (url: string, init: { headers?: Record<string, string>; signal: AbortSignal }) => Promise<Response>;

const offline = 'Não foi possível acessar o servidor de atualizações. Verifique a conexão com a internet.';

export class PrivateRepositoryError extends Error {}

export const authorization = (token: string) => ({ Authorization: 'Bearer ' + token });

export async function latestRelease(fetch: Fetch, token: string | null = null): Promise<Release> {
  const api = 'https://api.github.com/repos/' + updateRepository;
  const signal = AbortSignal.timeout(stallTimeout);
  const headers = { Accept: 'application/vnd.github+json', ...(token && authorization(token)) };
  const request = (url: string) => fetch(url, { headers, signal }).catch((): never => { throw new Error(offline); });
  const response = await request(api + '/releases/latest');
  if (response.status === 401) throw new Error('O GitHub recusou o código de acesso. Ele pode estar incorreto ou vencido.');
  if (response.status === 404) {
    // GitHub hides private repositories, so the repository itself tells the two cases apart.
    if ((await request(api)).status === 404) {
      if (token) throw new Error('O código de acesso não tem permissão para ler o repositório das atualizações.');
      throw new PrivateRepositoryError('O repositório das atualizações é privado. Informe um código de acesso do GitHub.');
    }
    throw new Error('Nenhuma versão publicada foi encontrada.');
  }
  if (!response.ok) throw new Error('O servidor de atualizações respondeu com o código ' + response.status + '.');
  const data = await response.json().catch(() => null) as {
    tag_name?: unknown;
    assets?: { name?: unknown; size?: unknown; digest?: unknown; browser_download_url?: unknown; url?: unknown }[];
  } | null;
  const version = typeof data?.tag_name === 'string' ? normalizeVersion(data.tag_name) : null;
  const asset = Array.isArray(data?.assets) ? data.assets.find(item => item?.name === assetName) : undefined;
  const sha256 = typeof asset?.digest === 'string' ? /^sha256:([0-9a-f]{64})$/i.exec(asset.digest)?.[1].toLowerCase() : undefined;
  const size = asset?.size;
  // Private files are only available through the API.
  const url = token ? asset?.url : asset?.browser_download_url;
  const origin = token ? api + '/releases/assets/' : 'https://github.com/' + updateRepository + '/releases/download/';
  if (!version || !sha256 || typeof url !== 'string' || !url.startsWith(origin) ||
      typeof size !== 'number' || !Number.isSafeInteger(size) || size < 1 || size > maximumSize) {
    throw new Error('A versão publicada está incompleta.');
  }
  return { version, url, size, sha256 };
}

async function hasHash(file: string, sha256: string) {
  const hash = createHash('sha256');
  try {
    for await (const chunk of createReadStream(file)) hash.update(chunk as Buffer);
  } catch {
    return false;
  }
  return hash.digest('hex') === sha256;
}

export async function downloadRelease(fetch: Fetch, directory: string, release: Release, progress: (percent: number) => void) {
  const file = join(directory, 'EmulaGames-' + release.version + '.exe');
  if (await hasHash(file, release.sha256)) return file;
  await rm(directory, { recursive: true, force: true });
  await mkdir(directory, { recursive: true });

  const partial = file + '.partial';
  const controller = new AbortController();
  // The limit applies to silence from the server, so a slow connection can still finish.
  const timer = setTimeout(() => controller.abort(), stallTimeout);
  const network = <T>(request: Promise<T>) => request.catch((): never => { throw new Error('O download da atualização foi interrompido.'); });
  try {
    const response = await network(fetch(release.url, { signal: controller.signal }));
    if (!response.ok || !response.body) throw new Error('O download da atualização falhou com o código ' + response.status + '.');
    const reader = response.body.getReader();
    const hash = createHash('sha256');
    const output = await open(partial, 'w');
    let received = 0;
    let reported = 0;
    try {
      while (true) {
        const { done, value } = await network(reader.read());
        if (done) break;
        timer.refresh();
        received += value.byteLength;
        if (received > release.size) throw new Error('O arquivo da atualização tem um tamanho inesperado.');
        hash.update(value);
        await output.writeFile(value);
        // Each report publishes the whole snapshot to the interface.
        const percent = Math.floor(received / release.size * 20) * 5;
        if (percent > reported) progress(reported = percent);
      }
    } finally {
      await output.close();
    }
    if (received !== release.size || hash.digest('hex') !== release.sha256) {
      throw new Error('O arquivo da atualização não passou na verificação de integridade e foi descartado.');
    }
    await rename(partial, file);
    return file;
  } catch (error) {
    controller.abort();
    await rm(partial, { force: true }).catch(() => {});
    throw error;
  } finally {
    clearTimeout(timer);
  }
}
