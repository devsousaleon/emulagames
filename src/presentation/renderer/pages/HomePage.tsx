import { consoleIds, systems } from '../../../domain/games';
import type { ConsoleId, PlatformId } from '../../../domain/games';
import type { LaunchMode } from '../../../domain/session';
import type { Snapshot } from '../../../shared/desktop-api';
import { Icon } from '../components/Icon';

function ConsoleArt({ id }: { id: ConsoleId }) {
  if (id === 'snes') {
    return <div className="console-art art-snes" aria-hidden="true">
      <div className="console-machine"><i/><i/><b/></div>
    </div>;
  }
  if (id === 'ps2') {
    return <div className="console-art art-ps2" aria-hidden="true">
      <div className="console-machine"><i/><i/><i/><i/><b/></div>
    </div>;
  }
  return <div className="console-art art-ps3" aria-hidden="true">
    <div className="console-machine"><i/><i/><b/></div>
  </div>;
}

export function HomePage({ state, ready, disabled, goToLibrary, openSettings, launch, choose }: {
  state: Snapshot; ready: boolean; disabled: boolean;
  goToLibrary: (id?: PlatformId) => void; openSettings: () => void; launch: (id: ConsoleId, mode: LaunchMode) => void;
  choose: (id: ConsoleId, directory?: boolean) => void;
}) {
  const pcCount = state.games.filter(game => game.console === 'pc').length;
  return <>
    <section className="hero" aria-labelledby="hero-title">
      <div className="hero-glow" aria-hidden="true"><i/><i/><i/></div>
      <div className="hero-copy">
        <h1 id="hero-title">Jogos de console<br/><em>e PC</em></h1>
        <p>Abra jogos de PlayStation 2, PlayStation 3, Super Nintendo e Windows.</p>
        <button className="button primary" onClick={() => goToLibrary()}><Icon>▤</Icon>Abrir biblioteca</button>
      </div>
    </section>
    <section className="console-section" aria-labelledby="console-title">
      <div className="section-heading"><h2 id="console-title">Plataformas</h2></div>
      <div className="console-grid">
        {consoleIds.map(id => {
          const system = systems[id];
          const installed = state.installed[id];
          const gameCount = state.games.filter(game => game.console === id).length;
          return <article className={'console-card ' + id} key={id}>
            <ConsoleArt id={id} />
            <div className="console-card-content">
              <div className="console-card-top">
                <span className="system-pill">{system.emulator}</span>
                <span className="console-status">
                  <span className={'status-dot' + (installed ? ' green' : '')}/>
                  {ready ? installed ? 'Detectado' : 'Configurar' : 'Aguardando'}
                </span>
              </div>
              <h3>{system.name}</h3>
              <button className="text-action" onClick={() => goToLibrary(id)}>
                {gameCount} {gameCount === 1 ? 'jogo encontrado' : 'jogos encontrados'} <span aria-hidden="true">→</span>
              </button>
            </div>
            <div className="card-actions">
              <button className="button" disabled={disabled || !installed} onClick={() => launch(id, 'menu')}><Icon>▶</Icon>Abrir emulador</button>
              {id === 'ps2'
                ? <button className="button quiet" disabled={disabled || !installed || !state.settings.ps2BiosFile} onClick={() => launch(id, 'bios')}>Iniciar BIOS</button>
                : <button className="button quiet" disabled={disabled || !installed} onClick={() => choose(id)}>Abrir jogo</button>}
            </div>
          </article>;
        })}
        <article className="console-card pc">
          <div className="console-art art-pc" aria-hidden="true"><div className="pc-monitor"/></div>
          <div className="console-card-content">
            <div className="console-card-top"><span className="system-pill">Windows</span></div>
            <h3>{systems.pc.name}</h3>
            <button className="text-action" onClick={() => goToLibrary('pc')}>
              {pcCount} {pcCount === 1 ? 'jogo encontrado' : 'jogos encontrados'} <span aria-hidden="true">→</span>
            </button>
          </div>
          <div className="card-actions">
            <button className="button quiet" onClick={openSettings}>Configurar pastas</button>
          </div>
        </article>
      </div>
    </section>
  </>;
}
