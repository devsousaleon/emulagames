import Add from '@mui/icons-material/Add';
import CheckCircle from '@mui/icons-material/CheckCircle';
import DarkModeOutlined from '@mui/icons-material/DarkModeOutlined';
import DesktopWindowsOutlined from '@mui/icons-material/DesktopWindowsOutlined';
import ErrorIcon from '@mui/icons-material/Error';
import LightModeOutlined from '@mui/icons-material/LightModeOutlined';
import Refresh from '@mui/icons-material/Refresh';
import SportsEsportsOutlined from '@mui/icons-material/SportsEsportsOutlined';
import TvOutlined from '@mui/icons-material/TvOutlined';
import Warning from '@mui/icons-material/Warning';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Card from '@mui/material/Card';
import CardHeader from '@mui/material/CardHeader';
import Chip from '@mui/material/Chip';
import CircularProgress from '@mui/material/CircularProgress';
import Divider from '@mui/material/Divider';
import List from '@mui/material/List';
import ListItem from '@mui/material/ListItem';
import ListItemIcon from '@mui/material/ListItemIcon';
import ListItemText from '@mui/material/ListItemText';
import MenuItem from '@mui/material/MenuItem';
import TextField from '@mui/material/TextField';
import ToggleButton from '@mui/material/ToggleButton';
import ToggleButtonGroup from '@mui/material/ToggleButtonGroup';
import Typography from '@mui/material/Typography';
import type { SvgIconComponent } from '@mui/icons-material';
import { useState } from 'react';
import { controlsConsoles } from '../../../domain/controls';
import type { ControlsConsole } from '../../../domain/controls';
import { platformIds, systems } from '../../../domain/games';
import { executables, startModes } from '../../../domain/settings';
import type { SettingKey, StartMode } from '../../../domain/settings';
import type { UpdateStatus } from '../../../domain/update';
import type { DesktopApi, Snapshot } from '../../../shared/desktop-api';
import { platformHealth, platformNames, emulatorOf, usesBundled } from '../app/games';
import type { CheckStatus, Fix } from '../app/games';
import { BackupCard } from '../components/BackupCard';
import { GeneralCard } from '../components/GeneralCard';
import { HotkeysCard } from '../components/HotkeysCard';
import { PlatformMark, StatusDot } from '../components/Marks';
import type { Run } from '../integration/useDesktopState';
import { accents } from '../theme/appearance';
import type { Accent, Appearance } from '../theme/appearance';
import { accentColors } from '../theme/theme';

const accentNames: Record<Accent, string> = { blue: 'Azul', purple: 'Roxo', green: 'Verde', red: 'Vermelho', orange: 'Laranja' };

const statuses = {
  ok: { icon: CheckCircle, color: 'success', label: 'Pronto', platform: 'Pronto' },
  warning: { icon: Warning, color: 'warning', label: 'Atenção', platform: 'Atenção' },
  error: { icon: ErrorIcon, color: 'error', label: 'Pendente', platform: 'Precisa de ação' },
} as const;

const twoColumns = { display: 'grid', gridTemplateColumns: 'repeat(2, minmax(0, 1fr))', gap: 1.75, alignItems: 'start', '@media (max-width: 920px)': { gridTemplateColumns: 'minmax(0, 1fr)' } };
const count = (value: number, one: string, many: string) => value + ' ' + (value === 1 ? one : many);

function AppearanceCard({ appearance }: { appearance: Appearance }) {
  const { mode, accent, setMode, setAccent } = appearance;
  return <Card component="section" aria-labelledby="appearance-title" sx={{ display: 'flex', alignItems: 'center', flexWrap: 'wrap', gap: 3, mb: 2, px: 3, py: 2.5 }}>
    <Box sx={{ flex: 1, minWidth: 200 }}>
      <Typography id="appearance-title" variant="h2">Aparência</Typography>
      <Typography variant="body2" sx={{ color: 'text.secondary' }}>Escolha o modo e a cor do programa.</Typography>
    </Box>
    <ToggleButtonGroup exclusive size="small" value={mode} aria-label="Modo de cor" onChange={(_event, value) => value && setMode(value)}>
      <ToggleButton value="light" sx={{ gap: 1, px: 1.75 }}><LightModeOutlined fontSize="small"/>Claro</ToggleButton>
      <ToggleButton value="dark" sx={{ gap: 1, px: 1.75 }}><DarkModeOutlined fontSize="small"/>Escuro</ToggleButton>
    </ToggleButtonGroup>
    <ToggleButtonGroup exclusive size="small" value={accent} aria-label="Cor do programa" onChange={(_event, value) => value && setAccent(value)}>
      {accents.map(id => <ToggleButton key={id} value={id} sx={{ gap: 1, px: 1.5 }}>
        <Box component="span" sx={{ width: 14, height: 14, borderRadius: '50%', bgcolor: accentColors[id][mode] }}/>{accentNames[id]}
      </ToggleButton>)}
    </ToggleButtonGroup>
  </Card>;
}

const startOptions: Record<StartMode, { label: string; icon: SvgIconComponent; description: string }> = {
  desktop: { label: 'Área de trabalho', icon: DesktopWindowsOutlined, description: 'Abre nesta janela. O Modo TV fica disponível no menu.' },
  tv: { label: 'Modo TV', icon: TvOutlined, description: 'Abre direto no Modo TV, em tela cheia.' },
  auto: { label: 'Automático', icon: SportsEsportsOutlined, description: 'Abre nesta janela e entra no Modo TV quando você aperta um botão do controle.' },
};

function StartCard({ mode, disabled, run, desktop }: { mode: StartMode; disabled: boolean; run: Run; desktop?: DesktopApi }) {
  return <Card component="section" aria-labelledby="start-title" sx={{ display: 'flex', alignItems: 'center', flexWrap: 'wrap', gap: 3, mb: 2, px: 3, py: 2.5 }}>
    <Box sx={{ flex: 1, minWidth: 200 }}>
      <Typography id="start-title" variant="h2">Ao abrir o EmulaGames</Typography>
      <Typography variant="body2" sx={{ color: 'text.secondary' }}>{startOptions[mode].description}</Typography>
    </Box>
    <ToggleButtonGroup exclusive size="small" value={mode} disabled={disabled} aria-labelledby="start-title"
      onChange={(_event, value: StartMode | null) => value && run(() => desktop!.setStartMode(value))}>
      {startModes.map(id => {
        const { label, icon: Icon } = startOptions[id];
        return <ToggleButton key={id} value={id} sx={{ gap: 1, px: 1.75 }}><Icon fontSize="small"/>{label}</ToggleButton>;
      })}
    </ToggleButtonGroup>
  </Card>;
}

const updateDescriptions: Record<UpdateStatus['phase'], (update: UpdateStatus) => string> = {
  unsupported: () => 'As atualizações automáticas funcionam no EmulaGames instalado e no executável portátil.',
  idle: () => 'O EmulaGames procura versões novas automaticamente.',
  checking: () => 'Procurando uma versão nova…',
  current: () => 'Você está usando a versão mais recente.',
  downloading: update => 'Baixando a versão ' + update.version + '… ' + (update.percent ?? 0) + '%',
  ready: update => 'A versão ' + update.version + ' está pronta e será instalada quando você fechar o aplicativo.',
  failed: update => update.detail ?? 'Não foi possível procurar uma versão nova.',
};

function UpdateAccess({ saved, disabled, run, desktop }: { saved: boolean; disabled: boolean; run: Run; desktop?: DesktopApi }) {
  const [token, setToken] = useState('');
  return <Box component="form" sx={{ display: 'grid', gap: 1.25, flexBasis: '100%', pt: 2, borderTop: 1, borderColor: 'divider' }} onSubmit={event => {
    event.preventDefault();
    const value = token;
    setToken('');
    run(() => desktop!.setUpdateToken(value));
  }}>
    <Typography variant="caption" sx={{ color: 'text.secondary' }}>
      {saved ? 'Código de acesso salvo. ' : 'Necessário somente se o repositório das atualizações for privado. '}No GitHub, crie um código (token) com acesso somente ao repositório das atualizações e a permissão <strong>Contents: Read-only</strong>. Ele fica criptografado neste computador.
    </Typography>
    <Box sx={{ display: 'flex', flexWrap: 'wrap', gap: 1.25 }}>
      <TextField size="small" type="password" autoComplete="off" label={saved ? 'Novo código de acesso do GitHub' : 'Código de acesso do GitHub'} value={token} disabled={disabled}
        onChange={event => setToken(event.target.value)} sx={{ flex: 1, minWidth: 220 }}/>
      <Button type="submit" variant="contained" disabled={disabled || !token.trim()}>Salvar código</Button>
      <Button variant="outlined" color="inherit" disabled={disabled} onClick={() => run(() => desktop!.openUpdateTokenPage())}>Criar no GitHub</Button>
      {saved && <Button color="error" disabled={disabled} onClick={() => run(() => desktop!.clearUpdateToken())}>Remover código</Button>}
    </Box>
  </Box>;
}

function InstallCard({ disabled, run, desktop }: { disabled: boolean; run: Run; desktop?: DesktopApi }) {
  return <Card component="section" aria-labelledby="install-title" sx={{ display: 'flex', alignItems: 'center', flexWrap: 'wrap', gap: 3, mb: 2, px: 3, py: 2.5 }}>
    <Box sx={{ flex: 1, minWidth: 260 }}>
      <Typography id="install-title" variant="h2">Instalar no computador</Typography>
      <Typography variant="body2" sx={{ color: 'text.secondary' }}>
        O EmulaGames abre mais rápido e ganha atalhos na Área de Trabalho e no Menu Iniciar. Os jogos, os saves e as configurações continuam os mesmos.
      </Typography>
    </Box>
    <Button variant="contained" disabled={disabled} onClick={() => run(() => desktop!.installApp())}>Instalar agora</Button>
  </Card>;
}

function UpdateCard({ state, disabled, run, desktop }: { state: Snapshot; disabled: boolean; run: Run; desktop?: DesktopApi }) {
  const { update, version } = state;
  const working = update.phase === 'checking' || update.phase === 'downloading';
  return <Card component="section" aria-labelledby="update-title" sx={{ display: 'flex', alignItems: 'center', flexWrap: 'wrap', gap: 3, mb: 2, px: 3, py: 2.5 }}>
    <Box sx={{ flex: 1, minWidth: 200 }}>
      <Typography id="update-title" variant="h2">Atualização do EmulaGames</Typography>
      <Typography variant="body2" sx={{ color: 'text.secondary' }}>{version && 'Versão ' + version + '. '}{updateDescriptions[update.phase](update)}</Typography>
    </Box>
    {update.phase === 'ready'
      ? <Button variant="contained" disabled={disabled || !!state.session} onClick={() => run(() => desktop!.installUpdate())}>Reiniciar e atualizar</Button>
      : update.phase !== 'unsupported' && <Button variant="outlined" color="inherit" disabled={!desktop || working} aria-busy={working}
        onClick={() => { void desktop!.checkForUpdate(); }}>Procurar atualização</Button>}
    {(state.updateTokenSaved || update.phase === 'failed') && <UpdateAccess saved={state.updateTokenSaved} disabled={disabled || working} run={run} desktop={desktop}/>}
  </Card>;
}

export function SettingsPage({ state, ready, busy, run, desktop, reviewPcGames, openControls, appearance }: {
  state: Snapshot; ready: boolean; busy: boolean; run: Run; desktop?: DesktopApi; reviewPcGames: () => void; openControls: (console: ControlsConsole) => void; appearance: Appearance;
}) {
  const disabled = !desktop || busy;
  const [installing, setInstalling] = useState(false);
  const replaceable = [{ id: 'ps2', key: executables.ps2 }, { id: 'ps3', key: executables.ps3 }] as const;
  const paths: { key: SettingKey; label: string }[] = [
    { key: 'ps2BiosDirectory', label: 'Pasta de BIOS do PS2' },
  ];

  const health = platformHealth(state);
  const checks = health.flatMap(platform => platform.checks);
  const done = checks.filter(check => check.status === 'ok').length;
  const errors = checks.filter(check => check.status === 'error').length;
  const warnings = checks.length - done - errors;
  const percent = checks.length ? Math.round(done / checks.length * 100) : 0;
  const fix = (item: Fix) => {
    if (item.kind === 'pc-games') reviewPcGames();
    else if (item.kind === 'setting') run(() => desktop!.pickSetting(item.key));
    else if (item.kind === 'ps3-firmware') run(() => desktop!.openPs3FirmwarePage());
    else run(() => desktop!.addDirectory(item.platform));
  };

  const summary = [
    errors && count(errors, 'item pendente', 'itens pendentes'), warnings && count(warnings, 'aviso', 'avisos'),
  ].filter(Boolean).join(' e ');

  return <>
    <Box sx={{ mb: 3 }}>
      <Typography variant="h1">Configurações</Typography>
      <Typography variant="body2" sx={{ mt: .75, color: 'text.secondary' }}>Gerencie a aparência, a abertura, as instalações, a BIOS do PS2 e as pastas da biblioteca.</Typography>
    </Box>
    <AppearanceCard appearance={appearance}/>
    <StartCard mode={state.settings.startMode} disabled={disabled} run={run} desktop={desktop}/>
    <Card component="section" aria-labelledby="controls-card-title" sx={{ display: 'flex', alignItems: 'center', flexWrap: 'wrap', gap: 3, mb: 2, px: 3, py: 2.5 }}>
      <Box sx={{ flex: 1, minWidth: 200 }}>
        <Typography id="controls-card-title" variant="h2">Controles</Typography>
        <Typography variant="body2" sx={{ color: 'text.secondary' }}>Escolha os botões do controle e do teclado de cada jogador.</Typography>
      </Box>
      {controlsConsoles.map(console => <Button key={console} variant="outlined" color="inherit" startIcon={<SportsEsportsOutlined/>} disabled={!desktop}
        onClick={() => openControls(console)}>{platformNames[console]}</Button>)}
    </Card>
    <GeneralCard settings={state.settings} disabled={disabled} run={run} desktop={desktop}/>
    <HotkeysCard hotkeys={state.settings.hotkeys} disabled={disabled} run={run} desktop={desktop}/>
    <BackupCard disabled={disabled || !!state.session} run={run} desktop={desktop}/>
    {state.portable && <InstallCard disabled={disabled || !!state.session} run={run} desktop={desktop}/>}
    <UpdateCard state={state} disabled={disabled} run={run} desktop={desktop}/>
    <Card component="section" aria-labelledby="setup-title" sx={{ display: 'flex', alignItems: 'center', gap: 3, mb: 2, px: 3, py: 2.5 }}>
      <Box role="img" aria-label={done + ' de ' + checks.length + ' itens prontos'} sx={{ position: 'relative', display: 'grid', placeItems: 'center', flex: 'none' }}>
        <CircularProgress variant="determinate" enableTrackSlot value={percent} size={84} thickness={4.5} color="success" aria-hidden="true"/>
        <Box component="span" sx={{ position: 'absolute', fontSize: 19, fontWeight: 800 }}>{done}/{checks.length}</Box>
      </Box>
      <Box sx={{ flex: 1, minWidth: 0 }}>
        <Typography id="setup-title" variant="h2">{!ready ? 'Verificando' : summary || 'Tudo pronto para jogar'}</Typography>
        <Typography variant="body2" sx={{ mt: .5, color: 'text.secondary' }}>Cada plataforma mostra o que foi detectado e o que precisa de ação.</Typography>
      </Box>
      <Button variant="contained" size="large" startIcon={<Refresh/>} disabled={disabled} onClick={() => run(() => desktop!.refresh())}>Detectar novamente</Button>
    </Card>
    <Box sx={{ ...twoColumns, alignItems: 'stretch', mb: 3.75 }}>
      {health.map(platform => {
        const status: CheckStatus = (['error', 'warning'] as const).find(item => platform.checks.some(check => check.status === item)) ?? 'ok';
        return <Card component="section" key={platform.id} aria-labelledby={'setup-' + platform.id}>
          <CardHeader avatar={<PlatformMark id={platform.id}/>} title={platformNames[platform.id]} subheader={emulatorOf(platform.id)}
            slotProps={{ title: { id: 'setup-' + platform.id, component: 'h3', variant: 'h3' }, subheader: { variant: 'caption' }, action: { sx: { alignSelf: 'center', m: 0 } } }}
            action={ready ? <Chip size="small" variant={status === 'warning' ? 'filled' : 'outlined'} color={statuses[status].color} label={statuses[status].platform}/>
              : <Chip size="small" variant="outlined" label="Verificando"/>}/>
          <List disablePadding>
            {platform.checks.map(({ status: current, label, detail, fix: action }) => {
              const StatusIcon = statuses[current].icon;
              return <ListItem key={label} sx={{ gap: 1.5, minHeight: 62, borderTop: 1, borderColor: 'divider' }}>
                <ListItemIcon sx={{ minWidth: 0 }}><StatusIcon color={statuses[current].color} titleAccess={statuses[current].label}/></ListItemIcon>
                <ListItemText primary={label} secondary={detail} sx={{ minWidth: 0 }} slotProps={{
                  primary: { sx: { fontSize: 13, fontWeight: 600 } }, secondary: { noWrap: true, title: detail, sx: { fontSize: 12 } },
                }}/>
                {action && <Button variant="outlined" color="inherit" disabled={disabled && action.kind !== 'pc-games'} onClick={() => fix(action)} sx={{ flex: 'none' }}>{action.label}</Button>}
              </ListItem>;
            })}
          </List>
        </Card>;
      })}
    </Box>
    <Typography variant="h2" sx={{ mb: 1.5 }}>Detalhes</Typography>
    <Box sx={twoColumns}>
      <Card component="section" aria-labelledby="installation-title" sx={{ p: 2.25 }}>
        <Typography id="installation-title" variant="h2" component="h3">Instalações e BIOS</Typography>
        <List disablePadding sx={{ mb: 2 }}>
          {replaceable.map(({ id, key }) => {
            const { emulator } = systems[id];
            const bundled = usesBundled(state, id);
            return <ListItem key={id} disableGutters divider sx={{ gap: 1.5 }}>
              <ListItemText primary={emulator} secondary={bundled ? 'Integrado ao EmulaGames · versão ' + state.bundled[id] : state.settings[key] || 'Caminho indisponível'} slotProps={{
                primary: { sx: { fontSize: 13, fontWeight: 600 } }, secondary: { sx: { fontSize: 12, overflowWrap: 'anywhere' } },
              }}/>
              {bundled && <Button color="inherit" disabled={disabled} aria-label={'Abrir o código-fonte do ' + emulator} onClick={() => run(() => desktop!.openSourcePage(id))}>Código-fonte</Button>}
              {!bundled && state.bundled[id] && <Button color="inherit" disabled={disabled} aria-label={'Usar o ' + emulator + ' integrado'} onClick={() => run(() => desktop!.useBundled(id))}>Usar o integrado</Button>}
              <Button variant="outlined" color="inherit" disabled={disabled} aria-label={bundled ? 'Usar outro ' + emulator : 'Alterar executável ' + emulator} onClick={() => run(() => desktop!.pickSetting(key))}>
                {bundled ? 'Usar outro' : 'Alterar'}
              </Button>
            </ListItem>;
          })}
          {usesBundled(state, 'ps3') && <ListItem disableGutters divider>
            <ListItemText primary="Dados do RPCS3" secondary={state.ps3Folder + ' · firmware, saves e jogos instalados. Não apague esta pasta.'} slotProps={{
              primary: { sx: { fontSize: 13, fontWeight: 600 } }, secondary: { sx: { fontSize: 12, overflowWrap: 'anywhere' } },
            }}/>
          </ListItem>}
          {state.bundled.snes && <ListItem disableGutters divider>
            <ListItemText primary="ares" secondary={'Integrado ao EmulaGames · versão ' + state.bundled.snes} slotProps={{
              primary: { sx: { fontSize: 13, fontWeight: 600 } }, secondary: { sx: { fontSize: 12 } },
            }}/>
          </ListItem>}
          {paths.map(({ key, label }) => <ListItem key={key} disableGutters divider sx={{ gap: 1.5 }}>
            <ListItemText primary={label} secondary={state.settings[key] || 'Caminho indisponível'} slotProps={{
              primary: { sx: { fontSize: 13, fontWeight: 600 } }, secondary: { sx: { fontSize: 12, overflowWrap: 'anywhere' } },
            }}/>
            <Button variant="outlined" color="inherit" disabled={disabled} aria-label={'Alterar ' + label} onClick={() => run(() => desktop!.pickSetting(key))}>Alterar</Button>
          </ListItem>)}
        </List>
        <TextField select fullWidth size="small" label="BIOS usada pelo PCSX2" disabled={disabled || state.bios.length === 0}
          value={state.bios.some(bios => bios.file === state.settings.ps2BiosFile) ? state.settings.ps2BiosFile : ''}
          slotProps={{ select: { displayEmpty: true }, inputLabel: { shrink: true } }}
          onChange={event => { const file = event.target.value; run(() => desktop!.setBios(file)); }}>
          {state.bios.length === 0 && <MenuItem value="">Nenhuma BIOS detectada</MenuItem>}
          {state.bios.map(bios => <MenuItem key={bios.file} value={bios.file}>{bios.label} · {bios.file}</MenuItem>)}
        </TextField>
        <Typography variant="caption" component="p" sx={{ display: 'flex', alignItems: 'center', gap: 1, mt: 2 }}>
          <StatusDot color={state.ps3Firmware ? 'success.main' : 'error.main'}/>
          {state.ps3Firmware ? 'Firmware do PS3 detectado' : 'Firmware do PS3 não detectado'}
        </Typography>
        {!state.ps3Firmware && <>
          <Box component="ol" sx={{ display: 'grid', gap: .5, my: 1.25, pl: 2.25, color: 'text.secondary', fontSize: 12 }}>
            <li>No site da PlayStation, abra <strong>Atualizar usando um computador</strong> e clique em <strong>Baixar atualização do PS3</strong>.</li>
            {usesBundled(state, 'ps3') ? <li>Clique em <strong>Instalar firmware</strong> e selecione o arquivo PS3UPDAT.PUP. A instalação leva alguns segundos.</li> : <>
              <li>Na página do PS3, clique em <strong>Abrir emulador</strong>. No RPCS3, abra <strong>File → Install Firmware</strong> e selecione o arquivo PS3UPDAT.PUP.</li>
              <li>Volte aqui e clique em <strong>Detectar novamente</strong>.</li>
            </>}
          </Box>
          <Box sx={{ display: 'flex', flexWrap: 'wrap', gap: 1 }}>
            <Button variant="outlined" color="inherit" disabled={disabled} onClick={() => run(() => desktop!.openPs3FirmwarePage())}>Baixar firmware</Button>
            {usesBundled(state, 'ps3') && <Button variant="contained" disabled={disabled || !!state.session} aria-busy={installing}
              onClick={() => { setInstalling(true); run(() => desktop!.installPs3Firmware().finally(() => setInstalling(false))); }}>{installing ? 'Instalando…' : 'Instalar firmware'}</Button>}
          </Box>
        </>}
      </Card>
      <Card component="section" aria-labelledby="directories-title" sx={{ display: 'grid', gap: 1.5, p: 2.25 }}>
        <div>
          <Typography id="directories-title" variant="h2" component="h3">Pastas de jogos</Typography>
          <Typography variant="caption" component="p" sx={{ mt: .5, color: 'text.secondary' }}>As pastas atualizam a biblioteca ao salvar. Os emuladores aplicam os caminhos na próxima abertura.</Typography>
        </div>
        {platformIds.map(id => <Box key={id} sx={{ display: 'grid', gap: 1 }}>
          <Divider/>
          <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 1.25 }}>
            <Typography variant="h3" component="h4" sx={{ fontSize: 13 }}>{systems[id].name}</Typography>
            <Button variant="outlined" color="inherit" startIcon={<Add/>} disabled={disabled} onClick={() => run(() => desktop!.addDirectory(id))}>
              Adicionar
            </Button>
          </Box>
          {state.settings.gameDirectories[id].map(path => <Box key={path} sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 1.25 }}>
            <Typography variant="caption" sx={{ color: 'text.secondary', overflowWrap: 'anywhere' }}>{path}</Typography>
            <Button color="error" size="small" disabled={disabled} aria-label={'Remover pasta ' + path} onClick={() => run(() => desktop!.removeDirectory(id, path))}>Remover</Button>
          </Box>)}
          {!state.settings.gameDirectories[id].length && <Typography variant="caption" sx={{ color: 'text.secondary' }}>{id === 'snes' ? 'Adicione uma pasta para carregar as ROMs.' : id === 'pc'
            ? 'Adicione uma pasta de instalação ou uma pasta que reúna seus jogos.'
            : 'Nenhuma pasta extra adicionada.'}</Typography>}
        </Box>)}
      </Card>
    </Box>
  </>;
}
