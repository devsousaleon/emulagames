import { platformIds } from '../../../domain/games';
import type { LibraryGame, PlatformId } from '../../../domain/games';
import type { Snapshot } from '../../../shared/desktop-api';
import { isFavorite, normalize, platformNames, recentGames } from './games';

export interface Shelf {
  id: 'recent' | 'favorites' | 'all' | PlatformId;
  label: string;
  games: LibraryGame[];
}

export function tvShelves(state: Snapshot): Shelf[] {
  const shelves: Shelf[] = [
    { id: 'recent', label: 'Recentes', games: recentGames(state, 12) },
    { id: 'favorites', label: 'Favoritos', games: state.games.filter(game => isFavorite(state, game)) },
    { id: 'all', label: 'Todos', games: state.games },
    ...platformIds.map(id => ({ id, label: platformNames[id], games: state.games.filter(game => game.console === id) })),
  ];
  return shelves.filter(shelf => shelf.games.length);
}

function initial(game: LibraryGame) {
  const letter = normalize(game.name.trim()).charAt(0);
  return /\p{L}/u.test(letter) ? letter : '#';
}

// Recent games are not in alphabetical order, so there the jump covers a fixed number of games.
export function jumpPosition(shelf: Shelf, position: number, step: 1 | -1) {
  const { games } = shelf;
  const last = games.length - 1;
  if (shelf.id === 'recent') return Math.max(0, Math.min(last, position + step * 5));
  if (step === 1) {
    const next = games.findIndex((game, index) => index > position && initial(game) !== initial(games[position]));
    return next === -1 ? last : next;
  }
  if (position === 0) return 0;
  // Goes to the start of the current letter first and then to the start of the previous one.
  let start = position - 1;
  while (start > 0 && initial(games[start - 1]) === initial(games[start])) start--;
  return start;
}
