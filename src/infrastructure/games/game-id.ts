import { createHash } from 'node:crypto';
import type { PlatformId } from '../../domain/games';

export function gameId(platform: PlatformId, path: string) {
  return createHash('sha256').update(platform + ':' + path.toLocaleLowerCase('en-US')).digest('hex').slice(0, 24);
}
