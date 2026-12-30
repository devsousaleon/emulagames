import { Button, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, TextField, Typography } from '@mui/material';
import type { Game } from '../../../domain/games';
import { consoleChoices, noChoices } from '../../../domain/settings';
import type { Settings } from '../../../domain/settings';
import type { DesktopApi } from '../../../shared/desktop-api';
import type { Run } from '../integration/useDesktopState';
import { generalRows } from './GeneralCard';

export function GameQualityDialog({ game, settings, disabled, close, run, desktop }: {
  game: Game; settings: Settings; disabled: boolean; close: () => void; run: Run; desktop: DesktopApi;
}) {
  const choices = { ...noChoices, ...settings.gameGeneral[game.id] };
  const inherited = consoleChoices(settings, game.console);
  const changed = Object.values(choices).some(value => value !== null);
  return <Dialog open onClose={close} fullWidth maxWidth="sm" aria-labelledby="game-quality-title">
    <DialogTitle id="game-quality-title">Imagem e som de {game.name}</DialogTitle>
    <DialogContent sx={{ display: 'grid', gap: 2 }}>
      <Typography variant="body2" sx={{ color: 'text.secondary' }}>
        As escolhas valem só para este jogo, a partir da próxima abertura. O restante segue as Configurações.
      </Typography>
      {generalRows.filter(row => row.console ? row.console === game.console : row.except !== game.console).map(({ key, label, detail, options }) => {
        const console = options.find(option => option.value === inherited[key])?.label ?? 'padrão do emulador';
        return <TextField key={key} select fullWidth size="small" label={label} helperText={detail} disabled={disabled} value={String(choices[key])}
          onChange={event => {
            const value = options.find(option => String(option.value) === event.target.value)?.value ?? null;
            run(() => desktop.setGeneral(game.console, { ...choices, [key]: value }, game.id));
          }}>
          <MenuItem value="null">Igual ao console ({console})</MenuItem>
          {options.map(option => <MenuItem key={String(option.value)} value={String(option.value)}>{option.label}</MenuItem>)}
        </TextField>;
      })}
    </DialogContent>
    <DialogActions>
      <Button color="inherit" disabled={disabled || !changed} onClick={() => run(() => desktop.setGeneral(game.console, noChoices, game.id))}>Voltar ao do console</Button>
      <Button variant="contained" onClick={close}>Concluir</Button>
    </DialogActions>
  </Dialog>;
}
