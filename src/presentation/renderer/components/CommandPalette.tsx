import { useEffect, useRef, useState } from 'react';
import type { KeyboardEvent as ReactKeyboardEvent } from 'react';
import type { LibraryGame } from '../../../domain/games';
import type { Snapshot } from '../../../shared/desktop-api';
import { canPlay, platformNames, recentGames, relativeTime } from '../app/games';
import { GameCover } from './GameCover';
import { Glyph } from './Glyph';
import type { GlyphName } from './Glyph';

export interface PaletteAction {
  id: string;
  label: string;
  icon: GlyphName;
  keywords?: string;
  shortcut?: string;
  disabled?: boolean;
  run: () => void;
}

type Item =
  | { kind: 'game'; key: string; game: LibraryGame; disabled: boolean }
  | { kind: 'action'; key: string; action: PaletteAction; disabled: boolean };

const normalize = (text: string) => text.toLocaleLowerCase('pt-BR').normalize('NFD').replace(/[\u0300-\u036f]/g, '');

export function CommandPalette({ state, disabled, actions, close, play, openDetails }: {
  state: Snapshot; disabled: boolean; actions: PaletteAction[]; close: () => void;
  play: (game: LibraryGame) => void; openDetails: (game: LibraryGame) => void;
}) {
  const [query, setQuery] = useState('');
  const [active, setActive] = useState(0);
  const input = useRef<HTMLInputElement>(null);
  const list = useRef<HTMLDivElement>(null);
  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null;
    input.current?.focus();
    return () => previous?.focus?.();
  }, []);

  const term = normalize(query.trim());
  const recent = recentGames(state, 5);
  const gameMatches = term
    ? state.games.filter(game => normalize(game.name).includes(term))
      .sort((left, right) => Number(!normalize(left.name).startsWith(term)) - Number(!normalize(right.name).startsWith(term)))
    : recent;
  const actionMatches = actions.filter(action => !term || normalize(action.label + ' ' + (action.keywords ?? '')).includes(term));
  const items: Item[] = [
    ...gameMatches.slice(0, 6).map(game => ({
      kind: 'game' as const, key: game.id, game, disabled: disabled || !canPlay(state, game),
    })),
    ...actionMatches.slice(0, term ? 6 : 8).map(action => ({
      kind: 'action' as const, key: action.id, action, disabled: !!action.disabled,
    })),
  ];
  const current = Math.min(active, Math.max(0, items.length - 1));
  const gameCount = items.filter(item => item.kind === 'game').length;

  useEffect(() => setActive(0), [query]);
  useEffect(() => {
    list.current?.querySelector<HTMLElement>('[data-active="true"]')?.scrollIntoView({ block: 'nearest' });
  }, [current]);

  const choose = (item: Item | undefined, details = false) => {
    if (!item) return;
    if (item.kind === 'game') {
      close();
      if (details || item.disabled) openDetails(item.game);
      else play(item.game);
    } else if (!item.disabled) {
      close();
      item.action.run();
    }
  };

  const onKeyDown = (event: ReactKeyboardEvent) => {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      if (items.length) setActive((current + (event.key === 'ArrowDown' ? 1 : items.length - 1)) % items.length);
    } else if (event.key === 'Enter') {
      event.preventDefault();
      choose(items[current], event.ctrlKey || event.shiftKey);
    } else if (event.key === 'Tab') {
      event.preventDefault();
      if (items[current]?.kind === 'game') choose(items[current], true);
    } else if (event.key === 'Escape') {
      event.preventDefault();
      close();
    }
  };

  return <div className="palette-layer" onKeyDown={onKeyDown}>
    <button className="palette-backdrop" aria-label="Fechar busca" tabIndex={-1} onClick={close}/>
    <div className="palette" role="dialog" aria-modal="true" aria-label="Busca rápida">
      <label className="palette-input">
        <Glyph name="search" size={20}/>
        <input ref={input} value={query} onChange={event => setQuery(event.target.value)} placeholder="Buscar jogos e ações…"
          role="combobox" aria-expanded="true" aria-controls="palette-list"
          aria-activedescendant={items[current] ? 'palette-' + items[current].key : undefined}/>
        <kbd>Esc</kbd>
      </label>
      <div className="palette-list" id="palette-list" role="listbox" ref={list} aria-label="Resultados">
        {items.length === 0 && <p className="palette-empty">Nada encontrado para “{query.trim()}”.</p>}
        {items.map((item, index) => <div key={item.key}>
          {index === 0 && item.kind === 'game' && <div className="palette-group">{term ? 'Jogos' : 'Recentes'}</div>}
          {index === gameCount && item.kind === 'action' && <div className="palette-group">Ações</div>}
          <div id={'palette-' + item.key} role="option" aria-selected={index === current} aria-disabled={item.disabled}
            data-active={index === current} className={'palette-item' + (item.disabled ? ' disabled' : '')}
            onMouseMove={() => index !== current && setActive(index)} onClick={() => choose(item)}>
            {item.kind === 'game' ? <>
              <GameCover game={item.game} size="small"/>
              <div className="palette-text"><strong>{item.game.name}</strong>
                <span>{platformNames[item.game.console]} · {relativeTime(state.settings.playStats[item.game.id]?.lastPlayed ?? 0)}</span></div>
              {index === current && <span className="palette-hint">{item.disabled ? 'Enter: detalhes' : 'Enter: jogar · Tab: detalhes'}</span>}
            </> : <>
              <span className="palette-icon"><Glyph name={item.action.icon} size={16}/></span>
              <div className="palette-text"><strong>{item.action.label}</strong></div>
              {item.action.shortcut && <kbd>{item.action.shortcut}</kbd>}
            </>}
          </div>
        </div>)}
      </div>
      <footer className="palette-footer">
        <span><kbd>↑</kbd> <kbd>↓</kbd> navegar</span><span><kbd>Enter</kbd> abrir</span><span><kbd>Tab</kbd> detalhes</span>
      </footer>
    </div>
  </div>;
}
