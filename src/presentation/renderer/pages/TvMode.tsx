import { useEffect, useRef, useState } from 'react';
import { platformIds } from '../../../domain/games';
import type { LibraryGame, PlatformId } from '../../../domain/games';
import type { Snapshot } from '../../../shared/desktop-api';
import { canPlay, duration, isFavorite, platformNames, recentGames, relativeTime } from '../app/games';
import { GameCover } from '../components/GameCover';
import { Glyph } from '../components/Glyph';
import { createGamepadReader, keyCommand } from '../integration/tvInput';
import type { TvCommand } from '../integration/tvInput';

type Shelf = { id: 'recent' | PlatformId; label: string; games: LibraryGame[] };

export function TvMode({ state, notice, disabled, play, exit, toggleFavorite }: {
  state: Snapshot; notice: string; disabled: boolean; play: (game: LibraryGame) => void; exit: () => void;
  toggleFavorite?: (game: LibraryGame) => void;
}) {
  const recent = recentGames(state, 12);
  const shelves: Shelf[] = [
    ...(recent.length ? [{ id: 'recent' as const, label: 'Recentes', games: recent }] : []),
    ...platformIds
      .map(id => ({ id, label: platformNames[id], games: state.games.filter(game => game.console === id) }))
      .filter(shelf => shelf.games.length),
  ];
  const [shelfIndex, setShelfIndex] = useState(0);
  const [positions, setPositions] = useState<Record<string, number>>({});
  const shelf = shelves[Math.min(shelfIndex, shelves.length - 1)];
  const position = shelf ? Math.min(positions[shelf.id] ?? 0, shelf.games.length - 1) : 0;
  const game = shelf?.games[position];
  const selected = useRef<HTMLLIElement>(null);
  const handler = useRef<(command: TvCommand) => void>(() => {});

  handler.current = command => {
    if (command === 'back') return exit();
    if (!shelf) return;
    if (command === 'previous' || command === 'next') {
      setShelfIndex((shelfIndex + (command === 'next' ? 1 : shelves.length - 1)) % shelves.length);
    } else if (command === 'left' || command === 'right') {
      const next = Math.max(0, Math.min(shelf.games.length - 1, position + (command === 'right' ? 1 : -1)));
      setPositions({ ...positions, [shelf.id]: next });
    } else if (command === 'play' && game && !disabled && canPlay(state, game)) play(game);
    else if (command === 'favorite' && game) toggleFavorite?.(game);
  };

  useEffect(() => {
    selected.current?.scrollIntoView({ block: 'nearest', inline: 'center', behavior: 'smooth' });
  }, [shelf?.id, position]);

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      const button = (event.target as Element | null)?.closest?.<HTMLElement>('.tv-header button');
      const command = keyCommand(event.key, event.repeat, !!button);
      if (!command) return;
      event.preventDefault();
      // Moving through the games returns Enter to the selected game.
      if (command !== 'play' && command !== 'back') button?.blur();
      handler.current(command);
    };
    window.addEventListener('keydown', onKey);

    let frame = 0;
    const readGamepads = createGamepadReader();
    const poll = () => {
      for (const command of readGamepads(navigator.getGamepads?.() ?? [])) handler.current(command);
      frame = requestAnimationFrame(poll);
    };
    frame = requestAnimationFrame(poll);
    return () => { window.removeEventListener('keydown', onKey); cancelAnimationFrame(frame); };
  }, []);

  const stats = game && state.settings.playStats[game.id];

  return <div className={'tv-mode ' + (game?.console ?? '')} role="application" aria-label="Modo TV">
    <i className="tv-glow" aria-hidden="true"/>
    <header className="tv-header">
      <span className="tv-key-hint">LB</span>
      <nav aria-label="Prateleiras">
        {shelves.map((item, index) => <button key={item.id} className={item === shelf ? 'active' : ''}
          aria-current={item === shelf ? 'true' : undefined} onClick={() => setShelfIndex(index)}>{item.label}</button>)}
      </nav>
      <span className="tv-key-hint">RB</span>
      <button className="tv-exit" onClick={exit}><Glyph name="close" size={16}/>Sair do Modo TV</button>
    </header>
    {notice && <div className="notice error tv-notice" role="alert">{notice}</div>}

    {game ? <>
      <section className="tv-info" aria-live="polite">
        <span className="eyebrow">{platformNames[game.console]} · {position + 1} de {shelf.games.length}</span>
        <h1>{game.name}</h1>
        <p>{stats ? duration(stats.seconds) + ' jogados · ' + relativeTime(stats.lastPlayed) : 'Ainda não jogado'}
          {isFavorite(state, game) && ' · Favorito'}</p>
      </section>
      <ul className="tv-shelf">
        {shelf.games.map((item, index) => <li key={item.id} ref={index === position ? selected : undefined}
          className={index === position ? 'selected' : ''}>
          <button tabIndex={-1} onClick={() => index === position ? handler.current('play') : setPositions({ ...positions, [shelf.id]: index })}
            aria-label={item.name}>
            <GameCover game={item} favorite={isFavorite(state, item)} size={index === position ? 'large' : 'normal'}/>
          </button>
        </li>)}
      </ul>
    </> : <section className="tv-info">
      <h1>Nenhum jogo na biblioteca</h1>
      <p>Adicione pastas de jogos em Configurações para usar o Modo TV.</p>
    </section>}

    <footer className="tv-footer">
      <span><b className="pad-a">A</b>Jogar</span>
      <span><b className="pad-y">Y</b>Favoritar</span>
      <span><b className="pad-b">B</b>Voltar</span>
      <span className="tv-footer-keys">Teclado: ← → navegar · Q / E trocar prateleira · Enter jogar · F favoritar · Esc sair</span>
    </footer>
  </div>;
}
