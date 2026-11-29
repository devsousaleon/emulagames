import { useState } from 'react';
import { platformIds, systems } from '../../../domain/games';
import type { ConsoleId, LibraryGame, PlatformId } from '../../../domain/games';
import type { Snapshot } from '../../../shared/desktop-api';
import { Icon } from '../components/Icon';

export function LibraryPage({ state, filter, setFilter, disabled, pcDisabled, openSettings, choose, choosePcExecutable, play }: {
  state: Snapshot; filter: PlatformId | 'all'; setFilter: (filter: PlatformId | 'all') => void;
  disabled: boolean; pcDisabled: boolean; openSettings: () => void;
  choose: (id: ConsoleId, directory?: boolean) => void;
  choosePcExecutable: (id: string) => void; play: (game: LibraryGame) => void;
}) {
  const [query, setQuery] = useState('');
  const games = state.games.filter(game => (filter === 'all' || game.console === filter)
    && game.name.toLocaleLowerCase('pt-BR').includes(query.trim().toLocaleLowerCase('pt-BR')));
  return <>
    <div className="section-heading page-heading">
      <div><h1>Biblioteca</h1><p>Jogos encontrados nas pastas que você adicionou e nas instalações dos emuladores.</p></div>
    </div>
    <section className="library-panel" aria-label="Lista de jogos">
      <div className="library-tools">
        <div className="tabs" aria-label="Filtrar por plataforma">
          {(['all', ...platformIds] as const).map(id => <button
            key={id} className={filter === id ? 'active' : ''} aria-pressed={filter === id} onClick={() => setFilter(id)}
          >{id === 'all' ? 'Todos' : systems[id].abbreviation}</button>)}
        </div>
        <input aria-label="Buscar jogo" type="search" placeholder="Buscar jogo" value={query} onChange={event => setQuery(event.target.value)}/>
      </div>
      {games.length > 0 ? <ul className="game-list">
        {games.map(game => <li className="game-row" key={game.id}>
          <span className={'game-mark ' + game.console}>{systems[game.console].abbreviation}</span>
          <div className="game-info">
            <strong title={game.path}>{game.name}</strong>
            <span>{game.console === 'pc'
              ? 'Windows · ' + (game.executable?.split(/[\\/]/).pop() ?? 'Selecione o executável')
              : systems[game.console].name + ' · ' + game.format}</span>
          </div>
          {game.console === 'pc' ? <div className="pc-actions">
            <button className="button quiet" disabled={pcDisabled} onClick={() => choosePcExecutable(game.id)}>
              {game.executable ? 'Trocar executável' : 'Selecionar executável'}
            </button>
            <button className="button" disabled={disabled || !game.executable} onClick={() => play(game)}><Icon>▶</Icon>Jogar</button>
          </div> : <button className="button" disabled={disabled || !state.installed[game.console]} onClick={() => play(game)}><Icon>▶</Icon>Jogar</button>}
        </li>)}
      </ul> : <div className="empty-library">
        <Icon>▤</Icon>
        <h2>{query.trim() ? 'Nenhum resultado' : 'Nenhum jogo encontrado'}</h2>
        <p>{query.trim() ? 'Tente outro nome ou altere o filtro.' : filter === 'pc'
          ? 'Adicione as pastas dos jogos de PC em Configurações.'
          : 'Selecione um arquivo ou adicione uma pasta de jogos em Configurações.'}</p>
        {!query.trim() && filter === 'pc' && <button className="button quiet" onClick={openSettings}>Configurar pastas</button>}
      </div>}
    </section>
    {filter !== 'pc' && <div className="library-actions">
      <button className="button" disabled={disabled || !state.installed.ps2} onClick={() => choose('ps2')}>Abrir arquivo PS2</button>
      <button className="button" disabled={disabled || !state.installed.ps3} onClick={() => choose('ps3')}>Abrir arquivo PS3</button>
      <button className="button" disabled={disabled || !state.installed.snes} onClick={() => choose('snes')}>Abrir ROM do SNES</button>
      <button className="button quiet" disabled={disabled || !state.installed.ps3} onClick={() => choose('ps3', true)}>Abrir pasta de jogo PS3</button>
    </div>}
  </>;
}
