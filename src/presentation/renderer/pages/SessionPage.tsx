import CropSquare from '@mui/icons-material/CropSquare';
import FilterNone from '@mui/icons-material/FilterNone';
import Fullscreen from '@mui/icons-material/Fullscreen';
import Minimize from '@mui/icons-material/Minimize';
import OpenInNew from '@mui/icons-material/OpenInNew';
import SmartDisplayOutlined from '@mui/icons-material/SmartDisplayOutlined';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import IconButton from '@mui/material/IconButton';
import NativeSelect from '@mui/material/NativeSelect';
import Typography from '@mui/material/Typography';
import { useState } from 'react';
import type { ReactNode } from 'react';
import { systems } from '../../../domain/games';
import type { DisplayMode, Session } from '../../../domain/session';
import type { DesktopApi } from '../../../shared/desktop-api';
import { PlatformMark } from '../components/Marks';
import type { Run } from '../integration/useDesktopState';
import { useGameViewport } from '../integration/useGameViewport';

const row = { display: 'flex', alignItems: 'center', gap: 1.25 };
const column = { display: 'flex', flexDirection: 'column', flex: 1, minHeight: 0 };

const phaseLabels = {
  starting: 'Iniciando sessão',
  embedded: 'Janela integrada',
  waiting: 'Aguardando janela',
  external: 'Janela destacada',
  closing: 'Aguardando encerramento',
};

export function SessionPage({ session, busy, run, refreshButton, desktop }: {
  session: Session; busy: boolean; run: Run; refreshButton: ReactNode; desktop: DesktopApi;
}) {
  const viewport = useGameViewport(desktop);
  const [noticeSeen, setNoticeSeen] = useState(false);

  const description = session.detail ?? (session.phase === 'external'
    ? 'A sessão está na janela original.'
    : session.phase === 'waiting'
      ? 'A janela pode estar carregando ou exibindo uma confirmação. Use Destacar para acessá-la.'
      : session.phase === 'closing'
        ? 'Conclua a confirmação na janela do jogo, se ela aparecer.'
        : 'A janela do jogo aparecerá aqui.');
  const platform = session.console === 'pc' ? 'Windows' : systems[session.console].emulator;
  const windowSize = session.windowSize ? ' · ' + session.windowSize.width + ' × ' + session.windowSize.height : '';
  const maximizeLabel = session.maximized ? 'Restaurar janela' : 'Maximizar janela';
  const fullscreenLabel = session.fullscreen ? 'Sair da tela cheia' : 'Tela cheia';

  // The game window covers the page, so menus and tooltips here must be native to stay visible.
  return <Box component="section" aria-label="Sessão de jogo" sx={column}>
    <Box sx={{ ...row, justifyContent: 'space-between', pb: 1.5 }}>
      <Box sx={{ ...row, minWidth: 0 }}>
        <PlatformMark id={session.console}/>
        <div>
          <Typography component="h1" variant="h3" sx={{ overflowWrap: 'anywhere' }}>{session.label}</Typography>
          <Typography variant="caption" component="p" sx={{ color: 'text.secondary' }}>{platform} · {phaseLabels[session.phase]}{windowSize}</Typography>
        </div>
      </Box>
      <Box sx={row}>
        {session.phase === 'external'
          ? <Button variant="outlined" color="inherit" onClick={() => run(() => desktop.attach())}>Reintegrar</Button>
          : <Button variant="outlined" color="inherit" startIcon={<OpenInNew/>} onClick={() => run(() => desktop.detach())}>Destacar</Button>}
        <Button variant="outlined" color="error" disabled={busy || session.phase === 'closing'} onClick={() => run(() => desktop.stop())}>Encerrar</Button>
        {refreshButton}
      </Box>
    </Box>
    <Box sx={{ ...row, justifyContent: 'space-between', flexWrap: 'wrap', pb: 1.25 }}>
      <Box component="label" sx={{ ...row, fontSize: 13 }}>Exibição
        <NativeSelect value={session.displayMode} inputProps={{ 'aria-label': 'Exibição do jogo' }} sx={{ fontSize: 13 }}
          disabled={busy || session.phase !== 'embedded' || session.directWindow}
          onChange={event => { const mode = event.currentTarget.value as DisplayMode; run(() => desktop.setDisplayMode(mode)); }}>
          <option value="native">Nativo</option>
          <option value="fit">Manter proporção</option>
          <option value="stretch">Preencher painel</option>
        </NativeSelect>
      </Box>
      <Box sx={row}>
        <IconButton size="small" title="Minimizar janela" aria-label="Minimizar janela"
          onClick={() => run(() => desktop.windowAction('minimize'))}><Minimize fontSize="small"/></IconButton>
        <IconButton size="small" title={maximizeLabel} aria-label={maximizeLabel} disabled={session.fullscreen}
          onClick={() => run(() => desktop.windowAction('toggle-maximize'))}>
          {session.maximized ? <FilterNone sx={{ fontSize: 16 }}/> : <CropSquare fontSize="small"/>}
        </IconButton>
        <Button variant="outlined" color="inherit" startIcon={<Fullscreen/>} aria-pressed={session.fullscreen} disabled={busy || session.phase !== 'embedded'}
          title="Ocupar todo o monitor com o jogo. Pressione F11 para sair."
          onClick={() => run(() => desktop.windowAction('toggle-fullscreen'))}>{fullscreenLabel}</Button>
      </Box>
    </Box>
    {session.notice && !noticeSeen && <Box role="status" sx={{ ...row, justifyContent: 'space-between', pb: 1 }}>
      <Typography variant="body2">{session.notice}</Typography>
      <Button size="small" color="inherit" onClick={() => setNoticeSeen(true)} sx={{ flex: 'none' }}>Entendi</Button>
    </Box>}
    {session.phase === 'embedded' && session.detail && <Typography variant="caption" component="p" role="status" sx={{ pb: 1, color: 'text.secondary' }}>{session.detail}</Typography>}
    <Box sx={{ ...column, p: '1px', border: 1, borderColor: 'divider', borderRadius: '7px', bgcolor: 'background.paper', overflow: 'hidden' }}>
      <Box ref={viewport} aria-label="Área do jogo" sx={{ flex: 1, minHeight: 0, display: 'grid', placeItems: 'center' }}>
        {session.phase !== 'embedded' && <Box sx={{ p: 1.5, textAlign: 'center' }}>
          {session.phase === 'external' ? <OpenInNew color="primary"/> : <SmartDisplayOutlined color="primary"/>}
          <Typography variant="h3" component="h2" sx={{ my: 1 }}>{phaseLabels[session.phase]}</Typography>
          <Typography variant="body2" sx={{ color: 'text.secondary' }}>{description}</Typography>
        </Box>}
      </Box>
    </Box>
  </Box>;
}
