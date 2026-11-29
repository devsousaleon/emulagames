import { open, readFile, stat } from 'node:fs/promises';
import type { FileHandle } from 'node:fs/promises';
import { join } from 'node:path';
import { isFile } from '../../../filesystem/files';

export async function findPs3Boot(directory: string) {
  for (const root of [join(directory, 'PS3_GAME'), directory]) {
    const executable = join(root, 'USRDIR', 'EBOOT.BIN');
    if (await isFile(executable)) {
      return { executable, ...await ps3FolderMetadata(root) };
    }
  }
  return null;
}

const limit = 1024 * 1024;
const block = 2048;

function parseSfo(data: Buffer) {
  if (data.length < 20 || data.readUInt32LE(0) !== 0x46535000) return {};
  const keys = data.readUInt32LE(8);
  const values = data.readUInt32LE(12);
  const length = Math.min(data.readUInt32LE(16), Math.floor((data.length - 20) / 16));
  let title: string | undefined;
  let serial: string | undefined;
  for (let i = 0; i < length; i++) {
    const entry = 20 + i * 16;
    const key = keys + data.readUInt16LE(entry);
    if (key >= data.length) continue;
    const name = data.toString('ascii', key, key + 10).split('\0')[0];
    if (name !== 'TITLE' && name !== 'TITLE_ID') continue;
    const value = values + data.readUInt32LE(entry + 12);
    const size = data.readUInt32LE(entry + 4);
    if (value + size > data.length) continue;
    const text = data.toString('utf8', value, value + size).split('\0')[0].trim();
    if (name === 'TITLE') title = text || undefined;
    else if (/^[A-Z]{4}\d{5}$/.test(text)) serial = text;
  }
  return { title, serial };
}

export async function ps3FolderMetadata(directory: string) {
  try {
    const file = join(directory, 'PARAM.SFO');
    if ((await stat(file)).size <= limit) return parseSfo(await readFile(file));
  } catch {
    // A manually selected executable can still boot without catalog metadata.
  }
  return {};
}

async function readAt(file: FileHandle, offset: number, size: number) {
  if (size < 1 || size > limit) return null;
  const buffer = Buffer.alloc(size);
  const { bytesRead } = await file.read(buffer, 0, size, offset);
  return bytesRead === size ? buffer : null;
}

async function isoEntry(file: FileHandle, record: Buffer, name: string) {
  if (record.length < 34) return null;
  const entries = await readAt(file, record.readUInt32LE(2) * block, record.readUInt32LE(10));
  if (!entries) return null;
  for (let offset = 0; offset + 34 <= entries.length;) {
    const length = entries[offset];
    if (!length) {
      offset += block - offset % block;
      continue;
    }
    if (length < 34 || offset + length > entries.length) return null;
    const entry = entries.subarray(offset, offset + length);
    const filename = entry.toString('ascii', 33, 33 + entry[32]).split(';')[0];
    if (filename === name) return entry;
    offset += length;
  }
  return null;
}

export async function ps3IsoMetadata(path: string) {
  try {
    const file = await open(path);
    try {
      for (let index = 16; index < 32; index++) {
        const descriptor = await readAt(file, index * block, block);
        if (!descriptor || descriptor.toString('ascii', 1, 6) !== 'CD001' || descriptor[0] === 255) break;
        if (descriptor[0] !== 1) continue;
        const directory = await isoEntry(file, descriptor.subarray(156), 'PS3_GAME');
        const sfo = directory && await isoEntry(file, directory, 'PARAM.SFO');
        const data = sfo && await readAt(file, sfo.readUInt32LE(2) * block, sfo.readUInt32LE(10));
        return data ? parseSfo(data) : {};
      }
    } finally {
      await file.close();
    }
  } catch {
    // RPCS3 can still open an image without readable metadata.
  }
  return {};
}
