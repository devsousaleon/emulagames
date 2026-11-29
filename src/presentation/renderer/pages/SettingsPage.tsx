import { platformIds, systems } from '../../../domain/games';
import type { SettingKey } from '../../../domain/settings';
import type { DesktopApi, Snapshot } from '../../../shared/desktop-api';
import { Icon } from '../components/Icon';
import type { Run } from '../integration/useDesktopState';

export function SettingsPage({ state, busy, run, desktop }: {
  state: Snapshot; busy: boolean; run: Run; desktop?: DesktopApi;
}) {
  const disabled = !desktop || busy;
  const paths: { key: SettingKey; label: string }[] = [
    { key: 'ps2Executable', label: 'Executável PCSX2' },
    { key: 'ps2BiosDirectory', label: 'Pasta de BIOS do PS2' },
    { key: 'ps3Executable', label: 'Executável RPCS3' },
    { key: 'snesExecutable', label: 'Executável ZSNES' },
  ];

  return <>
    <div className="section-heading page-heading"><div><h1>Configurações</h1><p>Gerencie as instalações, a BIOS do PS2 e as pastas da biblioteca.</p></div></div>
    <div className="settings-grid">
      <section className="settings-card" aria-labelledby="installation-title">
        <h2 id="installation-title">Instalações e BIOS</h2>
        {paths.map(({ key, label }) => <div className="path-row" key={key}>
          <div><strong>{label}</strong><small>{state.settings[key] || 'Caminho indisponível'}</small></div>
          <button className="button quiet" disabled={disabled} aria-label={'Alterar ' + label} onClick={() => run(() => desktop!.pickSetting(key))}>Alterar</button>
        </div>)}
        <label className="select-row">
          <strong>BIOS usada pelo PCSX2</strong>
          <select value={state.settings.ps2BiosFile} disabled={disabled || state.bios.length === 0}
            onChange={event => { const file = event.target.value; run(() => desktop!.setBios(file)); }}>
            {state.bios.length === 0 && <option value="">Nenhuma BIOS detectada</option>}
            {state.bios.map(bios => <option key={bios.file} value={bios.file}>{bios.label} · {bios.file}</option>)}
          </select>
        </label>
        <p className="firmware-status"><span className={'status-dot' + (state.ps3Firmware ? ' green' : '')}/>
          {state.ps3Firmware ? 'Firmware do PS3 detectado' : 'Firmware do PS3 não detectado. Instale pelo menu do RPCS3.'}
        </p>
      </section>
      <section className="settings-card" aria-labelledby="directories-title">
        <h2 id="directories-title">Pastas de jogos</h2>
        <p className="directory-help">As pastas atualizam a biblioteca ao salvar. Os emuladores aplicam os caminhos na próxima abertura.</p>
        {platformIds.map(id => <div className="directory-group" key={id}>
          <div className="directory-heading">
            <h3>{systems[id].name}</h3>
            <button className="button quiet" disabled={disabled} onClick={() => run(() => desktop!.addDirectory(id))}>
              {id === 'snes' ? 'Selecionar pasta' : <><Icon>＋</Icon>Adicionar</>}
            </button>
          </div>
          {state.settings.gameDirectories[id].length ? <ul className="directory-list">
            {state.settings.gameDirectories[id].map(path => <li key={path}>
              <span>{path}</span>
              <button className="button quiet" disabled={disabled} aria-label={'Remover pasta ' + path}
                onClick={() => run(() => desktop!.removeDirectory(id, path))}>Remover</button>
            </li>)}
          </ul> : <p>{id === 'snes' ? 'Selecione uma pasta para carregar as ROMs.' : id === 'pc'
            ? 'Adicione uma pasta de instalação ou uma pasta que reúna seus jogos.'
            : 'Nenhuma pasta extra adicionada.'}</p>}
        </div>)}
      </section>
    </div>
  </>;
}
