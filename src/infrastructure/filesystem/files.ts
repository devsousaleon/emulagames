import { readFile, readdir, rename, stat, writeFile } from 'node:fs/promises';

export async function isFile(path: string) {
  try {
    return (await stat(path)).isFile();
  } catch {
    return false;
  }
}

export async function listing(path: string) {
  try {
    return await readdir(path, { withFileTypes: true });
  } catch {
    return [];
  }
}

export async function readOptional(file: string, encoding: BufferEncoding) {
  return readFile(file, encoding).catch(error => {
    if (error.code === 'ENOENT') return null;
    throw error;
  });
}

export async function writeAtomic(file: string, data: string, encoding: BufferEncoding = 'utf8') {
  const temporary = file + '.emulagames.tmp';
  await writeFile(temporary, data, encoding);
  await rename(temporary, file);
}
