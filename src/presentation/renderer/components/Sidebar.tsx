import { consoleIds, systems } from '../../../domain/games';
import type { Snapshot } from '../../../shared/desktop-api';
import { pendingChecks } from '../app/games';
import type { Page } from '../app/navigation';
import { Glyph } from './Glyph';
import type { GlyphName } from './Glyph';

export type NavTarget = Page | 'favorites';

function Brand() {
  return <div className="brand">
    <img className="brand-mark" src="./controller.png" alt="" />
    <div className="brand-text"><strong>EmulaGames</strong><small>Biblioteca de jogos</small></div>
  </div>;
}

export function Sidebar({ current, navigate, state, ready, connected, collapsed, toggleCollapsed, openTv }: {
  current: NavTarget; navigate: (target: NavTarget) => void; state: Snapshot; ready: boolean; connected: boolean;
  collapsed: boolean; toggleCollapsed: () => void; openTv: () => void;
}) {
  const pending = pendingChecks(state).length;
  const entries: { id: NavTarget; icon: GlyphName; label: string; badge?: string | number; alert?: boolean }[] = [
    { id: 'home', icon: 'home', label: 'Início' },
    { id: 'library', icon: 'library', label: 'Biblioteca', badge: state.games.length || undefined },
    { id: 'favorites', icon: 'star', label: 'Favoritos', badge: state.settings.favorites.length || undefined },
    { id: 'settings', icon: 'gear', label: 'Configurações', badge: ready && pending ? pending : undefined, alert: true },
  ];
  if (state.session) entries.push({ id: 'session', icon: 'session', label: 'Sessão' });

  return <aside className={'sidebar' + (collapsed ? ' collapsed' : '')}>
    <Brand />
    <nav aria-label="Navegação principal">
      {entries.map(({ id, icon, label, badge, alert }) => <button
        key={id}
        className={'nav-button' + (current === id ? ' selected' : '')}
        aria-current={current === id ? 'page' : undefined}
        title={collapsed ? label : undefined}
        onClick={() => navigate(id)}
      >
        <Glyph name={icon}/><span className="nav-label">{label}</span>
        {id === 'session' && <span className="nav-live" aria-label="Em andamento"/>}
        {badge !== undefined && <span className={'nav-badge' + (alert ? ' alert' : '')}>{badge}</span>}
      </button>)}
    </nav>
    <button className="nav-button tv-entry" title={collapsed ? 'Modo TV' : undefined} onClick={openTv} disabled={!!state.session}>
      <Glyph name="tv"/><span className="nav-label">Modo TV</span>
    </button>
    {connected && <section className="emulator-status" aria-label="Emuladores">
      <h2>Emuladores</h2>
      {consoleIds.map(id => <div key={id} title={systems[id].emulator + (state.installed[id] ? ' detectado' : ' não encontrado')}>
        <span className={'status-dot' + (state.installed[id] ? ' green' : ready ? ' red' : '')}/>
        <span className="nav-label">{systems[id].emulator}</span>
        <small>{ready ? state.installed[id] ? 'pronto' : 'ausente' : '…'}</small>
      </div>)}
    </section>}
    <div className="sidebar-bottom">
      <span className={'status-dot' + (connected ? ' green' : '')}/>
      <span className="nav-label">{connected ? (ready ? 'Aplicativo local' : 'Conectando…') : 'Prévia Web'}</span>
      <button className="collapse-button" aria-label={collapsed ? 'Expandir menu' : 'Recolher menu'} onClick={toggleCollapsed}>
        <Glyph name="panel" size={16}/>
      </button>
    </div>
  </aside>;
}
