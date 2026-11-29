import type { Snapshot } from '../../../shared/desktop-api';
import { pageTitles } from '../app/navigation';
import type { Page } from '../app/navigation';
import { Icon } from './Icon';

function Brand() {
  return <div className="brand">
    <img className="brand-mark" src="./controller.png" alt="" />
    <div><strong>Estação Play</strong><small>Biblioteca de jogos</small></div>
  </div>;
}

export function Sidebar({ page, setPage, state, ready, connected }: {
  page: Page; setPage: (page: Page) => void; state: Snapshot; ready: boolean; connected: boolean;
}) {
  const entries: { id: Page; icon: string }[] = [
    { id: 'home', icon: '⌂' }, { id: 'library', icon: '▤' }, { id: 'settings', icon: '⚙' },
  ];
  if (state.session) entries.push({ id: 'session', icon: '▣' });
  return <aside className="sidebar">
    <Brand />
    <nav aria-label="Navegação principal">
      {entries.map(({ id, icon }) => <button
        key={id}
        className={'nav-button' + (page === id ? ' selected' : '')}
        aria-current={page === id ? 'page' : undefined}
        onClick={() => setPage(id)}
      >
        <Icon>{icon}</Icon>{pageTitles[id]}{id === 'session' && <span className="nav-live"/>}
      </button>)}
    </nav>
    <div className="sidebar-bottom">
      <span className={'status-dot' + (connected ? ' green' : '')}/>
      <span>{connected ? (ready ? 'Aplicativo local' : 'Conectando…') : 'Prévia Web'}</span>
    </div>
  </aside>;
}
