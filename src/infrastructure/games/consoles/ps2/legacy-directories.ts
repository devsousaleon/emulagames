import { readFile, stat } from 'node:fs/promises';
import { isAbsolute, join } from 'node:path';

export async function legacyPs2Directories(documents: string) {
  const config = join(documents, 'PCSX2', 'inis', 'PCSX2.ini');
  let contents: string;
  try {
    contents = await readFile(config, 'utf8');
  } catch {
    return [];
  }
  const gameList = contents.match(/^\[GameList\][\t ]*\r?\n([\s\S]*?)(?=^\[|(?![\s\S]))/m)?.[1] ?? '';
  const paths = [...gameList.matchAll(/^(?:Paths|RecursivePaths)\s*=\s*(.+)$/gm)].map(match => match[1].trim());
  const valid = await Promise.all(paths.map(async path => {
    if (!isAbsolute(path)) return false;
    try {
      return (await stat(path)).isDirectory();
    } catch {
      return false;
    }
  }));
  return paths.filter((_path, index) => valid[index]);
}
