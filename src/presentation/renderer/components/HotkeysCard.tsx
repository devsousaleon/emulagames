import { Box, Card, FormControlLabel, MenuItem, Switch, TextField, Typography } from '@mui/material';
import type { DesktopApi } from '../../../shared/desktop-api';
import { hotkeyActions, hotkeyKeys, withHotkey } from '../../../domain/settings';
import type { HotkeyAction, Hotkeys } from '../../../domain/settings';
import type { Run } from '../integration/useDesktopState';

const labels: Record<HotkeyAction, string> = {
  saveState: 'Salvar estado', loadState: 'Carregar estado', pause: 'Pausar', restart: 'Reiniciar o jogo',
  screenshot: 'Capturar a tela', mute: 'Ligar ou desligar o som', volumeDown: 'Diminuir o volume', volumeUp: 'Aumentar o volume',
};

export function HotkeysCard({ hotkeys, disabled, run, desktop }: { hotkeys: Hotkeys; disabled: boolean; run: Run; desktop?: DesktopApi }) {
  const save = (changed: Hotkeys) => run(() => desktop!.setHotkeys(changed));
  return <Card component="section" aria-labelledby="hotkeys-title" sx={{ mb: 2, px: 3, py: 2.5 }}>
    <Box sx={{ display: 'flex', alignItems: 'center', flexWrap: 'wrap', gap: 3 }}>
      <Box sx={{ flex: 1, minWidth: 200 }}>
        <Typography id="hotkeys-title" variant="h2">Atalhos</Typography>
        <Typography variant="body2" sx={{ color: 'text.secondary' }}>
          {hotkeys.enabled ? 'As mesmas teclas em todos os consoles, a partir da próxima abertura de um jogo.' : 'Cada emulador usa as próprias teclas.'}
        </Typography>
      </Box>
      <FormControlLabel label="Usar as mesmas teclas em todos" control={<Switch checked={hotkeys.enabled} disabled={disabled}
        onChange={event => save({ ...hotkeys, enabled: event.target.checked })}/>}/>
    </Box>
    <Box sx={{ display: 'flex', alignItems: 'center', flexWrap: 'wrap', gap: 3, mt: 1.5, pt: 1.5, borderTop: 1, borderColor: 'divider' }}>
      <Box sx={{ flex: 1, minWidth: 200 }}>
        <Typography variant="h3">No controle</Typography>
        <Typography variant="body2" sx={{ color: 'text.secondary' }}>
          Segure Select e R1 para salvar o estado, Select e L1 para carregar, ou Select e Start por um segundo para encerrar o jogo.
          {hotkeys.gamepad && !hotkeys.enabled && hotkeys.saveState && hotkeys.loadState && ' As teclas ' + hotkeys.saveState + ' e ' + hotkeys.loadState + ' também passam a salvar e carregar em todos os consoles.'}
        </Typography>
      </Box>
      <FormControlLabel label="Usar atalhos no controle" control={<Switch checked={hotkeys.gamepad} disabled={disabled}
        onChange={event => save({ ...hotkeys, gamepad: event.target.checked })}/>}/>
    </Box>
    {hotkeys.enabled && <>
      <Box sx={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(200px, 1fr))', gap: 1.75, mt: 2.25 }}>
        {hotkeyActions.map(action => <TextField key={action} select fullWidth size="small" label={labels[action]} disabled={disabled} value={hotkeys[action] ?? ''}
          slotProps={{ select: { displayEmpty: true }, inputLabel: { shrink: true } }} onChange={event => save(withHotkey(hotkeys, action, event.target.value || null))}>
          <MenuItem value="">Sem tecla</MenuItem>
          {hotkeyKeys.map(key => <MenuItem key={key} value={key}>{key}</MenuItem>)}
        </TextField>)}
      </Box>
      <Typography variant="caption" component="p" sx={{ mt: 1.25, color: 'text.secondary' }}>
        F11 fica para a tela cheia. No PlayStation 3, carregar abre o último estado salvo, e reiniciar também, quando existe um. Alguns jogos dele ficam com defeitos na imagem depois disso, então salve também dentro do jogo.
      </Typography>
    </>}
  </Card>;
}
