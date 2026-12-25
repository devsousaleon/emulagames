import { useEffect, useRef, useState } from 'react';
import { systems } from '../../../domain/games';
import type { ConsoleId, LibraryGame, PlatformId } from '../../../domain/games';
import type { LaunchMode, Session } from '../../../domain/session';
import { CommandPalette } from '../components/CommandPalette';
import type { PaletteAction } from '../components/CommandPalette';
import { GameDetails } from '../components/GameDetails';
import { Glyph } from '../components/Glyph';
import { Sidebar } from '../components/Sidebar';
import type { NavTarget } from '../components/Sidebar';
import { desktop } from '../integration/desktop';
import { useDesktopState } from '../integration/useDesktopState';
import { HomePage } from '../pages/HomePage';
import { LibraryPage } from '../pages/LibraryPage';
import { LoadingScreen } from '../pages/LoadingScreen';
import { SessionPage } from '../pages/SessionPage';
import { SettingsPage } from '../pages/SettingsPage';
import { TvMode } from '../pages/TvMode';
import { pageTitles } from './navigation';
import type { Page } from './navigation';

export function App() {
  const { state, ready, error, busy, refreshing, startup, run, refresh } = useDesktopState(desktop);
  const [page, setPage] = useState<Page>('home');
  const [filter, setFilter] = useState<PlatformId | 'all'>('all');
  const [favoritesOnly, setFavoritesOnly] = useState(false);
  const [detailsId, setDetailsId] = useState<string | null>(null);
  const [palette, setPalette] = useState(false);
  const [tv, setTv] = useState(false);
  const [collapsed, setCollapsed] = useState(() => localStorage.getItem('sidebar-collapsed') === 'true');
  // TV mode is suspended while a game runs and returns when the session ends or fails to start.
  const tvActive = tv && !state.session;
  const previousSession = useRef<Session | null>(null);
  useEffect(() => {
    if (state.session && !previousSession.current) {
      setPage('session');
      setDetailsId(null);
    }
    if (!state.session && previousSession.current) setPage(current => current === 'session' ? 'home' : current);
    previousSession.current = state.session;
  }, [state.session]);
  useEffect(() => localStorage.setItem('sidebar-collapsed', String(collapsed)), [collapsed]);
  useEffect(() => {
    if (!desktop || !tvActive) return;
    const api = desktop;
    api.setTvFullscreen(true).catch(() => {});
    return () => { api.setTvFullscreen(false).catch(() => {}); };
  }, [tvActive]);
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k' && page !== 'session' && !tvActive) {
        event.preventDefault();
        setDetailsId(null);
        setPalette(value => !value);
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [page, tvActive]);

  const refreshButton = desktop && <button
    type="button"
    className="button quiet"
    disabled={busy || refreshing}
    aria-busy={refreshing}
    title="Atualizar a biblioteca e a detecção dos emuladores"
    onClick={refresh}
  >
    <Glyph name="refresh" size={15}/>{refreshing ? 'Atualizando…' : 'Atualizar'}
  </button>;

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
  const play = (game: LibraryGame) => run(() => game.console === 'pc'
    ? desktop!.launchPcGame(game.id)
    : desktop!.launch(game.console, 'game', game.id));
  const toggleFavorite = desktop && ((game: LibraryGame) => run(() => desktop!.toggleFavorite(game.id)));
  const showInFolder = desktop && ((game: LibraryGame) => run(() => desktop!.showInFolder(game.id)));
  const openDetails = (game: LibraryGame) => setDetailsId(game.id);
  const disabled = !desktop || busy || !!state.session;
  const notice = error || state.notice;
  const details = detailsId ? state.games.find(game => game.id === detailsId) : undefined;
  const current: NavTarget = page === 'library' && favoritesOnly ? 'favorites' : page;

  const actions: PaletteAction[] = [
    { id: 'go-home', label: 'Ir para Início', icon: 'home', run: () => setPage('home') },
    { id: 'go-library', label: 'Ir para Biblioteca', icon: 'library', run: () => goToLibrary() },
    { id: 'go-favorites', label: 'Ver favoritos', icon: 'star', run: () => goToLibrary(undefined, true) },
    { id: 'go-settings', label: 'Abrir Configurações', icon: 'gear', keywords: 'bios pastas emuladores', run: openSettings },
    { id: 'tv', label: 'Entrar no Modo TV', icon: 'tv', keywords: 'controle sofá tela cheia', disabled: !!state.session, run: () => setTv(true) },
    { id: 'refresh', label: 'Atualizar biblioteca', icon: 'refresh', keywords: 'detectar escanear', disabled: !desktop || refreshing, run: refresh },
    { id: 'open-ps2', label: 'Abrir arquivo de PS2…', icon: 'file', keywords: 'iso jogo', disabled: disabled || !state.installed.ps2, run: () => choose('ps2') },
    { id: 'open-ps3', label: 'Abrir arquivo de PS3…', icon: 'file', keywords: 'iso pkg jogo', disabled: disabled || !state.installed.ps3, run: () => choose('ps3') },
    { id: 'open-ps3-folder', label: 'Abrir pasta de jogo de PS3…', icon: 'folder', disabled: disabled || !state.installed.ps3, run: () => choose('ps3', true) },
    { id: 'open-snes', label: 'Abrir ROM do Super Nintendo…', icon: 'file', keywords: 'snes rom', disabled: disabled || !state.installed.snes, run: () => choose('snes') },
    { id: 'bios', label: 'Iniciar BIOS do PS2', icon: 'session', disabled: disabled || !state.installed.ps2 || !state.settings.ps2BiosFile, run: () => launch('ps2', 'bios') },
    ...(['ps2', 'ps3', 'snes'] as const).map(id => ({
      id: 'emu-' + id, label: 'Abrir ' + systems[id].emulator, icon: 'play' as const, keywords: systems[id].name + ' emulador',
      disabled: disabled || !state.installed[id], run: () => launch(id, 'menu'),
    })),
  ];

  if (desktop && startup.percent < 100 && !error) return <LoadingScreen progress={startup} />;

  if (tvActive) return <TvMode state={state} notice={notice} disabled={disabled} play={play} exit={() => setTv(false)} toggleFavorite={toggleFavorite}/>;

  return <div className={'layout' + (collapsed ? ' rail-collapsed' : '') + (page === 'session' ? ' session-layout' : '')
    + (page === 'session' && state.session?.fullscreen && !state.session.directWindow ? ' session-fullscreen' : '')}>
    <Sidebar current={current} navigate={navigate} state={state} ready={ready} connected={!!desktop}
      collapsed={collapsed} toggleCollapsed={() => setCollapsed(value => !value)} openTv={() => setTv(true)}/>
    <main className="main-panel">
      {page !== 'session' && <header className="topbar">
        <span className="topbar-title">{current === 'favorites' ? 'Favoritos' : pageTitles[page]}</span>
        <button className="search-trigger" onClick={() => setPalette(true)}>
          <Glyph name="search" size={16}/><span>Buscar jogos e ações…</span><kbd>Ctrl K</kbd>
        </button>
        <div className="topbar-actions">
          {!desktop && <span className="topbar-mode">Prévia Web</span>}
          <button className="button quiet" onClick={() => setTv(true)} disabled={!!state.session} title="Interface para controle e TV">
            <Glyph name="tv" size={15}/>Modo TV
          </button>
          {refreshButton}
        </div>
      </header>}
      <div className={'content' + (page === 'session' ? ' session-content' : '')}>
        {!desktop && <div className="notice" role="status">A interface Web pode ser visualizada no navegador. Abra o EmulaGames no Windows para acessar seus emuladores.</div>}
        {notice && <div className="notice error" role="alert">{notice}</div>}
        {page === 'home' && <HomePage state={state} ready={ready} disabled={disabled} goToLibrary={goToLibrary} openSettings={openSettings}
          launch={launch} choose={choose} play={play} openDetails={openDetails}/>}
        {page === 'library' && <LibraryPage state={state} filter={filter} setFilter={setFilter}
          favoritesOnly={favoritesOnly} setFavoritesOnly={setFavoritesOnly} disabled={disabled}
          pcDisabled={!desktop || busy} openSettings={openSettings} choose={choose} play={play} openDetails={openDetails}/>}
        {page === 'settings' && <SettingsPage state={state} ready={ready} busy={busy} run={run} desktop={desktop}
          reviewPcGames={() => goToLibrary('pc')}/>}
        {page === 'session' && state.session && desktop && <SessionPage session={state.session} busy={busy} run={run} refreshButton={refreshButton} desktop={desktop}/>}
      </div>
    </main>
    {details && page !== 'session' && <GameDetails game={details} state={state} disabled={disabled} pcDisabled={!desktop || busy}
      close={() => setDetailsId(null)} play={play} toggleFavorite={toggleFavorite} showInFolder={showInFolder}
      choosePcExecutable={choosePcExecutable}/>}
    {palette && page !== 'session' && <CommandPalette state={state} disabled={disabled} actions={actions}
      close={() => setPalette(false)} play={play} openDetails={openDetails}/>}
  </div>;
}
