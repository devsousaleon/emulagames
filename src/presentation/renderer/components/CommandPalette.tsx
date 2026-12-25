import Search from '@mui/icons-material/Search';
import Box from '@mui/material/Box';
import Dialog from '@mui/material/Dialog';
import InputBase from '@mui/material/InputBase';
import Typography from '@mui/material/Typography';
import type { SvgIconComponent } from '@mui/icons-material';
import { useEffect, useRef, useState } from 'react';
import type { KeyboardEvent as ReactKeyboardEvent } from 'react';
import type { LibraryGame } from '../../../domain/games';
import type { Snapshot } from '../../../shared/desktop-api';
import { canPlay, platformNames, recentGames, relativeTime } from '../app/games';
import { GameCover } from './GameCover';
import { KeyHint } from './Marks';

export interface PaletteAction {
  id: string;
  label: string;
  icon: SvgIconComponent;
  keywords?: string;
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
  const list = useRef<HTMLDivElement>(null);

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
    }
  };

  return <Dialog open onClose={close} onKeyDown={onKeyDown} aria-label="Busca rápida" fullWidth maxWidth={false} slotProps={{
    container: { sx: { alignItems: 'flex-start' } },
    paper: { variant: 'outlined', sx: { maxWidth: 640, mt: '12vh', borderRadius: '18px' } },
  }}>
    <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.5, height: 60, flex: 'none', px: 2.5, borderBottom: 1, borderColor: 'divider' }}>
      <Search color="primary"/>
      <InputBase autoFocus fullWidth value={query} onChange={event => setQuery(event.target.value)} placeholder="Buscar jogos e ações…"
        sx={{ fontSize: 17 }} inputProps={{
          role: 'combobox', 'aria-label': 'Buscar jogos e ações', 'aria-expanded': true, 'aria-controls': 'palette-list',
          'aria-activedescendant': items[current] ? 'palette-' + items[current].key : undefined,
        }}/>
      <KeyHint>Esc</KeyHint>
    </Box>
    <Box id="palette-list" role="listbox" ref={list} aria-label="Resultados" sx={{ maxHeight: 'min(430px, 60vh)', overflow: 'auto', p: 1 }}>
      {items.length === 0 && <Typography variant="body2" sx={{ py: 3, color: 'text.secondary', textAlign: 'center' }}>Nada encontrado para “{query.trim()}”.</Typography>}
      {items.map((item, index) => {
        const group = index === 0 && item.kind === 'game' ? term ? 'Jogos' : 'Recentes'
          : index === gameCount && item.kind === 'action' ? 'Ações' : '';
        const ActionIcon = item.kind === 'action' ? item.action.icon : null;
        return <div key={item.key}>
          {group && <Typography component="div" variant="overline" sx={{ px: 1.5, pt: 1, color: 'text.secondary', fontSize: 11 }}>{group}</Typography>}
          <Box id={'palette-' + item.key} role="option" aria-selected={index === current} aria-disabled={item.disabled}
            data-active={index === current} onMouseMove={() => index !== current && setActive(index)} onClick={() => choose(item)} sx={{
              display: 'flex', alignItems: 'center', gap: 1.5, minHeight: 48, px: 1.5, py: .75, borderRadius: '10px', cursor: 'pointer',
              bgcolor: index === current ? 'action.selected' : undefined, opacity: item.disabled ? .5 : 1,
            }}>
            {item.kind === 'game' ? <GameCover game={item.game} size="small"/>
              : ActionIcon && <Box sx={{ display: 'grid', placeItems: 'center', width: 34, height: 34, borderRadius: '8px', bgcolor: 'action.hover', color: 'primary.main' }}>
                <ActionIcon sx={{ fontSize: 18 }}/>
              </Box>}
            <Box sx={{ flex: 1, minWidth: 0 }}>
              <Typography noWrap sx={{ fontWeight: 600 }}>{item.kind === 'game' ? item.game.name : item.action.label}</Typography>
              {item.kind === 'game' && <Typography variant="caption" sx={{ color: 'text.secondary' }}>
                {platformNames[item.game.console]} · {relativeTime(state.settings.playStats[item.game.id]?.lastPlayed ?? 0)}
              </Typography>}
            </Box>
            {item.kind === 'game' && index === current && <Typography variant="caption" noWrap sx={{ color: 'text.secondary' }}>
              {item.disabled ? 'Enter: detalhes' : 'Enter: jogar · Tab: detalhes'}
            </Typography>}
          </Box>
        </div>;
      })}
    </Box>
    <Box component="footer" sx={{ display: 'flex', gap: 2.25, px: 2.5, py: 1.25, borderTop: 1, borderColor: 'divider', color: 'text.secondary', fontSize: 12 }}>
      <span><KeyHint>↑</KeyHint> <KeyHint>↓</KeyHint> navegar</span><span><KeyHint>Enter</KeyHint> abrir</span><span><KeyHint>Tab</KeyHint> detalhes</span>
    </Box>
  </Dialog>;
}
