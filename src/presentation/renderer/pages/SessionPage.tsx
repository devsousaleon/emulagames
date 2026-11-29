import type { ReactNode } from 'react';
import { systems } from '../../../domain/games';
import type { DisplayMode, Session } from '../../../domain/session';
import type { DesktopApi } from '../../../shared/desktop-api';
import { Icon } from '../components/Icon';
import type { Run } from '../integration/useDesktopState';
import { useGameViewport } from '../integration/useGameViewport';

const phaseLabels = {
  starting: 'Iniciando sessão',
  embedded: 'Janela integrada',
  waiting: 'Aguardando janela',
  external: 'Janela destacada',
  closing: 'Aguardando encerramento',
};

export function SessionPage({ session, busy, run, refreshButton, desktop }: {
  session: Session; busy: boolean; run: Run; refreshButton: ReactNode; desktop: DesktopApi;
}) {
  const viewport = useGameViewport(desktop);

  const description = session.detail ?? (session.phase === 'external'
    ? 'A sessão está na janela original.'
    : session.phase === 'waiting'
      ? 'A janela pode estar carregando ou exibindo uma confirmação. Use Destacar para acessá-la.'
      : session.phase === 'closing'
        ? 'Conclua a confirmação na janela do jogo, se ela aparecer.'
        : 'A janela do jogo aparecerá aqui.');
  const platform = session.console === 'pc' ? 'Windows' : systems[session.console].emulator;
  const windowSize = session.windowSize ? ' · ' + session.windowSize.width + ' × ' + session.windowSize.height : '';
  const maximizeLabel = session.maximized ? 'Restaurar janela' : 'Maximizar janela';
  const fullscreenLabel = session.fullscreen ? 'Sair da tela cheia' : 'Tela cheia';
  return <section className="session-page" aria-label="Sessão de jogo">
    <div className="session-toolbar">
      <div className="session-title">
        <span className={'game-mark ' + session.console}>{systems[session.console].abbreviation}</span>
        <div><h1>{session.label}</h1><p>{platform} · {phaseLabels[session.phase]}{windowSize}</p></div>
      </div>
      <div className="session-actions">
        {session.phase === 'external'
          ? <button className="button" onClick={() => run(() => desktop.attach())}>Reintegrar</button>
          : <button className="button" onClick={() => run(() => desktop.detach())}><Icon>↗</Icon>Destacar</button>}
        <button className="button danger" disabled={busy || session.phase === 'closing'} onClick={() => run(() => desktop.stop())}>Encerrar</button>
        {refreshButton}
      </div>
    </div>
    <div className="session-display">
      <label><span>Exibição</span>
        <select aria-label="Exibição do jogo" value={session.displayMode}
          disabled={busy || session.phase !== 'embedded' || session.directWindow}
          onChange={event => { const mode = event.currentTarget.value as DisplayMode; run(() => desktop.setDisplayMode(mode)); }}>
          <option value="native">Nativo</option>
          <option value="fit">Manter proporção</option>
          <option value="stretch">Preencher painel</option>
        </select>
      </label>
      <div className="session-actions">
        <button className="button quiet" title="Minimizar janela" aria-label="Minimizar janela"
          onClick={() => run(() => desktop.windowAction('minimize'))}><Icon>−</Icon></button>
        <button className="button quiet" title={maximizeLabel} aria-label={maximizeLabel} disabled={session.fullscreen}
          onClick={() => run(() => desktop.windowAction('toggle-maximize'))}><Icon>{session.maximized ? '❐' : '□'}</Icon></button>
        <button className="button quiet" aria-pressed={session.fullscreen} disabled={busy || session.phase !== 'embedded'}
          title="Ocupar todo o monitor com o jogo. Pressione F11 para sair."
          onClick={() => run(() => desktop.windowAction('toggle-fullscreen'))}><Icon>⛶</Icon>{fullscreenLabel}</button>
      </div>
    </div>
    {session.phase === 'embedded' && session.detail && <p className="session-detail" role="status">{session.detail}</p>}
    <div className="session-shell">
      <div ref={viewport} className="viewport" aria-label="Área do jogo">
        {session.phase !== 'embedded' && <div className="viewport-message">
          <Icon>{session.phase === 'external' ? '↗' : '▣'}</Icon>
          <h2>{phaseLabels[session.phase]}</h2><p>{description}</p>
        </div>}
      </div>
    </div>
  </section>;
}
