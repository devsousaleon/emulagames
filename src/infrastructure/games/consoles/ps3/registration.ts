import { mkdir } from 'node:fs/promises';
import { dirname, join } from 'node:path';
import { dump, load } from 'js-yaml';
import type { Game } from '../../../../domain/games';
import { readOptional, writeAtomic } from '../../../filesystem/files';

interface ManagedGame {
  original?: string;
  registered: string;
  previous?: string;
}

function readMapping(contents: string | null): Map<string, string> {
  const values: unknown = contents ? load(contents) : undefined;
  if (values === undefined || values === null) return new Map();
  if (Array.isArray(values) || typeof values !== 'object') {
    throw new Error('A lista games.yml do RPCS3 não é um mapa de jogos válido.');
  }
  const entries = new Map<string, string>();
  for (const [key, path] of Object.entries(values)) {
    if (typeof path !== 'string') throw new Error('A lista games.yml do RPCS3 contém um caminho inválido.');
    entries.set(key, path);
  }
  return entries;
}

const nativePath = (path: string) => path.replaceAll('\\', '/');

export async function syncRpcs3Games(data: string, executable: string, games: Game[]) {
  const installation = dirname(executable);
  const config = join(installation, 'config', 'games.yml');
  const ownershipFile = join(data, 'rpcs3-games.json');
  const wanted = new Map<string, string>();
  for (const game of games) {
    const entry = game.nativeEntry;
    if (game.console === 'ps3' && entry && !wanted.has(entry.serial)) wanted.set(entry.serial, nativePath(entry.path));
  }

  const allOwnership = JSON.parse(await readOptional(ownershipFile, 'utf8') ?? '{}') as Record<string, Record<string, ManagedGame>>;
  const key = installation.toLowerCase();
  const owned = allOwnership[key] ?? {};
  if (!wanted.size && !Object.keys(owned).length) return;
  const contents = await readOptional(config, 'utf8');
  const legacyConfig = contents === null ? await readOptional(join(installation, 'games.yml'), 'utf8') : null;
  const mapping = readMapping(contents ?? legacyConfig);
  const next: Record<string, ManagedGame> = {};
  const journal: Record<string, ManagedGame> = { ...owned };
  let changed = false;

  for (const [serial, path] of wanted) {
    const prior = owned[serial];
    const existing = mapping.get(serial);
    const managed = prior && (existing === prior.registered || existing === prior.previous);
    if (existing === path && !managed) continue;
    const original = managed ? prior.original : existing;
    next[serial] = { original, registered: path };
    journal[serial] = { ...next[serial], previous: existing };
    if (existing !== path) {
      mapping.set(serial, path);
      changed = true;
    }
  }
  for (const [serial, prior] of Object.entries(owned)) {
    if (wanted.has(serial)) continue;
    const existing = mapping.get(serial);
    if (existing !== prior.registered && existing !== prior.previous) continue;
    if (existing === prior.original) continue;
    if (prior.original !== undefined) mapping.set(serial, prior.original);
    else mapping.delete(serial);
    changed = true;
  }
  if (changed) {
    await mkdir(dirname(config), { recursive: true });
    await writeAtomic(ownershipFile, JSON.stringify({ ...allOwnership, [key]: journal }));
    await writeAtomic(config, dump(Object.fromEntries(mapping), { lineWidth: -1 }));
  }
  if (changed || JSON.stringify(owned) !== JSON.stringify(next)) {
    await writeAtomic(ownershipFile, JSON.stringify({ ...allOwnership, [key]: next }));
  }
}
