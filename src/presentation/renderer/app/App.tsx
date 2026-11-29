import { useEffect, useRef, useState } from 'react';
import type { ConsoleId, LibraryGame, PlatformId } from '../../../domain/games';
import type { LaunchMode, Session } from '../../../domain/session';
import { Icon } from '../components/Icon';
import { Sidebar } from '../components/Sidebar';
import { desktop } from '../integration/desktop';
import { useDesktopState } from '../integration/useDesktopState';
import { HomePage } from '../pages/HomePage';
import { LibraryPage } from '../pages/LibraryPage';
import { LoadingScreen } from '../pages/LoadingScreen';
import { SessionPage } from '../pages/SessionPage';
import { SettingsPage } from '../pages/SettingsPage';
import { pageTitles } from './navigation';
import type { Page } from './navigation';

export function App() {
  const { state, ready, error, busy, refreshing, startup, run, refresh } = useDesktopState(desktop);
  const [page, setPage] = useState<Page>('home');
  const [filter, setFilter] = useState<PlatformId | 'all'>('all');
  const previousSession = useRef<Session | null>(null);
  useEffect(() => {
    if (state.session && !previousSession.current) setPage('session');
    if (!state.session && previousSession.current) setPage(current => current === 'session' ? 'home' : current);
    previousSession.current = state.session;
  }, [state.session]);

  const refreshButton = desktop && <button
    type="button"
    className="button quiet"
    disabled={busy || refreshing}
    aria-busy={refreshing}
    title="Atualizar a biblioteca e a detecção dos emuladores"
    onClick={refresh}
  >
    <Icon>↻</Icon>{refreshing ? 'Atualizando…' : 'Atualizar'}
  </button>;

  const goToLibrary = (id?: PlatformId) => {
    setFilter(id ?? 'all');
    setPage('library');
  };
  const openSettings = () => setPage('settings');
  const launch = (id: ConsoleId, mode: LaunchMode) => run(() => desktop!.launch(id, mode));
  const choose = (id: ConsoleId, directory = false) => run(() => desktop!.chooseGame(id, directory));
  const choosePcExecutable = (id: string) => run(() => desktop!.choosePcExecutable(id));
  const play = (game: LibraryGame) => run(() => game.console === 'pc'
    ? desktop!.launchPcGame(game.id)
    : desktop!.launch(game.console, 'game', game.id));
  const disabled = !desktop || busy || !!state.session;
  const notice = error || state.notice;
  if (desktop && startup.percent < 100 && !error) return <LoadingScreen progress={startup} />;

  return <div className={'layout' + (page === 'session' ? ' session-layout' : '')
    + (page === 'session' && state.session?.fullscreen && !state.session.directWindow ? ' session-fullscreen' : '')}>
    <Sidebar page={page} setPage={setPage} state={state} ready={ready} connected={!!desktop}/>
    <main className="main-panel">
      {page !== 'session' && <header className="topbar">
        <span>{pageTitles[page]}</span>
        <div className="topbar-actions"><span className="topbar-mode">{desktop ? 'Windows' : 'Prévia Web'}</span>{refreshButton}</div>
      </header>}
      <div className={'content' + (page === 'session' ? ' session-content' : '')}>
        {!desktop && <div className="notice" role="status">A interface Web pode ser visualizada no navegador. Abra a Estação Play no Windows para acessar seus emuladores.</div>}
        {notice && <div className="notice error" role="alert">{notice}</div>}
        {page === 'home' && <HomePage state={state} ready={ready} disabled={disabled} goToLibrary={goToLibrary} openSettings={openSettings} launch={launch} choose={choose}/>}
        {page === 'library' && <LibraryPage state={state} filter={filter} setFilter={setFilter} disabled={disabled}
          pcDisabled={!desktop || busy} openSettings={openSettings} choose={choose} choosePcExecutable={choosePcExecutable} play={play}/>}
        {page === 'settings' && <SettingsPage state={state} busy={busy} run={run} desktop={desktop}/>}
        {page === 'session' && state.session && desktop && <SessionPage session={state.session} busy={busy} run={run} refreshButton={refreshButton} desktop={desktop}/>}
      </div>
    </main>
  </div>;
}
