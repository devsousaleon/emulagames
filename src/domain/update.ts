export interface UpdateStatus {
  phase: 'unsupported' | 'idle' | 'checking' | 'current' | 'downloading' | 'ready' | 'failed';
  version?: string;
  percent?: number;
  detail?: string;
}

export interface Release {
  version: string;
  url: string;
  size: number;
  sha256: string;
}

function parseVersion(value: string) {
  const match = /^v?(\d{1,6})\.(\d{1,6})\.(\d{1,6})$/.exec(value);
  return match && match.slice(1).map(Number);
}

export function normalizeVersion(value: string) {
  return parseVersion(value)?.join('.') ?? null;
}

export function isNewerVersion(candidate: string, current: string) {
  const left = parseVersion(candidate);
  const right = parseVersion(current);
  if (!left || !right) return false;
  const index = left.findIndex((part, position) => part !== right[position]);
  return index !== -1 && left[index] > right[index];
}
