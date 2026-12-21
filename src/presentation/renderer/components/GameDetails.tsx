import { useEffect, useRef } from 'react';
import type { LibraryGame } from '../../../domain/games';
import type { Snapshot } from '../../../shared/desktop-api';
import { canPlay, duration, emulatorOf, gameDetail, isFavorite, platformNames, relativeTime } from '../app/games';
import { GameCover } from './GameCover';
import { Glyph } from './Glyph';

export function GameDetails({ game, state, disabled, pcDisabled, close, play, toggleFavorite, showInFolder, choosePcExecutable }: {
  game: LibraryGame; state: Snapshot; disabled: boolean; pcDisabled: boolean; close: () => void;
  play: (game: LibraryGame) => void; toggleFavorite?: (game: LibraryGame) => void;
  showInFolder?: (game: LibraryGame) => void; choosePcExecutable: (id: string) => void;
}) {
  const panel = useRef<HTMLElement>(null);
  const favorite = isFavorite(state, game);
  const stats = state.settings.playStats[game.id];
  const playable = canPlay(state, game);

  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null;
    panel.current?.querySelector<HTMLElement>('.details-play')?.focus();
    const onKey = (event: KeyboardEvent) => { if (event.key === 'Escape') close(); };
    window.addEventListener('keydown', onKey);
    return () => { window.removeEventListener('keydown', onKey); previous?.focus?.(); };
  }, [game.id]);

  return <div className="details-layer">
    <button className="details-backdrop" aria-label="Fechar detalhes" tabIndex={-1} onClick={close}/>
    <aside className="details-panel" ref={panel} role="dialog" aria-modal="true" aria-labelledby="details-title">
      <div className={'details-banner ' + game.console}>
        <GameCover game={game} size="large"/>
        <div className="details-banner-actions">
          {toggleFavorite && <button className={'icon-button' + (favorite ? ' favorite' : '')} aria-pressed={favorite}
            aria-label={favorite ? 'Remover dos favoritos' : 'Adicionar aos favoritos'} onClick={() => toggleFavorite(game)}>
            <Glyph name="star" filled={favorite}/>
          </button>}
          <button className="icon-button" aria-label="Fechar" onClick={close}><Glyph name="close"/></button>
        </div>
      </div>
      <div className="details-body">
        <div>
          <span className={'system-pill ' + game.console}>{platformNames[game.console]} · {emulatorOf(game.console)}</span>
          <h2 id="details-title">{game.name}</h2>
        </div>
        <div className="details-actions">
          <button className="button primary details-play" disabled={disabled || !playable} onClick={() => play(game)}>
            <Glyph name="play" size={15} filled/>Jogar
          </button>
          {game.console === 'pc' && <button className="button quiet" disabled={pcDisabled} onClick={() => choosePcExecutable(game.id)}>
            {game.executable ? 'Trocar executável' : 'Selecionar executável'}
          </button>}
        </div>
        {!playable && <p className="details-warning">{game.console === 'pc'
          ? 'Selecione o executável deste jogo para poder abri-lo.'
          : platformNames[game.console] + ': o emulador não foi encontrado. Confira em Configurações.'}</p>}
        <dl className="details-facts">
          <div><dt>Tempo jogado</dt><dd>{duration(stats?.seconds ?? 0)}</dd></div>
          <div><dt>Última sessão</dt><dd>{relativeTime(stats?.lastPlayed ?? 0)}</dd></div>
          <div><dt>{game.console === 'pc' ? 'Executável' : 'Formato'}</dt><dd>{gameDetail(game)}</dd></div>
          <div><dt>{game.console === 'pc' ? 'Pasta' : 'Arquivo'}</dt><dd className="path" title={game.path}>{game.path}</dd></div>
        </dl>
        {showInFolder && <button className="text-action" onClick={() => showInFolder(game)}>
          <Glyph name="folder" size={16}/>Mostrar no Explorador
        </button>}
      </div>
    </aside>
  </div>;
}
