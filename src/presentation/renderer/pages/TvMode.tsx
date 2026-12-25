import Close from '@mui/icons-material/Close';
import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import ButtonBase from '@mui/material/ButtonBase';
import Typography from '@mui/material/Typography';
import type { ReactNode } from 'react';
import { useEffect, useRef, useState } from 'react';
import { platformIds } from '../../../domain/games';
import type { LibraryGame, PlatformId } from '../../../domain/games';
import type { Snapshot } from '../../../shared/desktop-api';
import { canPlay, duration, isFavorite, platformNames, recentGames, relativeTime } from '../app/games';
import { GameCover } from '../components/GameCover';
import { createGamepadReader, keyCommand } from '../integration/tvInput';
import type { TvCommand } from '../integration/tvInput';

type Shelf = { id: 'recent' | PlatformId; label: string; games: LibraryGame[] };

function PadButton({ letter, color, children }: { letter: string; color: 'success' | 'warning' | 'error'; children: ReactNode }) {
  return <Box component="span" sx={{ display: 'inline-flex', alignItems: 'center', gap: 1.25 }}>
    <Box component="b" sx={{ display: 'grid', placeItems: 'center', width: 28, height: 28, borderRadius: '50%', bgcolor: color + '.main', color: color + '.contrastText', fontSize: 12 }}>{letter}</Box>
    {children}
  </Box>;
}

function ShoulderHint({ children }: { children: ReactNode }) {
  return <Box component="span" sx={{ px: 1.1, py: .4, borderRadius: '6px', bgcolor: 'action.selected', color: 'text.secondary', fontSize: 12, fontWeight: 800 }}>{children}</Box>;
}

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

  return <Box role="application" aria-label="Modo TV" sx={{
    position: 'relative', isolation: 'isolate', display: 'flex', flexDirection: 'column', height: '100vh', overflow: 'hidden', userSelect: 'none',
  }}>
    <Box aria-hidden="true" sx={theme => ({
      position: 'absolute', zIndex: -1, right: '-12vw', top: '-26vh', width: '62vw', aspectRatio: '1', borderRadius: '50%', opacity: .28,
      border: '9vw solid ' + (game ? theme.palette.tones[game.console].glow : theme.palette.primary.main), transition: 'border-color .3s ease',
    })}/>
    <Box component="header" className="tv-header" sx={{ display: 'flex', alignItems: 'center', gap: 2.5, px: '5vw', pt: 3.75 }}>
      <ShoulderHint>LB</ShoulderHint>
      <Box component="nav" aria-label="Prateleiras" sx={{ display: 'flex', gap: .75, overflow: 'auto' }}>
        {shelves.map((item, index) => <Button key={item.id} color="inherit" aria-current={item === shelf ? 'true' : undefined}
          onClick={() => setShelfIndex(index)} sx={{
            flex: 'none', px: 1.75, borderRadius: 0, borderBottom: 3, borderColor: item === shelf ? 'primary.main' : 'transparent',
            color: item === shelf ? 'text.primary' : 'text.secondary', fontSize: 19,
          }}>{item.label}</Button>)}
      </Box>
      <ShoulderHint>RB</ShoulderHint>
      <Button variant="outlined" color="inherit" startIcon={<Close/>} onClick={exit} sx={{ ml: 'auto', bgcolor: 'background.paper' }}>Sair do Modo TV</Button>
    </Box>
    {notice && <Alert severity="error" sx={{ mx: '5vw', mt: 2.25, fontSize: 16 }}>{notice}</Alert>}

    {game ? <>
      <Box component="section" aria-live="polite" sx={{ maxWidth: 720, px: '5vw', pt: '6vh' }}>
        <Typography variant="overline" sx={{ color: 'primary.main' }}>{platformNames[game.console]} · {position + 1} de {shelf.games.length}</Typography>
        <Typography component="h1" sx={{ mt: 1, fontSize: 'clamp(36px, 5vw, 64px)', fontWeight: 700, letterSpacing: '-.04em', lineHeight: 1.02 }}>{game.name}</Typography>
        <Typography sx={{ mt: 1.75, color: 'text.secondary', fontSize: 18 }}>
          {stats ? duration(stats.seconds) + ' jogados · ' + relativeTime(stats.lastPlayed) : 'Ainda não jogado'}
          {isFavorite(state, game) && ' · Favorito'}
        </Typography>
      </Box>
      <Box component="ul" sx={{
        display: 'flex', alignItems: 'flex-end', gap: 2.75, m: 0, mt: 'auto', px: '5vw', pt: 5, pb: 4.25, overflowX: 'auto', scrollbarWidth: 'none', listStyle: 'none',
      }}>
        {shelf.games.map((item, index) => {
          const active = index === position;
          return <Box component="li" key={item.id} ref={active ? selected : undefined} sx={{
            flex: 'none', width: active ? 'clamp(190px, 17vw, 240px)' : 'clamp(120px, 11vw, 160px)', transition: 'width .2s ease',
            '& .cover': active ? { outline: '4px solid', outlineColor: 'text.primary', outlineOffset: 4, boxShadow: 12 } : { opacity: .78 },
          }}>
            <ButtonBase tabIndex={-1} aria-label={item.name} sx={{ width: '100%', borderRadius: '16px' }}
              onClick={() => active ? handler.current('play') : setPositions({ ...positions, [shelf.id]: index })}>
              <GameCover game={item} favorite={isFavorite(state, item)} size={active ? 'large' : 'normal'}/>
            </ButtonBase>
          </Box>;
        })}
      </Box>
    </> : <Box component="section" sx={{ flex: 1, px: '5vw', pt: '6vh' }}>
      <Typography component="h1" sx={{ fontSize: 'clamp(36px, 5vw, 64px)', fontWeight: 700, letterSpacing: '-.04em', lineHeight: 1.02 }}>Nenhum jogo na biblioteca</Typography>
      <Typography sx={{ mt: 1.75, color: 'text.secondary', fontSize: 18 }}>Adicione pastas de jogos em Configurações para usar o Modo TV.</Typography>
    </Box>}

    <Box component="footer" sx={{
      display: 'flex', alignItems: 'center', gap: 4, flexWrap: 'wrap', px: '5vw', py: 2.5, borderTop: 1, borderColor: 'divider', bgcolor: 'background.paper', fontSize: 15,
    }}>
      <PadButton letter="A" color="success">Jogar</PadButton>
      <PadButton letter="Y" color="warning">Favoritar</PadButton>
      <PadButton letter="B" color="error">Voltar</PadButton>
      <Box component="span" sx={{ ml: 'auto', color: 'text.secondary', fontSize: 13 }}>Teclado: ← → navegar · Q / E trocar prateleira · Enter jogar · F favoritar · Esc sair</Box>
    </Box>
  </Box>;
}
