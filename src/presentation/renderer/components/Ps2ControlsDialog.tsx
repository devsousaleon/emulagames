import Close from '@mui/icons-material/Close';
import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogTitle from '@mui/material/DialogTitle';
import FormControlLabel from '@mui/material/FormControlLabel';
import IconButton from '@mui/material/IconButton';
import Switch from '@mui/material/Switch';
import ToggleButton from '@mui/material/ToggleButton';
import ToggleButtonGroup from '@mui/material/ToggleButtonGroup';
import Typography from '@mui/material/Typography';
import { alpha } from '@mui/material/styles';
import { useEffect, useState } from 'react';
import type { ControllerPort, Ps2Button, Ps2Controls } from '../../../domain/controls';
import type { DesktopApi } from '../../../shared/desktop-api';
import { assign, inputKind, inputLabel, repeatedInputs } from '../integration/ps2Input';
import type { InputKind } from '../integration/ps2Input';
import { useInputs } from '../integration/useInputs';

const groups: { title: string; buttons: [Ps2Button, string][] }[] = [
  { title: 'Botões', buttons: [['Cross', '✕ Xis'], ['Circle', '○ Círculo'], ['Square', '□ Quadrado'], ['Triangle', '△ Triângulo']] },
  { title: 'Direcional', buttons: [['Up', 'Para cima'], ['Down', 'Para baixo'], ['Left', 'Esquerda'], ['Right', 'Direita']] },
  { title: 'Analógico esquerdo', buttons: [['LUp', 'Para cima'], ['LDown', 'Para baixo'], ['LLeft', 'Esquerda'], ['LRight', 'Direita'], ['L3', 'L3 (apertar)']] },
  { title: 'Analógico direito', buttons: [['RUp', 'Para cima'], ['RDown', 'Para baixo'], ['RLeft', 'Esquerda'], ['RRight', 'Direita'], ['R3', 'R3 (apertar)']] },
  { title: 'Ombros e gatilhos', buttons: [['L1', 'L1'], ['R1', 'R1'], ['L2', 'L2'], ['R2', 'R2']] },
  { title: 'Sistema', buttons: [['Start', 'Start'], ['Select', 'Select'], ['Analog', 'Analog']] },
];
const kinds: { kind: InputKind; label: string; prompt: string }[] = [
  { kind: 'pad', label: 'Controle', prompt: 'Aperte no controle…' }, { kind: 'keyboard', label: 'Teclado', prompt: 'Aperte uma tecla…' },
];

type Capture = { button: Ps2Button; kind: InputKind };

export function Ps2ControlsDialog({ desktop, locked, close }: { desktop: DesktopApi; locked: boolean; close: () => void }) {
  const [controls, setControls] = useState<Ps2Controls | null>(null);
  const [changed, setChanged] = useState(false);
  const [player, setPlayer] = useState(0);
  const [capture, setCapture] = useState<Capture | null>(null);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');

  useEffect(() => {
    desktop.ps2Controls().then(setControls).catch((failure: Error) => setError(failure.message));
  }, [desktop]);

  const port = controls?.ports[player];
  const change = (update: (current: ControllerPort) => ControllerPort) => {
    setChanged(true);
    setControls(current => current && { ...current, ports: current.ports.map((item, index) => index === player ? update(item) : item) });
  };
  const { pressed, unsupported } = useInputs(capture?.kind ?? null, input => {
    if (input && capture) change(current => assign(current, capture.button, capture.kind, input));
    setCapture(null);
  });

  const save = () => {
    setError('');
    setSaving(true);
    desktop.savePs2Controls(controls!.ports).then(close).catch((failure: Error) => setError(failure.message)).finally(() => setSaving(false));
  };

  const repeated = port ? repeatedInputs(port) : new Set<string>();
  const cell = (button: Ps2Button, name: string, { kind, label, prompt }: typeof kinds[number]) => {
    const inputs = port!.bindings[button].filter(input => inputKind(input) === kind);
    const listening = capture?.button === button && capture.kind === kind;
    const text = inputs.map(inputLabel).join(' ou ');
    return <Box key={kind} sx={{ display: 'flex', alignItems: 'center', minWidth: 0 }}>
      <Button variant="outlined" color={listening ? 'primary' : inputs.some(input => repeated.has(input)) ? 'warning' : 'inherit'} size="small" disabled={saving || !port!.connected}
        aria-label={name + ', ' + label + ': ' + (listening ? prompt : text || 'sem comando')} title={text}
        onClick={() => setCapture(listening ? null : { button, kind })} sx={{ flex: 1, minWidth: 0, minHeight: 32, fontWeight: 500 }}>
        <Box component="span" sx={{ overflow: 'hidden', textOverflow: 'ellipsis', color: text || listening ? undefined : 'text.secondary' }}>{listening ? prompt : text || '—'}</Box>
      </Button>
      <IconButton size="small" aria-label={'Limpar ' + name + ', ' + label} disabled={saving || !port!.connected || !inputs.length}
        onClick={() => { setCapture(null); change(current => assign(current, button, kind, null)); }} sx={{ visibility: inputs.length ? 'visible' : 'hidden' }}><Close sx={{ fontSize: 15 }}/></IconButton>
    </Box>;
  };

  // A click outside must not discard changes that were not saved.
  return <Dialog open fullWidth maxWidth="lg" onClose={(_event, reason) => { if (!saving && !(changed && reason === 'backdropClick')) close(); }} aria-labelledby="controls-title">
    <DialogTitle id="controls-title" sx={{ pb: 1 }}>Controles do PlayStation 2</DialogTitle>
    <DialogContent sx={{ display: 'grid', gap: 2, alignContent: 'start' }}>
      <Typography variant="body2" sx={{ color: 'text.secondary' }}>
        Clique em um campo e aperte o botão desejado. Esc cancela. Quando você aperta algo já configurado, a linha correspondente se destaca.
      </Typography>
      {error && <Alert severity="error">{error}</Alert>}
      {locked && <Alert severity="info">Encerre a sessão atual para salvar alterações nos controles.</Alert>}
      {unsupported && <Alert severity="warning">Um dos controles conectados não tem o formato padrão e não pode ser lido aqui. Configure-o em <strong>Abrir emulador → Configurações → Controles</strong>.</Alert>}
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
          <FormControlLabel label="Vibração" control={<Switch checked={port.vibration} disabled={saving || !port.connected}
            onChange={event => { const vibration = event.target.checked; change(current => ({ ...current, vibration })); }}/>}/>
          <Button color="inherit" disabled={saving} onClick={() => { setCapture(null); change(current => ({ ...controls.defaults[player]!, connected: current.connected })); }} sx={{ ml: 'auto' }}>Restaurar padrão</Button>
        </Box>
        <Box sx={{ columnCount: { xs: 1, md: 2 }, columnGap: 3 }}>
          {groups.map(({ title, buttons }) => <Box component="section" key={title} aria-label={title} sx={{ breakInside: 'avoid', mb: 2 }}>
            <Box sx={{ display: 'grid', gridTemplateColumns: '104px repeat(2, minmax(0, 1fr))', gap: 1, px: 1, mb: .5, color: 'text.secondary' }}>
              <Typography variant="h3" component="h3" sx={{ color: 'text.primary', fontSize: 13, whiteSpace: 'nowrap' }}>{title}</Typography>
              {kinds.map(({ kind, label }) => <Typography key={kind} variant="caption" sx={{ textAlign: 'right', pr: 4 }}>{label}</Typography>)}
            </Box>
            {buttons.map(([button, name]) => <Box key={button} data-button={button} data-pressed={port.bindings[button].some(input => pressed.includes(input)) || undefined} sx={theme => ({
              display: 'grid', gridTemplateColumns: '104px repeat(2, minmax(0, 1fr))', alignItems: 'center', gap: 1, px: 1, py: .4, borderRadius: 1,
              '&[data-pressed]': { bgcolor: alpha(theme.palette.primary.main, .2) },
            })}>
              <Typography variant="body2" sx={{ whiteSpace: 'nowrap' }}>{name}</Typography>
              {kinds.map(kind => cell(button, title + ' ' + name, kind))}
            </Box>)}
          </Box>)}
        </Box>
        {repeated.size > 0 && port.connected && <Alert severity="warning">Os campos em amarelo usam o mesmo comando em mais de um botão.</Alert>}
      </>}
    </DialogContent>
    <DialogActions sx={{ px: 3, pb: 2.5 }}>
      <Button color="inherit" disabled={saving} onClick={close}>Cancelar</Button>
      <Button variant="contained" disabled={!changed || saving || locked} onClick={save}>Salvar</Button>
    </DialogActions>
  </Dialog>;
}
