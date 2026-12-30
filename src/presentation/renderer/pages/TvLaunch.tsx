import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import CircularProgress from '@mui/material/CircularProgress';
import Typography from '@mui/material/Typography';
import type { Session } from '../../../domain/session';
import type { DesktopApi } from '../../../shared/desktop-api';
import { platformNames } from '../app/games';
import { PadButton } from '../components/PadHints';
import type { Run } from '../integration/useDesktopState';
import { useTvInput } from '../integration/useTvInput';

const phases: Partial<Record<Session['phase'], { label: string; detail: string }>> = {
  starting: { label: 'Abrindo o jogo', detail: 'O jogo aparecerá em tela cheia.' },
  waiting: { label: 'O jogo está demorando para aparecer', detail: 'Ele pode estar carregando ou exibindo uma confirmação em outra janela.' },
  closing: { label: 'Encerrando o jogo', detail: 'Conclua a confirmação na janela do jogo, se ela aparecer.' },
};

export function TvLaunch({ session, gameShown, notice, busy, run, desktop }: {
  session: Session; gameShown: boolean; notice: string; busy: boolean; run: Run; desktop: DesktopApi;
}) {
  const closing = session.phase === 'closing';
  const waiting = session.phase === 'waiting';
  useTvInput(!busy && !closing, command => {
    if (command === 'back') run(() => desktop.stop());
    else if (command === 'play' && waiting) run(() => desktop.detach());
  });
  // The session outlives its window for a moment, and some games replace a launcher with another window.
  const phase = session.phase === 'starting' && gameShown
    ? { label: 'Aguardando o jogo', detail: 'A janela foi fechada ou está sendo substituída.' } : phases[session.phase];

  return <Box component="main" aria-label="Modo TV" sx={{ display: 'flex', flexDirection: 'column', height: '100vh', overflow: 'hidden', userSelect: 'none' }}>
    <Box sx={{ display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', flex: 1, px: '5vw', textAlign: 'center' }}>
      <CircularProgress size={56} aria-hidden="true"/>
      <Typography variant="overline" sx={{ mt: 4, color: 'primary.main' }}>{platformNames[session.console]}</Typography>
      <Typography component="h1" sx={{ mt: 1, fontSize: 'clamp(32px, 4.5vw, 58px)', fontWeight: 700, letterSpacing: '-.04em', lineHeight: 1.05, overflowWrap: 'anywhere' }}>{session.label}</Typography>
      <Box role="status">
        <Typography sx={{ mt: 2.5, fontSize: 20, fontWeight: 600 }}>{phase?.label}</Typography>
        <Typography sx={{ mt: .75, color: 'text.secondary', fontSize: 18 }}>{session.detail ?? session.notice ?? phase?.detail}</Typography>
      </Box>
      {notice && <Alert severity="error" sx={{ mt: 3, fontSize: 16 }}>{notice}</Alert>}
    </Box>
    <Box component="footer" sx={{ display: 'flex', gap: 4, minHeight: 69, px: '5vw', py: 2.5, borderTop: 1, borderColor: 'divider', bgcolor: 'background.paper', fontSize: 15 }}>
      {waiting && <PadButton letter="A" color="success">Mostrar a janela original</PadButton>}
      {!closing && <PadButton letter="B" color="error">Encerrar</PadButton>}
    </Box>
  </Box>;
}
