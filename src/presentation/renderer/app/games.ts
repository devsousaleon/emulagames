import { consoleIds, platformIds, systems } from '../../../domain/games';
import type { LibraryGame, PlatformId } from '../../../domain/games';
import type { SettingKey } from '../../../domain/settings';
import type { Snapshot } from '../../../shared/desktop-api';

export const platformNames: Record<PlatformId, string> = {
  ps2: systems.ps2.name, ps3: systems.ps3.name, snes: systems.snes.name, pc: 'Windows',
};

export function emulatorOf(id: PlatformId) {
  return id === 'pc' ? 'Jogo nativo' : systems[id].emulator;
}

export function gameDetail(game: LibraryGame) {
  return game.console === 'pc'
    ? game.executable?.split(/[\\/]/).pop() ?? 'Executável não definido'
    : game.format.toUpperCase();
}

export function lastPlayed(state: Snapshot, game: LibraryGame) {
  return state.settings.playStats[game.id]?.lastPlayed ?? 0;
}

export function recentGames(state: Snapshot, limit: number) {
  return state.games
    .filter(game => lastPlayed(state, game) > 0)
    .sort((left, right) => lastPlayed(state, right) - lastPlayed(state, left))
    .slice(0, limit);
}

export function isFavorite(state: Snapshot, game: LibraryGame) {
  return state.settings.favorites.includes(game.id);
}

export function canPlay(state: Snapshot, game: LibraryGame) {
  return game.console === 'pc' ? !!game.executable : state.installed[game.console];
}

const day = 24 * 60 * 60 * 1000;

export function relativeTime(timestamp: number, now = Date.now()) {
  if (!timestamp) return 'Nunca jogado';
  const date = new Date(timestamp);
  const today = new Date(now);
  today.setHours(0, 0, 0, 0);
  const time = date.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' });
  if (timestamp >= today.getTime()) return 'Hoje, ' + time;
  if (timestamp >= today.getTime() - day) return 'Ontem, ' + time;
  const days = Math.floor((today.getTime() - timestamp) / day) + 1;
  if (days < 7) return 'Há ' + days + ' dias';
  if (days < 14) return 'Semana passada';
  if (days < 31) return 'Há ' + Math.floor(days / 7) + ' semanas';
  return date.toLocaleDateString('pt-BR', { day: '2-digit', month: 'short', year: 'numeric' });
}

export function duration(seconds: number) {
  if (seconds < 60) return seconds > 0 ? 'Menos de 1 min' : 'Nenhum';
  const minutes = Math.floor(seconds / 60);
  const hours = Math.floor(minutes / 60);
  if (!hours) return minutes + ' min';
  return hours + ' h' + (minutes % 60 ? ' ' + (minutes % 60) + ' min' : '');
}

export function countByPlatform(state: Snapshot) {
  const counts = Object.fromEntries(platformIds.map(id => [id, 0])) as Record<PlatformId, number>;
  for (const game of state.games) counts[game.console]++;
  return counts;
}

export function gamesLabel(count: number) {
  return count + (count === 1 ? ' jogo' : ' jogos');
}

export type Fix =
  | { kind: 'setting'; key: SettingKey; label: string }
  | { kind: 'directory'; platform: PlatformId; label: string }
  | { kind: 'pc-games'; label: string }
  | { kind: 'ps3-firmware'; label: string };

export interface Check {
  ok: boolean;
  label: string;
  detail: string;
  fix?: Fix;
}

export interface PlatformHealth {
  id: PlatformId;
  checks: Check[];
}

export function platformHealth(state: Snapshot): PlatformHealth[] {
  const { settings } = state;
  const emulator = (id: typeof consoleIds[number], key: SettingKey): Check => state.installed[id]
    ? { ok: true, label: 'Emulador detectado', detail: settings[key] }
    : { ok: false, label: systems[id].emulator + ' não encontrado', detail: settings[key] || 'Caminho não definido',
      fix: { kind: 'setting', key, label: 'Localizar' } };
  const folders = (id: PlatformId): Check => {
    const directories = settings.gameDirectories[id];
    const count = state.games.filter(game => game.console === id).length;
    return directories.length
      ? { ok: true, label: directories.length === 1 ? 'Pasta de jogos' : directories.length + ' pastas de jogos',
        detail: directories[0] + ' · ' + gamesLabel(count) }
      : { ok: true, label: 'Pasta de jogos', detail: 'Nenhuma pasta adicionada · ' + gamesLabel(count),
        fix: { kind: 'directory', platform: id, label: 'Adicionar' } };
  };
  const bios = state.bios.some(item => item.file === settings.ps2BiosFile);
  const missingExecutables = state.games.filter(game => game.console === 'pc' && !game.executable).length;
  return [
    { id: 'ps2', checks: [
      emulator('ps2', 'ps2Executable'),
      bios ? { ok: true, label: 'BIOS', detail: settings.ps2BiosFile }
        : { ok: false, label: 'BIOS', detail: state.bios.length ? 'Escolha uma BIOS abaixo' : 'Nenhuma BIOS na pasta selecionada',
          fix: { kind: 'setting', key: 'ps2BiosDirectory', label: 'Escolher pasta' } },
      folders('ps2'),
    ] },
    { id: 'ps3', checks: [
      emulator('ps3', 'ps3Executable'),
      state.ps3Firmware ? { ok: true, label: 'Firmware', detail: 'Instalado no RPCS3' }
        : { ok: !state.installed.ps3, label: 'Firmware', detail: 'Não detectado no RPCS3',
          fix: { kind: 'ps3-firmware', label: 'Baixar firmware' } },
      folders('ps3'),
    ] },
    { id: 'snes', checks: [emulator('snes', 'snesExecutable'), folders('snes')] },
    { id: 'pc', checks: [
      folders('pc'),
      missingExecutables
        ? { ok: false, label: 'Executáveis', detail: missingExecutables + (missingExecutables === 1 ? ' jogo sem executável' : ' jogos sem executável'),
          fix: { kind: 'pc-games', label: 'Revisar' } }
        : { ok: true, label: 'Executáveis', detail: 'Todos os jogos têm executável' },
    ] },
  ];
}

export function pendingChecks(state: Snapshot) {
  return platformHealth(state).flatMap(platform => platform.checks
    .filter(check => !check.ok)
    .map(check => ({ ...check, platform: platform.id })));
}
