import { Alert, Box, Button, Card, Dialog, DialogActions, DialogContent, DialogTitle, Typography } from '@mui/material';
import { useEffect, useState } from 'react';
import type { Game } from '../../../domain/games';
import type { SavedState } from '../../../domain/session';
import type { DesktopApi } from '../../../shared/desktop-api';
import { stateTime } from '../app/games';

export function SavedStatesDialog({ game, desktop, disabled, load, close }: {
  game: Game; desktop: DesktopApi; disabled: boolean; load: (stateId: string) => void; close: () => void;
}) {
  const [states, setStates] = useState<SavedState[] | null>(null);
  const [deleting, setDeleting] = useState<string | null>(null);
  const [error, setError] = useState('');
  const report = (failure: Error) => setError(failure.message);

  useEffect(() => { desktop.savedStates(game.id).then(setStates).catch(report); }, [game.id, desktop]);

  const remove = (id: string) => {
    if (deleting !== id) return setDeleting(id);
    setDeleting(null);
    desktop.deleteSavedState(game.id, id).then(() => setStates(current => current && current.filter(state => state.id !== id))).catch(report);
  };

  return <Dialog open onClose={close} fullWidth maxWidth="md" aria-labelledby="saved-states-title">
    <DialogTitle id="saved-states-title">Estados salvos de {game.name}</DialogTitle>
    <DialogContent sx={{ display: 'grid', gap: 2 }}>
      <Typography variant="body2" sx={{ color: 'text.secondary' }}>
        O EmulaGames guarda os 10 estados mais recentes de cada jogo. Os saves feitos dentro do jogo são separados e não mudam aqui, mas carregar um estado volta também a memória do jogo àquele momento.
      </Typography>
      {error && <Alert severity="error">{error}</Alert>}
      {states?.length === 0 && <Typography>Nenhum estado salvo por aqui. Durante o jogo, use o atalho de salvar no teclado ou no controle. Veja quais são em Configurações → Atalhos.</Typography>}
      <Box component="ul" sx={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(230px, 1fr))', gap: 1.75, m: 0, p: 0, listStyle: 'none' }}>
        {states?.map(({ id, image }) => <Card key={id} component="li" variant="outlined">
          <Box sx={{ display: 'grid', placeItems: 'center', aspectRatio: '4 / 3', bgcolor: 'background.default', color: 'text.secondary', fontSize: 12 }}>
            {image ? <Box component="img" src={image} alt="" sx={{ width: '100%', height: '100%', minHeight: 0, objectFit: 'contain' }}/> : 'Sem imagem'}
          </Box>
          <Box sx={{ display: 'grid', gap: 1, p: 1.5 }}>
            <Typography sx={{ fontSize: 13, fontWeight: 600 }}>{stateTime(id)}</Typography>
            <Box sx={{ display: 'flex', gap: 1 }}>
              <Button size="small" variant="contained" disabled={disabled} aria-label={'Carregar o estado de ' + stateTime(id)} onClick={() => load(id)}>Carregar</Button>
              <Button size="small" color="error" aria-label={(deleting === id ? 'Confirmar a exclusão do' : 'Excluir o') + ' estado de ' + stateTime(id)}
                onClick={() => remove(id)}>{deleting === id ? 'Confirmar exclusão' : 'Excluir'}</Button>
            </Box>
          </Box>
        </Card>)}
      </Box>
    </DialogContent>
    <DialogActions><Button onClick={close}>Fechar</Button></DialogActions>
  </Dialog>;
}
