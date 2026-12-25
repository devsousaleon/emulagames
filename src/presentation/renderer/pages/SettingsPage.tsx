import type { CSSProperties } from 'react';
import { platformIds, systems } from '../../../domain/games';
import type { SettingKey } from '../../../domain/settings';
import type { DesktopApi, Snapshot } from '../../../shared/desktop-api';
import { platformHealth, platformNames, emulatorOf } from '../app/games';
import type { Fix } from '../app/games';
import { Glyph } from '../components/Glyph';
import { Icon } from '../components/Icon';
import type { Run } from '../integration/useDesktopState';

export function SettingsPage({ state, ready, busy, run, desktop, reviewPcGames }: {
  state: Snapshot; ready: boolean; busy: boolean; run: Run; desktop?: DesktopApi; reviewPcGames: () => void;
}) {
  const disabled = !desktop || busy;
  const paths: { key: SettingKey; label: string }[] = [
    { key: 'ps2Executable', label: 'Executável PCSX2' },
    { key: 'ps2BiosDirectory', label: 'Pasta de BIOS do PS2' },
    { key: 'ps3Executable', label: 'Executável RPCS3' },
    { key: 'snesExecutable', label: 'Executável ZSNES' },
  ];

  const health = platformHealth(state);
  const checks = health.flatMap(platform => platform.checks);
  const done = checks.filter(check => check.ok).length;
  const percent = checks.length ? Math.round(done / checks.length * 100) : 0;
  const fix = (item: Fix) => {
    if (item.kind === 'pc-games') reviewPcGames();
    else if (item.kind === 'setting') run(() => desktop!.pickSetting(item.key));
    else if (item.kind === 'ps3-firmware') run(() => desktop!.openPs3FirmwarePage());
    else run(() => desktop!.addDirectory(item.platform));
  };

  return <>
    <div className="section-heading page-heading"><div><h1>Configurações</h1><p>Gerencie as instalações, a BIOS do PS2 e as pastas da biblioteca.</p></div></div>
    <section className="setup-summary" aria-labelledby="setup-title">
      <div className="setup-meter" role="img" aria-label={done + ' de ' + checks.length + ' itens prontos'}
        style={{ '--progress': percent + '%' } as CSSProperties}>
        <span>{done}/{checks.length}</span>
      </div>
      <div className="setup-text">
        <h2 id="setup-title">{!ready ? 'Verificando instalações…' : done === checks.length ? 'Tudo pronto para jogar'
          : checks.length - done === 1 ? 'Falta 1 item' : 'Faltam ' + (checks.length - done) + ' itens'}</h2>
        <p>Cada plataforma mostra o que foi detectado e o que precisa de ação.</p>
      </div>
      <button className="button primary" disabled={disabled} onClick={() => run(() => desktop!.refresh())}>
        <Glyph name="refresh" size={16}/>Detectar novamente
      </button>
    </section>
    <div className="setup-grid">
      {health.map(platform => {
        const ok = platform.checks.every(check => check.ok);
        return <section className="setup-card" key={platform.id} aria-labelledby={'setup-' + platform.id}>
          <header>
            <span className={'platform-mark ' + platform.id}>{systems[platform.id].abbreviation}</span>
            <div><h3 id={'setup-' + platform.id}>{platformNames[platform.id]}</h3><span>{emulatorOf(platform.id)}</span></div>
            <span className={'setup-state' + (ok ? ' ok' : '')}>{!ready ? 'Verificando' : ok ? 'Pronto' : 'Precisa de ação'}</span>
          </header>
          <ul>
            {platform.checks.map(check => <li key={check.label}>
              <span className={'check-icon' + (check.ok ? ' ok' : '')} aria-label={check.ok ? 'Pronto' : 'Pendente'}>
                <Glyph name={check.ok ? 'check' : 'alert'} size={13}/>
              </span>
              <div><strong>{check.label}</strong><small title={check.detail}>{check.detail}</small></div>
              {check.fix && <button className="button quiet" disabled={disabled && check.fix.kind !== 'pc-games'}
                onClick={() => fix(check.fix!)}>{check.fix.label}</button>}
            </li>)}
          </ul>
        </section>;
      })}
    </div>
    <h2 className="settings-subtitle">Detalhes</h2>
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
          {state.ps3Firmware ? 'Firmware do PS3 detectado' : 'Firmware do PS3 não detectado'}
        </p>
        {!state.ps3Firmware && <div className="firmware-help">
          <ol>
            <li>No site da PlayStation, abra <strong>Atualizar usando um computador</strong> e clique em <strong>Baixar atualização do PS3</strong>.</li>
            <li>No RPCS3, abra <strong>File → Install Firmware</strong> e selecione o arquivo PS3UPDAT.PUP.</li>
            <li>Volte aqui e clique em <strong>Detectar novamente</strong>.</li>
          </ol>
          <button className="button quiet" disabled={disabled} onClick={() => run(() => desktop!.openPs3FirmwarePage())}>Baixar firmware</button>
        </div>}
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
