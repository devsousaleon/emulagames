import { open, stat } from 'node:fs/promises';
import { join } from 'node:path';
import type { BiosOption } from '../../../../domain/settings';
import { listing } from '../../../filesystem/files';

const regions: Record<string, string> = {
  A: 'América do Norte', E: 'Europa', J: 'Japão', H: 'Ásia', C: 'China',
};

function readRomVersion(bytes: Buffer) {
  let entry = bytes.indexOf(Buffer.from('RESET\0'));
  while (entry >= 0 && entry < 0x80000) {
    const table = entry;
    let offset = 0;
    let isTable = false;
    while (entry < table + 0x1000 && entry + 16 <= bytes.length) {
      const name = bytes.subarray(entry, entry + 10).toString('ascii').split('\0')[0];
      if (!name || !/^[A-Z0-9_]+$/.test(name)) break;
      const size = bytes.readUInt32LE(entry + 12);
      if (name === 'ROMDIR' && offset === table) isTable = true;
      if (isTable && name === 'ROMVER' && size >= 14 && offset + 14 <= bytes.length) {
        return bytes.subarray(offset, offset + 14).toString('ascii').match(/^(\d{2})(\d{2})([A-Z])[A-Z](\d{8})$/);
      }
      if (size > 0x80000) break;
      offset += Math.ceil(size / 16) * 16;
      entry += 16;
    }
    entry = bytes.indexOf(Buffer.from('RESET\0'), table + 1);
  }
  return null;
}

export async function discoverBios(directory: string): Promise<BiosOption[]> {
  const files = (await listing(directory)).filter(entry => entry.isFile() && /\.(bin|rom)$/i.test(entry.name));
  const candidates = await Promise.all(files.map(async ({ name }) => {
    try {
      const path = join(directory, name);
      const size = (await stat(path)).size;
      if (size < 0x200000 || size > 0x800000) return null;
      const file = await open(path);
      try {
        const data = Buffer.alloc(0x81000);
        const { bytesRead } = await file.read(data, 0, data.length, 0);
        const version = readRomVersion(data.subarray(0, bytesRead));
        if (!version) return null;
        const [, major, minor, region] = version;
        return { file: name, label: (regions[region] ?? region) + ' · v' + Number(major) + '.' + minor };
      } finally {
        await file.close();
      }
    } catch {
      return null;
    }
  }));
  return candidates.filter(option => option !== null).sort((a, b) => a.file.localeCompare(b.file));
}
