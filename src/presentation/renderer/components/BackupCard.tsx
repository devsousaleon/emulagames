import { Alert, Box, Button, Card, Dialog, DialogActions, DialogContent, DialogContentText, DialogTitle, Typography } from '@mui/material';
import { useState } from 'react';
import type { DesktopApi, SaveBackupResult } from '../../../shared/desktop-api';
import { platformNames } from '../app/games';
import type { Run } from '../integration/useDesktopState';

const names = (result: SaveBackupResult) => new Intl.ListFormat('pt-BR').format(result.consoles.map(id => platformNames[id]));

export function BackupCard({ disabled, run, desktop }: { disabled: boolean; run: Run; desktop?: DesktopApi }) {
  const [done, setDone] = useState('');
  const [confirming, setConfirming] = useState(false);
  const start = (action: () => Promise<SaveBackupResult | null>, message: (result: SaveBackupResult) => string) => {
    setDone('');
    setConfirming(false);
    run(async () => {
      const result = await action();
      if (result) setDone(message(result));
    });
  };
  return <Card component="section" aria-labelledby="backup-title" sx={{ display: 'flex', alignItems: 'center', flexWrap: 'wrap', gap: 2, mb: 2, px: 3, py: 2.5 }}>
    <Box sx={{ flex: 1, minWidth: 260 }}>
      <Typography id="backup-title" variant="h2">Backup dos saves</Typography>
      <Typography variant="body2" sx={{ color: 'text.secondary' }}>
        Guarda em um arquivo os saves do PlayStation 2, do PlayStation 3 e do Super Nintendo. Os estados salvos pelos atalhos ficam de fora.
      </Typography>
    </Box>
    <Button variant="contained" disabled={disabled} onClick={() => start(() => desktop!.backupSaves(), result => 'Backup de ' + names(result) + ' criado em ' + result.file)}>Fazer backup</Button>
    <Button variant="outlined" color="inherit" disabled={disabled} onClick={() => setConfirming(true)}>Restaurar</Button>
    {done && <Alert severity="success" onClose={() => setDone('')} sx={{ flexBasis: '100%', overflowWrap: 'anywhere' }}>{done}</Alert>}
    <Dialog open={confirming} onClose={() => setConfirming(false)} aria-labelledby="restore-title">
      <DialogTitle id="restore-title">Restaurar os saves?</DialogTitle>
      <DialogContent>
        <DialogContentText>
          Os saves que estão no backup substituem os atuais, inclusive os cartões de memória inteiros do PlayStation 2. Os que não estão nele continuam como estão. Antes de trocar, o EmulaGames guarda uma cópia dos atuais.
        </DialogContentText>
      </DialogContent>
      <DialogActions>
        <Button color="inherit" onClick={() => setConfirming(false)}>Cancelar</Button>
        <Button variant="contained" onClick={() => start(() => desktop!.restoreSaves(), result => 'Saves de ' + names(result) + ' restaurados. Os anteriores ficaram em ' + result.file)}>Escolher o backup</Button>
      </DialogActions>
    </Dialog>
  </Card>;
}
