import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { LibraryGame } from '../src/domain/games';
import { searchGames } from '../src/presentation/renderer/app/games';
import { jumpPosition, tvShelves } from '../src/presentation/renderer/app/tvShelves';
import { id, makeState } from './helpers';

const game = (letter: string, name: string, console: 'ps2' | 'snes' = 'ps2'): LibraryGame =>
  ({ id: id(letter), console, name, format: 'iso', path: name });

const games = [game('a', '007'), game('b', 'Ágora'), game('c', 'Aladdin', 'snes'), game('d', 'Bully'), game('e', 'Black'), game('f', 'Okami')];

test('prateleiras vazias não aparecem e a ordem é fixa', () => {
  const state = makeState();
  assert.deepEqual(tvShelves(state), []);
  state.games = games;
  assert.deepEqual(tvShelves(state).map(shelf => shelf.id), ['all', 'ps2', 'snes']);
  state.settings.favorites = [id('c')];
  state.settings.playStats = { [id('f')]: { lastPlayed: 5, seconds: 1 } };
  assert.deepEqual(tvShelves(state).map(shelf => [shelf.id, shelf.games.length]), [['recent', 1], ['favorites', 1], ['all', 6], ['ps2', 5], ['snes', 1]]);
});

test('pular letra ignora acentos e volta primeiro ao início da letra atual', () => {
  const shelf = { id: 'all' as const, label: 'Todos', games };
  const forward = [0, 1, 2, 3, 5].map(position => jumpPosition(shelf, position, 1));
  assert.deepEqual(forward, [1, 3, 3, 5, 5]);
  const backward = [5, 4, 3, 2, 1, 0].map(position => jumpPosition(shelf, position, -1));
  assert.deepEqual(backward, [3, 3, 1, 1, 0, 0]);
});

test('nos recentes, pular avança uma quantidade fixa de jogos', () => {
  const shelf = { id: 'recent' as const, label: 'Recentes', games };
  assert.equal(jumpPosition(shelf, 0, 1), 5);
  assert.equal(jumpPosition(shelf, 3, 1), 5);
  assert.equal(jumpPosition(shelf, 3, -1), 0);
});

test('a busca ignora acentos e prioriza o começo do nome', () => {
  assert.deepEqual(searchGames(games, ' ').length, 0);
  assert.deepEqual(searchGames(games, 'AGO').map(item => item.name), ['Ágora']);
  assert.deepEqual(searchGames(games, 'a').map(item => item.name), ['Ágora', 'Aladdin', 'Black', 'Okami']);
});
