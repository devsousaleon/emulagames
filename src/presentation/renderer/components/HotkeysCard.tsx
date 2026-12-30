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
        <Typography id="hotkeys-title" variant="h2">Atalhos do teclado</Typography>
        <Typography variant="body2" sx={{ color: 'text.secondary' }}>
          {hotkeys.enabled ? 'As mesmas teclas em todos os consoles, a partir da próxima abertura de um jogo.' : 'Cada emulador usa os próprios atalhos.'}
        </Typography>
      </Box>
      <FormControlLabel label="Usar os mesmos em todos" control={<Switch checked={hotkeys.enabled} disabled={disabled}
        onChange={event => save({ ...hotkeys, enabled: event.target.checked })}/>}/>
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
