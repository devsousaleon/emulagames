import { consoleIds, systems } from '../../../domain/games';
import type { ConsoleId, LibraryGame, PlatformId } from '../../../domain/games';
import type { LaunchMode } from '../../../domain/session';
import type { Snapshot } from '../../../shared/desktop-api';
import {
  canPlay, countByPlatform, duration, gamesLabel, isFavorite, pendingChecks, platformNames, recentGames, relativeTime,
} from '../app/games';
import { GameCover } from '../components/GameCover';
import { Glyph } from '../components/Glyph';

export function HomePage({ state, ready, disabled, goToLibrary, openSettings, launch, choose, play, openDetails }: {
  state: Snapshot; ready: boolean; disabled: boolean;
  goToLibrary: (id?: PlatformId) => void; openSettings: () => void; launch: (id: ConsoleId, mode: LaunchMode) => void;
  choose: (id: ConsoleId, directory?: boolean) => void; play: (game: LibraryGame) => void; openDetails: (game: LibraryGame) => void;
}) {
  const recent = recentGames(state, 7);
  const [featured, ...others] = recent;
  const shelf = recent.length ? others : state.games.slice(0, 6);
  const counts = countByPlatform(state);
  const pending = ready ? pendingChecks(state) : [];
  const featuredStats = featured && state.settings.playStats[featured.id];

  return <div className="home-grid">
    <div className="home-main">
      {featured ? <section className={'hero continue ' + featured.console} aria-labelledby="hero-title">
        <div className="hero-art" aria-hidden="true"><GameCover game={featured} size="large"/></div>
        <div className="hero-copy">
          <span className="eyebrow">Continuar jogando</span>
          <h1 id="hero-title">{featured.name}</h1>
          <p>{platformNames[featured.console]} · {relativeTime(featuredStats?.lastPlayed ?? 0)} · {duration(featuredStats?.seconds ?? 0)} jogados</p>
          <div className="hero-actions">
            <button className="button primary" disabled={disabled || !canPlay(state, featured)} onClick={() => play(featured)}>
              <Glyph name="play" size={15} filled/>Jogar agora
            </button>
            <button className="button" onClick={() => openDetails(featured)}>Ver detalhes</button>
          </div>
        </div>
      </section> : <section className="hero" aria-labelledby="hero-title">
        <div className="hero-glow" aria-hidden="true"><i/><i/><i/></div>
        <div className="hero-copy">
          <h1 id="hero-title">Jogos de console<br/><em>e PC</em></h1>
          <p>Abra jogos de PlayStation 2, PlayStation 3, Super Nintendo e Windows. Os jogos que você abrir aparecem aqui para continuar depois.</p>
          <button className="button primary" onClick={() => goToLibrary()}><Glyph name="library" size={16}/>Abrir biblioteca</button>
        </div>
      </section>}

      {shelf.length > 0 && <section aria-labelledby="shelf-title">
        <div className="section-heading">
          <h2 id="shelf-title">{recent.length ? 'Jogados recentemente' : 'Na sua biblioteca'}</h2>
          <button className="text-action" onClick={() => goToLibrary()}>Ver biblioteca <Glyph name="arrow" size={15}/></button>
        </div>
        <ul className="shelf">
          {shelf.map(game => <li key={game.id}>
            <button className="shelf-item" onClick={() => openDetails(game)}>
              <GameCover game={game} favorite={isFavorite(state, game)}/>
              <span className="shelf-meta">{recent.length ? relativeTime(state.settings.playStats[game.id]?.lastPlayed ?? 0) : platformNames[game.console]}</span>
            </button>
          </li>)}
        </ul>
      </section>}
    </div>

    <aside className="home-side">
      <section className="side-card" aria-labelledby="platforms-title">
        <h2 id="platforms-title">Plataformas</h2>
        {consoleIds.map(id => {
          const installed = state.installed[id];
          return <div className="platform-row" key={id}>
            <button className={'platform-mark ' + id} onClick={() => goToLibrary(id)} aria-label={'Ver jogos de ' + systems[id].name}>
              {systems[id].abbreviation}
            </button>
            <div className="platform-text">
              <strong>{systems[id].name}</strong>
              <span><span className={'status-dot' + (installed ? ' green' : ready ? ' red' : '')}/>
                {gamesLabel(counts[id])} · {ready ? installed ? systems[id].emulator : 'emulador ausente' : 'aguardando'}</span>
            </div>
            <div className="platform-actions">
              {id === 'ps2'
                ? <button className="icon-button small" title="Iniciar BIOS" aria-label="Iniciar BIOS do PS2"
                  disabled={disabled || !installed || !state.settings.ps2BiosFile} onClick={() => launch(id, 'bios')}><Glyph name="session" size={16}/></button>
                : <button className="icon-button small" title="Abrir arquivo de jogo" aria-label={'Abrir arquivo de ' + systems[id].name}
                  disabled={disabled || !installed} onClick={() => choose(id)}><Glyph name="file" size={16}/></button>}
              <button className="icon-button small" title={'Abrir ' + systems[id].emulator} aria-label={'Abrir ' + systems[id].emulator}
                disabled={disabled || !installed} onClick={() => launch(id, 'menu')}><Glyph name="play" size={14} filled/></button>
            </div>
          </div>;
        })}
        <div className="platform-row">
          <button className="platform-mark pc" onClick={() => goToLibrary('pc')} aria-label="Ver jogos de PC">PC</button>
          <div className="platform-text"><strong>Windows</strong><span>{gamesLabel(counts.pc)} · jogos nativos</span></div>
          <div className="platform-actions">
            <button className="icon-button small" title="Configurar pastas" aria-label="Configurar pastas de jogos de PC" onClick={openSettings}>
              <Glyph name="folder" size={16}/>
            </button>
          </div>
        </div>
      </section>

      {pending.length > 0 && <section className="side-card attention" aria-labelledby="attention-title">
        <h2 id="attention-title">{pending.length === 1 ? '1 item precisa de atenção' : pending.length + ' itens precisam de atenção'}</h2>
        <ul>
          {pending.slice(0, 3).map(item => <li key={item.platform + item.label}>
            <strong>{platformNames[item.platform]}:</strong> {item.label} · {item.detail}
          </li>)}
        </ul>
        <button className="text-action" onClick={openSettings}>Resolver em Configurações <Glyph name="arrow" size={15}/></button>
      </section>}
    </aside>
  </div>;
}
