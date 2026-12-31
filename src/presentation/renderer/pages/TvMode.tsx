import Casino from '@mui/icons-material/Casino';
import Close from '@mui/icons-material/Close';
import DarkModeOutlined from '@mui/icons-material/DarkModeOutlined';
import HistoryOutlined from '@mui/icons-material/HistoryOutlined';
import InsertDriveFileOutlined from '@mui/icons-material/InsertDriveFileOutlined';
import LightModeOutlined from '@mui/icons-material/LightModeOutlined';
import Logout from '@mui/icons-material/Logout';
import MenuIcon from '@mui/icons-material/Menu';
import PowerSettingsNew from '@mui/icons-material/PowerSettingsNew';
import Refresh from '@mui/icons-material/Refresh';
import Search from '@mui/icons-material/Search';
import SettingsOutlined from '@mui/icons-material/SettingsOutlined';
import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import ButtonBase from '@mui/material/ButtonBase';
import Typography from '@mui/material/Typography';
import { memo, useCallback, useEffect, useRef, useState } from 'react';
import type { Ref } from 'react';
import type { LibraryGame } from '../../../domain/games';
import type { DesktopApi, Snapshot } from '../../../shared/desktop-api';
import { canPlay, duration, isFavorite, platformNames, relativeTime, stateTime, unavailableReason } from '../app/games';
import { jumpPosition, tvShelves } from '../app/tvShelves';
import type { Shelf } from '../app/tvShelves';
import { GameCover } from '../components/GameCover';
import { PadButton, PadKey } from '../components/PadHints';
import { TvOptions } from '../components/TvOptions';
import type { TvOption } from '../components/TvOptions';
import { TvSearch } from '../components/TvSearch';
import type { Run } from '../integration/useDesktopState';
import type { SavedState } from '../../../domain/session';
import { useTvInput } from '../integration/useTvInput';
import type { Appearance } from '../theme/appearance';

type Overlay = { kind: 'menu' | 'search' | 'shutdown' | 'preview' } | { kind: 'unavailable'; game: LibraryGame }
  | { kind: 'states'; game: LibraryGame; states: SavedState[] };

// Holding a direction changes the selection many times per second, so only the covers involved render again.
const ShelfItem = memo(function ShelfItem({ game, favorite, active, index, choose, ref }: {
  game: LibraryGame; favorite: boolean; active: boolean; index: number; choose: (index: number) => void; ref?: Ref<HTMLLIElement>;
}) {
  return <Box component="li" ref={ref} sx={{
    flex: 'none', width: active ? 'clamp(190px, 17vw, 240px)' : 'clamp(120px, 11vw, 160px)', transition: 'width .2s ease',
    '& .cover': active ? { outline: '4px solid', outlineColor: 'text.primary', outlineOffset: 4, boxShadow: 12 } : { opacity: .78 },
  }}>
    <ButtonBase tabIndex={-1} aria-label={game.name} sx={{ width: '100%', borderRadius: '16px' }} onClick={() => choose(index)}>
      <GameCover game={game} favorite={favorite} size={active ? 'large' : 'normal'}/>
    </ButtonBase>
  </Box>;
});

export function TvMode({ state, notice, busy, refreshing, desktop, run, play, refresh, exit, openSettings, choosePcExecutable, toggleFavorite, appearance }: {
  state: Snapshot; notice: string; busy: boolean; refreshing: boolean; desktop?: DesktopApi; run: Run;
  play: (game: LibraryGame, stateId?: string) => void; refresh: () => void; exit: () => void; openSettings: () => void;
  choosePcExecutable: (id: string) => void; toggleFavorite?: (game: LibraryGame) => void; appearance: Appearance;
}) {
  const shelves = tvShelves(state);
  const [shelfId, setShelfId] = useState<Shelf['id'] | null>(null);
  const [positions, setPositions] = useState<Record<string, number>>({});
  const [overlay, setOverlay] = useState<Overlay | null>(null);
  const shelfIndex = Math.max(0, shelves.findIndex(item => item.id === shelfId));
  const shelf = shelves[shelfIndex] as Shelf | undefined;
  const position = shelf ? Math.min(positions[shelf.id] ?? 0, shelf.games.length - 1) : 0;
  const game = shelf?.games[position];
  const unavailable = game && unavailableReason(state, game);
  const selected = useRef<HTMLLIElement>(null);
  const currentTab = useRef<HTMLButtonElement>(null);
  const lastMove = useRef(0);
  // Leaving by accident would be easy when the app always opens here, so Back offers the menu first.
  const backOpensMenu = state.settings.startMode === 'tv';

  const close = () => setOverlay(null);
  const moveTo = (next: number) => { if (shelf) setPositions({ ...positions, [shelf.id]: next }); };
  const reveal = (target: LibraryGame) => {
    setShelfId('all');
    setPositions({ ...positions, all: state.games.findIndex(item => item.id === target.id) });
    close();
  };
  const start = (target: LibraryGame) => {
    if (!canPlay(state, target)) setOverlay({ kind: 'unavailable', game: target });
    else if (!desktop) setOverlay({ kind: 'preview' });
    else if (!busy) play(target);
  };

  useTvInput(!overlay, command => {
    if (overlay) return;
    if (command === 'menu' || command === 'back' && backOpensMenu) return setOverlay({ kind: 'menu' });
    if (command === 'back') return exit();
    if (!shelf || !game) return;
    if (command === 'previous' || command === 'next') {
      setShelfId(shelves[(shelfIndex + (command === 'next' ? 1 : shelves.length - 1)) % shelves.length].id);
    } else if (command === 'left' || command === 'right') {
      moveTo(Math.max(0, Math.min(shelf.games.length - 1, position + (command === 'right' ? 1 : -1))));
    } else if (command === 'letter-previous' || command === 'letter-next') {
      moveTo(jumpPosition(shelf, position, command === 'letter-next' ? 1 : -1));
    } else if (command === 'play') start(game);
    else if (command === 'favorite' && !busy) toggleFavorite?.(game);
  });

  const onChoose = useRef<(index: number) => void>(() => {});
  onChoose.current = index => index === position && game ? start(game) : moveTo(index);
  const choose = useCallback((index: number) => onChoose.current(index), []);

  useEffect(() => {
    // Smooth scrolling would fall behind while a direction is held.
    const now = performance.now();
    const behavior = now - lastMove.current < 200 ? 'instant' : 'smooth';
    lastMove.current = now;
    selected.current?.scrollIntoView({ block: 'nearest', inline: 'center', behavior });
  }, [shelf?.id, position]);
  useEffect(() => {
    // Chromium returns a promise here, which React would take for a cleanup function.
    currentTab.current?.scrollIntoView({ block: 'nearest', inline: 'nearest' });
  }, [shelf?.id]);

  const surprise = () => {
    const playable = state.games.filter(item => canPlay(state, item) && item !== game);
    if (playable.length) reveal(playable[Math.floor(Math.random() * playable.length)]);
  };
  const openStates = (target: LibraryGame) => run(async () => setOverlay({ kind: 'states', game: target, states: await desktop!.savedStates(target.id) }));
  const light = appearance.mode === 'light';
  const menu: TvOption[] = [
    ...(game && game.console !== 'pc' ? [{ id: 'states', label: 'Estados salvos deste jogo', icon: HistoryOutlined, disabled: !desktop || busy || !!unavailable, run: () => openStates(game) }] : []),
    { id: 'search', label: 'Buscar jogo', icon: Search, disabled: !state.games.length, run: () => setOverlay({ kind: 'search' }) },
    { id: 'surprise', label: 'Surpreenda-me', icon: Casino, disabled: !state.games.some(item => canPlay(state, item) && item !== game), run: surprise },
    { id: 'refresh', label: refreshing ? 'Atualizando a biblioteca…' : 'Atualizar a biblioteca', icon: Refresh, disabled: !desktop, run: refresh },
    { id: 'mode', label: light ? 'Mudar para o modo escuro' : 'Mudar para o modo claro', icon: light ? DarkModeOutlined : LightModeOutlined,
      run: () => appearance.setMode(light ? 'dark' : 'light') },
    { id: 'settings', label: 'Abrir as Configurações', icon: SettingsOutlined, run: openSettings },
    { id: 'exit', label: 'Sair do Modo TV', icon: Logout, run: exit },
    { id: 'quit', label: 'Fechar o EmulaGames', icon: Close, disabled: !desktop, run: () => run(() => desktop!.quit()) },
    { id: 'shutdown', label: 'Desligar o computador', icon: PowerSettingsNew, disabled: !desktop, run: () => setOverlay({ kind: 'shutdown' }) },
  ];
  const dismiss: TvOption = { id: 'close', label: 'Voltar', icon: Close, run: close };
  const stats = game && state.settings.playStats[game.id];

  return <Box role="application" aria-label="Modo TV" sx={{
    position: 'relative', isolation: 'isolate', height: '100vh', overflow: 'hidden', userSelect: 'none',
  }}>
    <Box inert={!!overlay} sx={{ display: 'flex', flexDirection: 'column', height: '100%' }}>
      <Box aria-hidden="true" sx={theme => ({
        position: 'absolute', zIndex: -1, right: '-12vw', top: '-26vh', width: '62vw', aspectRatio: '1', borderRadius: '50%', opacity: .28,
        border: '9vw solid ' + (game ? theme.palette.tones[game.console].glow : theme.palette.primary.main), transition: 'border-color .3s ease',
      })}/>
      <Box component="header" className="tv-header" sx={{ display: 'flex', alignItems: 'center', gap: 2.5, px: '5vw', pt: 3.75 }}>
        <PadKey>LB</PadKey>
        <Box component="nav" aria-label="Prateleiras" sx={{ display: 'flex', gap: .75, minWidth: 0, overflow: 'auto', scrollbarWidth: 'none' }}>
          {shelves.map(item => <Button key={item.id} color="inherit" ref={item === shelf ? currentTab : undefined} aria-current={item === shelf ? 'true' : undefined}
            onClick={() => setShelfId(item.id)} sx={{
              flex: 'none', px: 1.75, borderRadius: 0, borderBottom: 3, borderColor: item === shelf ? 'primary.main' : 'transparent',
              color: item === shelf ? 'text.primary' : 'text.secondary', fontSize: 19,
            }}>{item.label}</Button>)}
        </Box>
        <PadKey>RB</PadKey>
        <Button variant="outlined" color="inherit" startIcon={<MenuIcon/>} onClick={() => setOverlay({ kind: 'menu' })} sx={{ flex: 'none', ml: 'auto', bgcolor: 'background.paper' }}>Menu</Button>
      </Box>
      {notice && <Alert severity="error" sx={{ mx: '5vw', mt: 2.25, fontSize: 16 }}>{notice}</Alert>}

      {shelf && game ? <>
        <Box component="section" aria-live="polite" sx={{ maxWidth: 720, px: '5vw', pt: '6vh' }}>
          <Typography variant="overline" sx={{ color: 'primary.main' }}>{platformNames[game.console]} · {position + 1} de {shelf.games.length}</Typography>
          <Typography component="h1" sx={{ mt: 1, fontSize: 'clamp(36px, 5vw, 64px)', fontWeight: 700, letterSpacing: '-.04em', lineHeight: 1.02 }}>{game.name}</Typography>
          <Typography sx={{ mt: 1.75, color: 'text.secondary', fontSize: 18 }}>
            {stats ? duration(stats.seconds) + ' jogados · ' + relativeTime(stats.lastPlayed) : 'Ainda não jogado'}
            {isFavorite(state, game) && ' · Favorito'}
          </Typography>
          {unavailable && <Typography sx={{ mt: 1, color: 'error.main', fontSize: 18, fontWeight: 600 }}>
            {game.console === 'pc' ? 'Executável não definido' : 'Emulador não encontrado'}
          </Typography>}
        </Box>
        <Box component="ul" sx={{
          display: 'flex', alignItems: 'flex-end', gap: 2.75, m: 0, mt: 'auto', px: '5vw', pt: 5, pb: 4.25, overflowX: 'auto', scrollbarWidth: 'none', listStyle: 'none',
        }}>
          {shelf.games.map((item, index) => <ShelfItem key={item.id} game={item} favorite={isFavorite(state, item)} index={index}
            active={index === position} choose={choose} ref={index === position ? selected : undefined}/>)}
        </Box>
      </> : <Box component="section" sx={{ flex: 1, px: '5vw', pt: '6vh' }}>
        <Typography component="h1" sx={{ fontSize: 'clamp(36px, 5vw, 64px)', fontWeight: 700, letterSpacing: '-.04em', lineHeight: 1.02 }}>Nenhum jogo na biblioteca</Typography>
        <Typography sx={{ mt: 1.75, color: 'text.secondary', fontSize: 18 }}>Adicione pastas de jogos em Configurações para usar o Modo TV.</Typography>
      </Box>}

      <Box component="footer" sx={{
        display: 'flex', alignItems: 'center', columnGap: 4, rowGap: 1, flexWrap: 'wrap', px: '5vw', py: 2.5, borderTop: 1, borderColor: 'divider', bgcolor: 'background.paper', fontSize: 15,
      }}>
        <PadButton letter="A" color="success">Jogar</PadButton>
        <PadButton letter="Y" color="warning">Favoritar</PadButton>
        {!backOpensMenu && <PadButton letter="B" color="error">Sair</PadButton>}
        <Box component="span" sx={{ display: 'inline-flex', alignItems: 'center', gap: 1.25 }}><PadKey>LT</PadKey><PadKey>RT</PadKey>Pular letra</Box>
        <Box component="span" sx={{ display: 'inline-flex', alignItems: 'center', gap: 1.25 }}><PadKey>Start</PadKey>Menu</Box>
        <Box component="span" sx={{ ml: 'auto', color: 'text.secondary', fontSize: 13 }}>Teclado: ← → navegar · Q / E prateleira · A / D letra · Enter jogar · F favoritar · M menu</Box>
      </Box>
    </Box>

    {overlay?.kind === 'menu' && <TvOptions title="Menu" options={menu} close={close}/>}
    {overlay?.kind === 'search' && <TvSearch games={state.games} select={reveal} close={close}/>}
    {overlay?.kind === 'shutdown' && <TvOptions key="shutdown" title="Desligar o computador?" description="Os outros programas abertos também serão fechados." close={close} options={[
      { ...dismiss, label: 'Cancelar' },
      { id: 'confirm', label: 'Desligar', icon: PowerSettingsNew, run: () => { close(); run(() => desktop!.shutdownComputer()); } },
    ]}/>}
    {overlay?.kind === 'states' && <TvOptions key="states" title="Estados salvos" close={close}
      description={overlay.states.length ? overlay.game.name : 'Nenhum estado salvo deste jogo. Durante o jogo, use o atalho de salvar no teclado ou no controle.'} options={[
        ...overlay.states.map(({ id, image }) => ({ id, label: stateTime(id), icon: HistoryOutlined, image, run: () => { close(); play(overlay.game, id); } })),
        dismiss,
      ]}/>}
    {overlay?.kind === 'preview' && <TvOptions title="Prévia Web" description="Abra o EmulaGames no Windows para iniciar os jogos." options={[dismiss]} close={close}/>}
    {overlay?.kind === 'unavailable' && <TvOptions title="Não é possível abrir o jogo" description={unavailableReason(state, overlay.game) ?? undefined} close={close} options={[
      ...(overlay.game.console === 'pc'
        ? [{ id: 'executable', label: 'Selecionar o executável', icon: InsertDriveFileOutlined, disabled: !desktop || busy, run: () => { close(); choosePcExecutable(overlay.game.id); } }]
        : [{ id: 'settings', label: 'Abrir as Configurações', icon: SettingsOutlined, run: openSettings }]),
      dismiss,
    ]}/>}
  </Box>;
}
