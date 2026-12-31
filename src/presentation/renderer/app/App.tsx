import DarkModeOutlined from '@mui/icons-material/DarkModeOutlined';
import FolderOutlined from '@mui/icons-material/FolderOutlined';
import GridViewOutlined from '@mui/icons-material/GridViewOutlined';
import HomeOutlined from '@mui/icons-material/HomeOutlined';
import InsertDriveFileOutlined from '@mui/icons-material/InsertDriveFileOutlined';
import LightModeOutlined from '@mui/icons-material/LightModeOutlined';
import PlayArrow from '@mui/icons-material/PlayArrow';
import Refresh from '@mui/icons-material/Refresh';
import Search from '@mui/icons-material/Search';
import SettingsOutlined from '@mui/icons-material/SettingsOutlined';
import SmartDisplayOutlined from '@mui/icons-material/SmartDisplayOutlined';
import SportsEsportsOutlined from '@mui/icons-material/SportsEsportsOutlined';
import StarBorder from '@mui/icons-material/StarBorder';
import TvOutlined from '@mui/icons-material/TvOutlined';
import Alert from '@mui/material/Alert';
import AppBar from '@mui/material/AppBar';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import IconButton from '@mui/material/IconButton';
import Toolbar from '@mui/material/Toolbar';
import Typography from '@mui/material/Typography';
import { alpha } from '@mui/material/styles';
import useMediaQuery from '@mui/material/useMediaQuery';
import { useEffect, useRef, useState } from 'react';
import { controlsConsoles } from '../../../domain/controls';
import { systems } from '../../../domain/games';
import type { ConsoleId, Game, LibraryGame, PlatformId } from '../../../domain/games';
import type { LaunchMode, Session } from '../../../domain/session';
import { AnimatedBackground } from '../components/AnimatedBackground';
import { CommandPalette } from '../components/CommandPalette';
import type { PaletteAction } from '../components/CommandPalette';
import { GameDetails } from '../components/GameDetails';
import { GameQualityDialog } from '../components/GameQualityDialog';
import { SavedStatesDialog } from '../components/SavedStatesDialog';
import { ControlsDialog } from '../components/ControlsDialog';
import type { ControlsTarget } from '../components/ControlsDialog';
import { KeyHint } from '../components/Marks';
import { PageTransition } from '../components/PageTransition';
import { Sidebar } from '../components/Sidebar';
import type { NavTarget } from '../components/Sidebar';
import { desktop } from '../integration/desktop';
import { useDesktopState } from '../integration/useDesktopState';
import { useGamepad } from '../integration/useTvInput';
import { usePadShortcuts } from '../integration/usePadShortcuts';
import { HomePage } from '../pages/HomePage';
import { LibraryPage } from '../pages/LibraryPage';
import { LoadingScreen } from '../pages/LoadingScreen';
import { SessionPage } from '../pages/SessionPage';
import { SettingsPage } from '../pages/SettingsPage';
import { TvLaunch } from '../pages/TvLaunch';
import { TvMode } from '../pages/TvMode';
import type { Appearance } from '../theme/appearance';
import { platformNames } from './games';
import { pageTitles } from './navigation';
import type { Page } from './navigation';

export function App({ appearance }: { appearance: Appearance }) {
  const { state, ready, error, busy, refreshing, startup, run, refresh } = useDesktopState(desktop);
  const [page, setPage] = useState<Page>('home');
  const [filter, setFilter] = useState<PlatformId | 'all'>('all');
  const [favoritesOnly, setFavoritesOnly] = useState(false);
  const [detailsId, setDetailsId] = useState<string | null>(null);
  const [palette, setPalette] = useState(false);
  const [controls, setControls] = useState<ControlsTarget | null>(null);
  const [quality, setQuality] = useState<Game | null>(null);
  const [states, setStates] = useState<Game | null>(null);
  const dialogOpen = !!(controls || quality || states);
  const [tv, setTv] = useState(false);
  const [updateDismissed, setUpdateDismissed] = useState(false);
  const [collapsed, setCollapsed] = useState(() => localStorage.getItem('sidebar-collapsed') === 'true');
  const compact = useMediaQuery('(max-width: 1100px)');
  const narrow = useMediaQuery('(max-width: 650px)');
  // TV mode is suspended while a game runs and returns when the session ends or fails to start.
  const tvActive = tv && !state.session;
  const [gameShown, setGameShown] = useState(false);
  const previousSession = useRef<Session | null>(null);
  useEffect(() => {
    if (state.session && !previousSession.current) {
      setPage('session');
      setDetailsId(null);
    }
    if (!state.session && previousSession.current) setPage(current => current === 'session' ? 'home' : current);
    previousSession.current = state.session;
    setGameShown(shown => !!state.session && (shown || state.session.phase === 'embedded'));
  }, [state.session]);
  useEffect(() => localStorage.setItem('sidebar-collapsed', String(collapsed)), [collapsed]);
  useEffect(() => {
    if (desktop && tvActive) desktop.setTvFullscreen(true).catch(() => {});
  }, [tvActive]);
  useEffect(() => {
    if (!desktop || !tv) return;
    const api = desktop;
    // A game opened from TV mode keeps the screen, so only leaving the mode restores the window.
    return () => { api.setTvFullscreen(false).catch(() => {}); };
  }, [tv]);
  const { startMode } = state.settings;
  const startApplied = useRef(false);
  useEffect(() => {
    if (!desktop || !ready || startApplied.current) return;
    startApplied.current = true;
    if (startMode === 'tv') setTv(true);
  }, [ready, startMode]);
  // Chromium only reveals a controller after one of its buttons is pressed.
  useGamepad(!!desktop && startMode === 'auto' && !tv && !dialogOpen && !state.session, () => {
    setPalette(false);
    setTv(true);
  });
  usePadShortcuts(!!desktop && state.settings.hotkeys.gamepad && state.session?.phase === 'embedded', action => { desktop!.padAction(action).catch(() => {}); });
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k' && page !== 'session' && !tvActive && !dialogOpen) {
        event.preventDefault();
        setDetailsId(null);
        setPalette(value => !value);
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [page, tvActive, dialogOpen]);

  const refreshButton = desktop && <Button variant="outlined" color="inherit" startIcon={<Refresh/>} disabled={busy || refreshing} aria-busy={refreshing}
    title="Atualizar a biblioteca e a detecção dos emuladores" onClick={refresh}>{refreshing ? 'Atualizando…' : 'Atualizar'}</Button>;
  const otherMode = appearance.mode === 'dark' ? 'light' : 'dark';
  const modeLabel = otherMode === 'light' ? 'Mudar para o modo claro' : 'Mudar para o modo escuro';
  const ModeIcon = otherMode === 'light' ? LightModeOutlined : DarkModeOutlined;
  const toggleMode = () => appearance.setMode(otherMode);

  const goToLibrary = (id?: PlatformId, favorites = false) => {
    setFilter(id ?? 'all');
    setFavoritesOnly(favorites);
    setPage('library');
  };
  const navigate = (target: NavTarget) => target === 'favorites' ? goToLibrary(undefined, true)
    : target === 'library' ? goToLibrary() : setPage(target);
  const openSettings = () => setPage('settings');
  const launch = (id: ConsoleId, mode: LaunchMode) => run(() => desktop!.launch(id, mode));
  const choose = (id: ConsoleId, directory = false) => run(() => desktop!.chooseGame(id, directory));
  const choosePcExecutable = (id: string) => run(() => desktop!.choosePcExecutable(id));
  const start = (game: LibraryGame, fromTv: boolean, stateId?: string) => run(() => game.console === 'pc'
    ? desktop!.launchPcGame(game.id, fromTv)
    : desktop!.launch(game.console, 'game', game.id, fromTv, stateId));
  const play = (game: LibraryGame) => start(game, false);
  const toggleFavorite = desktop && ((game: LibraryGame) => run(() => desktop!.toggleFavorite(game.id)));
  const showInFolder = desktop && ((game: LibraryGame) => run(() => desktop!.showInFolder(game.id)));
  const openDetails = (game: LibraryGame) => setDetailsId(game.id);
  const disabled = !desktop || busy || !!state.session;
  const notice = error || state.notice;
  const details = detailsId ? state.games.find(game => game.id === detailsId) : undefined;
  const current: NavTarget = page === 'library' && favoritesOnly ? 'favorites' : page;

  const actions: PaletteAction[] = [
    { id: 'go-home', label: 'Ir para Início', icon: HomeOutlined, run: () => setPage('home') },
    { id: 'go-library', label: 'Ir para Biblioteca', icon: GridViewOutlined, run: () => goToLibrary() },
    { id: 'go-favorites', label: 'Ver favoritos', icon: StarBorder, run: () => goToLibrary(undefined, true) },
    { id: 'go-settings', label: 'Abrir Configurações', icon: SettingsOutlined, keywords: 'bios pastas emuladores aparência cor', run: openSettings },
    ...controlsConsoles.map(console => ({
      id: console + '-controls', label: 'Configurar controles do ' + platformNames[console], icon: SportsEsportsOutlined,
      keywords: console + ' botões teclado joystick', disabled: !desktop, run: () => setControls({ console }),
    })),
    { id: 'mode', label: modeLabel, icon: ModeIcon, keywords: 'tema aparência cor', run: toggleMode },
    { id: 'tv', label: 'Entrar no Modo TV', icon: TvOutlined, keywords: 'controle sofá tela cheia', disabled: !!state.session, run: () => setTv(true) },
    { id: 'refresh', label: 'Atualizar biblioteca', icon: Refresh, keywords: 'detectar escanear', disabled: !desktop || refreshing, run: refresh },
    { id: 'open-ps2', label: 'Abrir arquivo de PS2…', icon: InsertDriveFileOutlined, keywords: 'iso jogo', disabled: disabled || !state.installed.ps2, run: () => choose('ps2') },
    { id: 'open-ps3', label: 'Abrir arquivo de PS3…', icon: InsertDriveFileOutlined, keywords: 'iso pkg jogo', disabled: disabled || !state.installed.ps3, run: () => choose('ps3') },
    { id: 'open-ps3-folder', label: 'Abrir pasta de jogo de PS3…', icon: FolderOutlined, disabled: disabled || !state.installed.ps3, run: () => choose('ps3', true) },
    { id: 'open-snes', label: 'Abrir ROM do Super Nintendo…', icon: InsertDriveFileOutlined, keywords: 'snes rom', disabled: disabled || !state.installed.snes, run: () => choose('snes') },
    { id: 'bios', label: 'Iniciar BIOS do PS2', icon: SmartDisplayOutlined, disabled: disabled || !state.installed.ps2 || !state.settings.ps2BiosFile, run: () => launch('ps2', 'bios') },
    ...(['ps2', 'ps3', 'snes'] as const).map(id => ({
      id: 'emu-' + id, label: 'Abrir ' + systems[id].emulator, icon: PlayArrow, keywords: systems[id].name + ' emulador',
      disabled: disabled || !state.installed[id], run: () => launch(id, 'menu'),
    })),
  ];

  if (desktop && startup.percent < 100 && !error) return <LoadingScreen progress={startup} />;

  if (tvActive) return <TvMode state={state} notice={notice} busy={busy} refreshing={refreshing} desktop={desktop} run={run}
    play={(game, stateId) => start(game, true, stateId)} refresh={refresh} exit={() => setTv(false)} openSettings={() => { setTv(false); openSettings(); }}
    choosePcExecutable={choosePcExecutable} toggleFavorite={toggleFavorite} appearance={appearance}/>;
  if (desktop && state.session?.tv && state.session.phase !== 'embedded') {
    return <TvLaunch session={state.session} gameShown={gameShown} notice={notice} busy={busy} run={run} desktop={desktop}/>;
  }

  const inSession = page === 'session';
  const hidden = inSession && state.session?.fullscreen && !state.session.directWindow;
  const railCollapsed = collapsed || narrow;
  const rail = railCollapsed ? '76px' : compact ? '188px' : '224px';

  return <Box sx={{ display: 'flex', isolation: 'isolate', minHeight: '100vh', ...(inSession && { height: '100vh', overflow: 'hidden' }), ...(hidden && { bgcolor: 'common.black', '& > *': { visibility: 'hidden' } }) }}>
    {!inSession && <AnimatedBackground paused={!!state.session}/>}
    <Sidebar current={current} navigate={navigate} state={state} ready={ready} connected={!!desktop} width={inSession ? 'min(' + rail + ', 19vw)' : rail}
      collapsed={railCollapsed} toggleCollapsed={narrow ? undefined : () => setCollapsed(value => !value)} openTv={() => setTv(true)}/>
    <Box component="main" sx={{ flex: 1, minWidth: 0, overflow: 'clip', ...(inSession && { display: 'flex', flexDirection: 'column', minHeight: 0 }) }}>
      {!inSession && <AppBar component="header" position="sticky" color="inherit" elevation={0} sx={theme => ({
        bgcolor: alpha(theme.palette.background.default, .78), backdropFilter: 'blur(14px)', borderBottom: 1, borderColor: 'divider',
      })}>
        <Toolbar sx={{ gap: 1.5, px: { xs: 2, md: 4.5 } }}>
          <Typography variant="body2" sx={{ minWidth: 92, fontWeight: 600 }}>{current === 'favorites' ? 'Favoritos' : pageTitles[page]}</Typography>
          <Button variant="outlined" color="inherit" startIcon={<Search/>} aria-label="Buscar jogos e ações" onClick={() => setPalette(true)} sx={{
            flex: '0 1 440px', minWidth: 0, minHeight: 40, justifyContent: 'flex-start', bgcolor: 'background.paper', color: 'text.secondary', fontWeight: 500,
          }}>
            <Box component="span" sx={{ flex: 1, overflow: 'hidden', textAlign: 'left', textOverflow: 'ellipsis' }}>Buscar jogos e ações…</Box>
            {!narrow && <KeyHint>Ctrl K</KeyHint>}
          </Button>
          <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.25, ml: 'auto' }}>
            {!desktop && !compact && <Typography variant="caption" sx={{ color: 'text.secondary' }}>Prévia Web</Typography>}
            <IconButton aria-label={modeLabel} title={modeLabel} onClick={toggleMode}><ModeIcon fontSize="small"/></IconButton>
            <Button variant="outlined" color="inherit" startIcon={<TvOutlined/>} onClick={() => setTv(true)} disabled={!!state.session} title="Interface para controle e TV">Modo TV</Button>
            {refreshButton}
          </Box>
        </Toolbar>
      </AppBar>}
      <Box sx={inSession ? { display: 'flex', flexDirection: 'column', flex: 1, minHeight: 0, px: 2, pt: 1.75, pb: 2 }
        : { maxWidth: 1420, mx: 'auto', px: { xs: 2, md: 4.5 }, pt: 3.75, pb: 5 }}>
        {!desktop && <Alert severity="info" role="status" sx={{ mb: 1.75 }}>A interface Web pode ser visualizada no navegador. Abra o EmulaGames no Windows para acessar seus emuladores.</Alert>}
        {notice && <Alert severity="error" sx={{ mb: 1.75 }}>{notice}</Alert>}
        {state.update.phase === 'ready' && !inSession && !updateDismissed && <Alert severity="info" role="status" sx={{ mb: 1.75 }} action={<>
          <Button color="inherit" size="small" onClick={() => setUpdateDismissed(true)}>Depois</Button>
          <Button color="inherit" size="small" disabled={disabled} onClick={() => run(() => desktop!.installUpdate())}>Reiniciar agora</Button>
        </>}>A versão {state.update.version} do EmulaGames está pronta e será instalada quando você fechar o aplicativo.</Alert>}
        <PageTransition current={current}>
          {page === 'home' && <HomePage state={state} ready={ready} disabled={disabled} goToLibrary={goToLibrary} openSettings={openSettings}
            launch={launch} choose={choose} play={play} openDetails={openDetails}/>}
          {page === 'library' && <LibraryPage state={state} filter={filter} setFilter={setFilter}
            favoritesOnly={favoritesOnly} setFavoritesOnly={setFavoritesOnly} disabled={disabled}
            pcDisabled={!desktop || busy} openSettings={openSettings} choose={choose} play={play} openDetails={openDetails}/>}
          {page === 'settings' && <SettingsPage state={state} ready={ready} busy={busy} run={run} desktop={desktop}
            reviewPcGames={() => goToLibrary('pc')} openControls={console => setControls({ console })} appearance={appearance}/>}
          {inSession && state.session && desktop && <SessionPage session={state.session} busy={busy} run={run} refreshButton={refreshButton} desktop={desktop}/>}
        </PageTransition>
      </Box>
    </Box>
    {details && !inSession && <GameDetails game={details} state={state} disabled={disabled} pcDisabled={!desktop || busy}
      close={() => setDetailsId(null)} play={play} toggleFavorite={toggleFavorite} showInFolder={showInFolder}
      choosePcExecutable={choosePcExecutable} openControls={desktop && setControls} openQuality={desktop && setQuality} openStates={desktop && setStates}/>}
    {states && desktop && !inSession && <SavedStatesDialog game={states} desktop={desktop} disabled={disabled} close={() => setStates(null)}
      load={id => { setStates(null); start(states, false, id); }}/>}
    {quality && desktop && !inSession && <GameQualityDialog game={quality} settings={state.settings} disabled={disabled} run={run} desktop={desktop} close={() => setQuality(null)}/>}
    {controls && desktop && !inSession && <ControlsDialog {...controls} desktop={desktop} locked={!!state.session} close={() => setControls(null)}/>}
    {palette && !inSession && <CommandPalette state={state} disabled={disabled} actions={actions}
      close={() => setPalette(false)} play={play} openDetails={openDetails}/>}
  </Box>;
}
