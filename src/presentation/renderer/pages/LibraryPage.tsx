import { useEffect, useRef, useState } from 'react';
import { platformIds, systems } from '../../../domain/games';
import type { ConsoleId, LibraryGame, PlatformId } from '../../../domain/games';
import type { Snapshot } from '../../../shared/desktop-api';
import {
  canPlay, countByPlatform, gameDetail, gamesLabel, isFavorite, lastPlayed, platformNames, relativeTime,
} from '../app/games';
import { GameCover } from '../components/GameCover';
import { Glyph } from '../components/Glyph';

type Sort = 'name' | 'recent' | 'platform';
type View = 'grid' | 'list';

function stored<T extends string>(key: string, options: readonly T[], fallback: T): T {
  const value = localStorage.getItem(key);
  return options.find(option => option === value) ?? fallback;
}

export function LibraryPage({
  state, filter, setFilter, favoritesOnly, setFavoritesOnly, disabled, pcDisabled, openSettings, choose, play, openDetails,
}: {
  state: Snapshot; filter: PlatformId | 'all'; setFilter: (filter: PlatformId | 'all') => void;
  favoritesOnly: boolean; setFavoritesOnly: (value: boolean) => void;
  disabled: boolean; pcDisabled: boolean; openSettings: () => void;
  choose: (id: ConsoleId, directory?: boolean) => void; play: (game: LibraryGame) => void; openDetails: (game: LibraryGame) => void;
}) {
  const [query, setQuery] = useState('');
  const [sort, setSort] = useState<Sort>(() => stored('library-sort', ['name', 'recent', 'platform'], 'name'));
  const [view, setView] = useState<View>(() => stored('library-view', ['grid', 'list'], 'grid'));
  const [menu, setMenu] = useState(false);
  const menuRef = useRef<HTMLDivElement>(null);
  useEffect(() => localStorage.setItem('library-sort', sort), [sort]);
  useEffect(() => localStorage.setItem('library-view', view), [view]);
  useEffect(() => {
    if (!menu) return;
    const onPointer = (event: PointerEvent) => { if (!menuRef.current?.contains(event.target as Node)) setMenu(false); };
    const onKey = (event: KeyboardEvent) => { if (event.key === 'Escape') setMenu(false); };
    window.addEventListener('pointerdown', onPointer);
    window.addEventListener('keydown', onKey);
    return () => { window.removeEventListener('pointerdown', onPointer); window.removeEventListener('keydown', onKey); };
  }, [menu]);

  const counts = countByPlatform(state);
  const term = query.trim().toLocaleLowerCase('pt-BR');
  const games = state.games
    .filter(game => (filter === 'all' || game.console === filter)
      && (!favoritesOnly || isFavorite(state, game))
      && game.name.toLocaleLowerCase('pt-BR').includes(term))
    .sort((left, right) => sort === 'recent' ? lastPlayed(state, right) - lastPlayed(state, left)
      : sort === 'platform' ? platformIds.indexOf(left.console) - platformIds.indexOf(right.console) : 0);
  const directories = platformIds.reduce((total, id) => total + state.settings.gameDirectories[id].length, 0);
  const pick = (action: () => void) => { setMenu(false); action(); };

  const playButton = (game: LibraryGame, compact = false) => <button
    className={compact ? 'icon-button small play' : 'button'}
    aria-label={'Jogar ' + game.name} title={compact ? 'Jogar' : undefined}
    disabled={disabled || !canPlay(state, game)} onClick={() => play(game)}
  >
    <Glyph name="play" size={compact ? 14 : 15} filled/>{!compact && 'Jogar'}
  </button>;

  return <>
    <div className="library-header">
      <div className="library-title">
        <h1>{favoritesOnly ? 'Favoritos' : 'Biblioteca'}</h1>
        <p>{gamesLabel(state.games.length)} em {platformIds.filter(id => counts[id]).length || 0} plataformas
          · {directories === 1 ? '1 pasta monitorada' : directories + ' pastas monitoradas'}</p>
      </div>
      <label className="search-field">
        <Glyph name="search" size={16}/>
        <input aria-label="Buscar jogo" type="search" placeholder="Buscar jogo" value={query} onChange={event => setQuery(event.target.value)}/>
      </label>
      <div className="menu-anchor" ref={menuRef}>
        <button className="button primary" aria-haspopup="menu" aria-expanded={menu} onClick={() => setMenu(value => !value)}>
          <Glyph name="plus" size={16}/>Adicionar jogos
        </button>
        {menu && <div className="menu" role="menu">
          <button role="menuitem" disabled={disabled || !state.installed.ps2} onClick={() => pick(() => choose('ps2'))}>Abrir arquivo de PS2…</button>
          <button role="menuitem" disabled={disabled || !state.installed.ps3} onClick={() => pick(() => choose('ps3'))}>Abrir arquivo de PS3…</button>
          <button role="menuitem" disabled={disabled || !state.installed.ps3} onClick={() => pick(() => choose('ps3', true))}>Abrir pasta de jogo de PS3…</button>
          <button role="menuitem" disabled={disabled || !state.installed.snes} onClick={() => pick(() => choose('snes'))}>Abrir ROM do Super Nintendo…</button>
          <hr/>
          <button role="menuitem" disabled={pcDisabled} onClick={() => pick(openSettings)}>Adicionar pastas de jogos…</button>
        </div>}
      </div>
    </div>

    <div className="library-filters">
      <div className="chips" role="group" aria-label="Filtrar por plataforma">
        {(['all', ...platformIds] as const).map(id => <button
          key={id} className={'chip' + (filter === id ? ' active' : '')} aria-pressed={filter === id} onClick={() => setFilter(id)}
        >
          {id !== 'all' && <span className={'chip-dot ' + id}/>}
          {id === 'all' ? 'Todos' : systems[id].abbreviation}
          <span className="chip-count">{id === 'all' ? state.games.length : counts[id]}</span>
        </button>)}
        <span className="chips-divider" aria-hidden="true"/>
        <button className={'chip' + (favoritesOnly ? ' active' : '')} aria-pressed={favoritesOnly} onClick={() => setFavoritesOnly(!favoritesOnly)}>
          <Glyph name="star" size={14} filled={favoritesOnly}/>Favoritos
        </button>
      </div>
      <div className="view-tools">
        <label className="sort-field">Ordenar
          <select value={sort} onChange={event => setSort(event.target.value as Sort)}>
            <option value="name">Nome</option>
            <option value="recent">Jogados recentemente</option>
            <option value="platform">Plataforma</option>
          </select>
        </label>
        <div className="segmented" role="group" aria-label="Modo de exibição">
          <button aria-label="Grade" aria-pressed={view === 'grid'} onClick={() => setView('grid')}><Glyph name="grid" size={16}/></button>
          <button aria-label="Lista" aria-pressed={view === 'list'} onClick={() => setView('list')}><Glyph name="list" size={16}/></button>
        </div>
      </div>
    </div>

    {games.length === 0 ? <div className="empty-library">
      <Glyph name={favoritesOnly ? 'star' : 'library'} size={28}/>
      <h2>{term ? 'Nenhum resultado' : favoritesOnly ? 'Nenhum favorito ainda' : 'Nenhum jogo encontrado'}</h2>
      <p>{term ? 'Tente outro nome ou altere o filtro.'
        : favoritesOnly ? 'Abra os detalhes de um jogo e toque na estrela para guardá-lo aqui.'
        : filter === 'pc' ? 'Adicione as pastas dos jogos de PC em Configurações.'
        : 'Abra um arquivo pelo botão Adicionar jogos ou adicione uma pasta de jogos em Configurações.'}</p>
      {!term && !favoritesOnly && <button className="button quiet" onClick={openSettings}>Configurar pastas</button>}
    </div> : view === 'grid' ? <ul className="cover-grid" aria-label="Jogos">
      {games.map(game => <li key={game.id} className="cover-card">
        <button className="cover-button" onClick={() => openDetails(game)} aria-label={'Detalhes de ' + game.name}>
          <GameCover game={game} favorite={isFavorite(state, game)}/>
        </button>
        <div className="cover-play">{playButton(game, true)}</div>
        <div className="cover-caption">
          <strong title={game.name}>{game.name}</strong>
          <span>{gameDetail(game)}</span>
        </div>
      </li>)}
    </ul> : <div className="game-table" role="table" aria-label="Jogos">
      <div className="game-table-head" role="row">
        <span role="columnheader"><span className="sr-only">Capa</span></span>
        <span role="columnheader">Jogo</span><span role="columnheader">Plataforma</span>
        <span role="columnheader">Formato</span><span role="columnheader">Última vez</span>
        <span role="columnheader"><span className="sr-only">Ações</span></span>
      </div>
      {games.map(game => <div className="game-table-row" role="row" key={game.id}>
        <span role="cell"><GameCover game={game} size="small"/></span>
        <span role="cell"><button className="row-title" onClick={() => openDetails(game)} title={game.path}>
          {isFavorite(state, game) && <Glyph name="star" size={13} filled/>}{game.name}
        </button></span>
        <span role="cell" className={'platform-text-' + game.console}>{platformNames[game.console]}</span>
        <span role="cell">{gameDetail(game)}</span>
        <span role="cell">{relativeTime(lastPlayed(state, game))}</span>
        <span role="cell">{playButton(game)}</span>
      </div>)}
    </div>}
  </>;
}
