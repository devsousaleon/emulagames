import { readFile, stat } from 'node:fs/promises';

const limit = 1024 * 1024;

// Returns the files that hold only audio tracks. They belong to a disc image but cannot boot on their own.
export function audioTrackFiles(sheet: string) {
  const files: { name: string; tracks: string[] }[] = [];
  for (const line of sheet.split(/\r?\n/)) {
    const file = /^\s*FILE\s+(?:"([^"]+)"|(\S+))/i.exec(line);
    if (file) files.push({ name: file[1] ?? file[2], tracks: [] });
    const track = /^\s*TRACK\s+\d+\s+(\S+)/i.exec(line);
    if (track) files.at(-1)?.tracks.push(track[1].toUpperCase());
  }
  return files.filter(file => file.tracks.length && file.tracks.every(track => track === 'AUDIO')).map(file => file.name);
}

export async function readAudioTrackFiles(path: string) {
  try {
    return (await stat(path)).size <= limit ? audioTrackFiles(await readFile(path, 'utf8')) : [];
  } catch {
    // Without a readable sheet, every image in the folder stays visible.
    return [];
  }
}
