import Close from '@mui/icons-material/Close';
import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogTitle from '@mui/material/DialogTitle';
import FormControl from '@mui/material/FormControl';
import FormControlLabel from '@mui/material/FormControlLabel';
import IconButton from '@mui/material/IconButton';
import InputLabel from '@mui/material/InputLabel';
import MenuItem from '@mui/material/MenuItem';
import Select from '@mui/material/Select';
import Slider from '@mui/material/Slider';
import Switch from '@mui/material/Switch';
import ToggleButton from '@mui/material/ToggleButton';
import ToggleButtonGroup from '@mui/material/ToggleButtonGroup';
import Typography from '@mui/material/Typography';
import { alpha } from '@mui/material/styles';
import { useEffect, useState } from 'react';
import type { ControlButton, ControllerPort, Controls, ControlsConsole } from '../../../domain/controls';
import type { DesktopApi } from '../../../shared/desktop-api';
import { emulatorOf, platformNames } from '../app/games';
import { assign, inputKind, inputLabel, keyInput, physicalKeyInput, repeatedInputs, onDevice, withoutDevice } from '../integration/controlInput';
import type { InputKind } from '../integration/controlInput';
import { useInputs } from '../integration/useInputs';

const groups: { title: string; buttons: [ControlButton, string][] }[] = [
  { title: 'Botões', buttons: [['A', 'A'], ['B', 'B'], ['X', 'X'], ['Y', 'Y'], ['Cross', '✕ Xis'], ['Circle', '○ Círculo'], ['Square', '□ Quadrado'], ['Triangle', '△ Triângulo']] },
  { title: 'Direcional', buttons: [['Up', 'Para cima'], ['Down', 'Para baixo'], ['Left', 'Esquerda'], ['Right', 'Direita']] },
  { title: 'Analógico esquerdo', buttons: [['LUp', 'Para cima'], ['LDown', 'Para baixo'], ['LLeft', 'Esquerda'], ['LRight', 'Direita'], ['L3', 'L3 (apertar)']] },
  { title: 'Analógico direito', buttons: [['RUp', 'Para cima'], ['RDown', 'Para baixo'], ['RLeft', 'Esquerda'], ['RRight', 'Direita'], ['R3', 'R3 (apertar)']] },
  { title: 'Ombros e gatilhos', buttons: [['L', 'L'], ['R', 'R'], ['L1', 'L1'], ['R1', 'R1'], ['L2', 'L2'], ['R2', 'R2']] },
  { title: 'Sistema', buttons: [['Start', 'Start'], ['Select', 'Select'], ['Analog', 'Analog'], ['PS', 'Botão PS']] },
];
const kinds: { kind: InputKind; label: string; prompt: string }[] = [
  { kind: 'pad', label: 'Controle', prompt: 'Aperte no controle…' }, { kind: 'keyboard', label: 'Teclado', prompt: 'Aperte uma tecla…' },
];

// Only the PS3 chooses a device, and RPCS3 numbers each kind of controller separately.
const devices = [
  ...[0, 1, 2, 3].map(index => ({ id: 'SDL-' + index, name: 'Controle ' + (index + 1) })),
  ...[0, 1].map(index => ({ id: 'DualSense-' + index, name: 'DualSense ' + (index + 1) })),
  ...[0, 1].map(index => ({ id: 'DualShock4-' + index, name: 'DualShock 4 ' + (index + 1) })),
  { id: 'Keyboard', name: 'Teclado' },
];
const modelNames = { DualSense: 'DualSense', DualShock4: 'DualShock 4' };

type Capture = { button: ControlButton; kind: InputKind };

function Level({ label, value, minimum, maximum, step, disabled, change }: {
  label: string; value: number; minimum: number; maximum: number; step: number; disabled: boolean; change: (value: number) => void;
}) {
  return <Box sx={{ flex: 1, minWidth: 200, maxWidth: 340 }}>
    <Typography variant="body2" component="div" sx={{ display: 'flex', justifyContent: 'space-between', color: disabled ? 'text.disabled' : undefined }}>
      <span>{label}</span><span>{value}%</span>
    </Typography>
    <Slider size="small" aria-label={label} value={value} min={minimum} max={maximum} step={step} disabled={disabled}
      getAriaValueText={current => current + '%'} onChange={(_event, current) => change(current as number)}/>
  </Box>;
}

export type ControlsTarget = { console: ControlsConsole; game?: { id: string; name: string } };

export function ControlsDialog({ console, game, desktop, locked, close }: ControlsTarget & { desktop: DesktopApi; locked: boolean; close: () => void }) {
  const [controls, setControls] = useState<Controls | null>(null);
  const [changed, setChanged] = useState(false);
  const [player, setPlayer] = useState(0);
  const [capture, setCapture] = useState<Capture | null>(null);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');

  useEffect(() => {
    desktop.controls(console, game?.id).then(setControls).catch((failure: Error) => setError(failure.message));
  }, [console, game?.id, desktop]);

  const port = controls?.ports[player];
  const emulator = emulatorOf(console);
  // A device that only the emulator knows is shown, but not changed here.
  const foreign = !!port?.device && !devices.some(device => device.id === port.device);
  const readOnly = saving || !port?.connected || foreign;
  const columns = !port?.device ? kinds : foreign ? kinds.slice(0, 1) : kinds.filter(({ kind }) => kind === inputKind(port.device + '/'));
  const grid = '104px repeat(' + columns.length + ', minmax(0, 1fr))';
  const change = (update: (current: ControllerPort) => ControllerPort) => {
    setChanged(true);
    setControls(current => current && { ...current, ports: current.ports.map((item, index) => index === player ? update(item) : item) });
  };
  const { pressed, unsupported, playStation } = useInputs(capture?.kind ?? null, console === 'snes' ? physicalKeyInput : keyInput, input => {
    if (input && capture) change(current => assign(current, capture.button, capture.kind, input));
    setCapture(null);
  });

  const save = (ports: ControllerPort[] | null) => {
    setError('');
    setSaving(true);
    desktop.saveControls(console, ports, game?.id).then(close).catch((failure: Error) => setError(failure.message)).finally(() => setSaving(false));
  };

  const pressedNames = new Set(pressed.map(withoutDevice));
  const suggested = console === 'ps3' && port?.connected && playStation && !port.device?.startsWith(playStation) ? playStation : null;
  const useDevice = (device: string) => {
    setCapture(null);
    change(current => onDevice(current, device, controls!.defaults));
  };
  const repeated = port ? repeatedInputs(port) : new Set<string>();
  const cell = (button: ControlButton, name: string, { kind, label, prompt }: typeof kinds[number]) => {
    const inputs = port!.bindings[button]!.filter(input => port!.device || inputKind(input) === kind);
    const listening = capture?.button === button && capture.kind === kind;
    const text = inputs.map(inputLabel).join(' ou ');
    return <Box key={kind} sx={{ display: 'flex', alignItems: 'center', minWidth: 0 }}>
      <Button variant="outlined" color={listening ? 'primary' : inputs.some(input => repeated.has(input)) ? 'warning' : 'inherit'} size="small" disabled={readOnly}
        aria-label={name + ', ' + label + ': ' + (listening ? prompt : text || 'sem comando')} title={text}
        onClick={() => setCapture(listening ? null : { button, kind })} sx={{ flex: 1, minWidth: 0, minHeight: 32, fontWeight: 500 }}>
        <Box component="span" sx={{ overflow: 'hidden', textOverflow: 'ellipsis', color: text || listening ? undefined : 'text.secondary' }}>{listening ? prompt : text || '—'}</Box>
      </Button>
      <IconButton size="small" aria-label={'Limpar ' + name + ', ' + label} disabled={readOnly || !inputs.length}
        onClick={() => { setCapture(null); change(current => assign(current, button, kind, null)); }} sx={{ visibility: inputs.length ? 'visible' : 'hidden' }}><Close sx={{ fontSize: 15 }}/></IconButton>
    </Box>;
  };

  // A click outside must not discard changes that were not saved.
  return <Dialog open fullWidth maxWidth="lg" onClose={(_event, reason) => { if (!saving && !(changed && reason === 'backdropClick')) close(); }} aria-labelledby="controls-title">
    <DialogTitle id="controls-title" sx={{ pb: 1 }}>{game ? 'Controles de ' + game.name : 'Controles do ' + platformNames[console]}</DialogTitle>
    <DialogContent sx={{ display: 'grid', gap: 2, alignContent: 'start' }}>
      <Typography variant="body2" sx={{ color: 'text.secondary' }}>
        Clique em um campo e aperte o botão desejado. Esc cancela. Quando você aperta algo já configurado, a linha correspondente se destaca.
      </Typography>
      {game && controls && <Alert severity="info" action={controls.own && <Button color="inherit" size="small" disabled={saving || locked} onClick={() => save(null)}>Usar os gerais</Button>}>
        {controls.own ? 'Este jogo tem controles próprios.' : 'Este jogo usa os controles gerais do ' + platformNames[console] + '. Se você salvar aqui, ele passa a ter os próprios.'}
      </Alert>}
      {error && <Alert severity="error">{error}</Alert>}
      {locked && <Alert severity="info">Encerre a sessão atual para salvar alterações nos controles.</Alert>}
      {unsupported && <Alert severity="warning">Um dos controles conectados não tem o formato padrão e não pode ser lido aqui. Configure-o no {emulator}, em <strong>Abrir emulador</strong>.</Alert>}
      {suggested && <Alert severity="info" action={<Button color="inherit" size="small" disabled={saving} onClick={() => useDevice(suggested + '-0')}>Usar {modelNames[suggested]}</Button>}>
        Há um {modelNames[suggested]} conectado. O PS3 precisa que ele seja escolhido como dispositivo.
      </Alert>}
      {port && <>
        <Box sx={{ display: 'flex', alignItems: 'center', flexWrap: 'wrap', gap: 2 }}>
          <ToggleButtonGroup exclusive size="small" value={player} aria-label="Jogador" onChange={(_event, value: number | null) => {
            if (value === null) return;
            setCapture(null);
            setPlayer(value);
          }}>
            {controls.ports.map((_port, index) => <ToggleButton key={index} value={index} sx={{ px: 2 }}>Jogador {index + 1}</ToggleButton>)}
          </ToggleButtonGroup>
          <FormControlLabel label="Conectado" control={<Switch checked={port.connected} disabled={saving}
            onChange={event => { const connected = event.target.checked; setCapture(null); change(current => ({ ...current, connected })); }}/>}/>
          {port.device && <FormControl size="small" sx={{ minWidth: 150 }}>
            <InputLabel id="controls-device">Dispositivo</InputLabel>
            <Select labelId="controls-device" label="Dispositivo" value={port.device} disabled={saving || !port.connected}
              onChange={event => useDevice(event.target.value)}>
              {foreign && <MenuItem value={port.device}>{port.device}</MenuItem>}
              {devices.map(({ id, name }) => <MenuItem key={id} value={id}>{name}</MenuItem>)}
            </Select>
          </FormControl>}
          {console !== 'snes' && <FormControlLabel label="Vibração" control={<Switch checked={port.vibration} disabled={readOnly || port.device === 'Keyboard'}
            onChange={event => { const vibration = event.target.checked; change(current => ({ ...current, vibration })); }}/>}/>}
          <Button color="inherit" disabled={saving || foreign} onClick={() => {
            setCapture(null);
            change(current => current.device ? { ...onDevice({ ...current, device: null }, current.device, controls.defaults), vibration: true, vibrationStrength: 100, deadZone: controls.defaults[0]!.deadZone }
              : { ...controls.defaults[player]!, connected: current.connected });
          }} sx={{ ml: 'auto' }}>Restaurar padrão</Button>
        </Box>
        {port.deadZone != null && port.device !== 'Keyboard' && <Box sx={{ display: 'flex', flexWrap: 'wrap', columnGap: 4, rowGap: 1, px: 1 }}>
          <Level label="Zona morta dos analógicos" value={port.deadZone} minimum={0} maximum={90} step={1} disabled={readOnly}
            change={deadZone => change(current => ({ ...current, deadZone }))}/>
          <Level label="Força da vibração" value={port.vibrationStrength ?? 100} minimum={10} maximum={200} step={5} disabled={readOnly || !port.vibration}
            change={vibrationStrength => change(current => ({ ...current, vibrationStrength }))}/>
        </Box>}
        {foreign && <Alert severity="info">Este jogador usa um dispositivo configurado no {emulator} ({port.device}). Escolha outro para configurá-lo aqui.</Alert>}
        <Box sx={{ columnCount: { xs: 1, md: 2 }, columnGap: 3 }}>
          {groups.filter(({ buttons }) => buttons.some(([button]) => port.bindings[button])).map(({ title, buttons }) => <Box component="section" key={title} aria-label={title} sx={{ breakInside: 'avoid', mb: 2 }}>
            <Box sx={{ display: 'grid', gridTemplateColumns: grid, gap: 1, px: 1, mb: .5, color: 'text.secondary' }}>
              <Typography variant="h3" component="h3" sx={{ color: 'text.primary', fontSize: 13, whiteSpace: 'nowrap' }}>{title}</Typography>
              {columns.map(({ kind, label }) => <Typography key={kind} variant="caption" sx={{ textAlign: 'right', pr: 4 }}>{label}</Typography>)}
            </Box>
            {buttons.filter(([button]) => port.bindings[button]).map(([button, name]) => <Box key={button} data-button={button} data-pressed={port.bindings[button]!.some(input => port.device ? pressedNames.has(withoutDevice(input)) : pressed.includes(input)) || undefined} sx={theme => ({
              display: 'grid', gridTemplateColumns: grid, alignItems: 'center', gap: 1, px: 1, py: .4, borderRadius: 1,
              '&[data-pressed]': { bgcolor: alpha(theme.palette.primary.main, .2) },
            })}>
              <Typography variant="body2" sx={{ whiteSpace: 'nowrap' }}>{name}</Typography>
              {columns.map(kind => cell(button, title + ' ' + name, kind))}
            </Box>)}
          </Box>)}
        </Box>
        {repeated.size > 0 && port.connected && <Alert severity="warning">Os campos em amarelo usam o mesmo comando em mais de um botão.</Alert>}
      </>}
    </DialogContent>
    <DialogActions sx={{ px: 3, pb: 2.5 }}>
      <Button color="inherit" disabled={saving} onClick={close}>Cancelar</Button>
      <Button variant="contained" disabled={!changed || saving || locked} onClick={() => save(controls!.ports)}>Salvar</Button>
    </DialogActions>
  </Dialog>;
}
