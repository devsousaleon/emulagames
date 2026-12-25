import Box from '@mui/material/Box';
import LinearProgress from '@mui/material/LinearProgress';
import Typography from '@mui/material/Typography';
import { alpha } from '@mui/material/styles';
import type { StartupProgress } from '../../../shared/desktop-api';

export function LoadingScreen({ progress }: { progress: StartupProgress }) {
  return <Box component="main" sx={theme => ({
    display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', minHeight: '100vh',
    backgroundImage: 'radial-gradient(ellipse at 50% 35%, ' + alpha(theme.palette.primary.main, .16) + ', transparent 62%)',
  })}>
    <Box component="img" src="./controller.png" alt="" sx={{
      width: 72, height: 72, mb: 3, animation: 'startup-spin 2.5s linear infinite', '@keyframes startup-spin': { to: { transform: 'rotate(1turn)' } },
    }}/>
    <Typography component="h1" sx={{ fontSize: 27, fontWeight: 700 }}>EmulaGames</Typography>
    <Typography role="status" sx={{ my: 1.5, color: 'text.secondary' }}>{progress.label}</Typography>
    <LinearProgress variant="determinate" value={progress.percent} aria-label="Carregamento do EmulaGames"
      sx={{ width: 'min(290px, 70vw)', height: 8, borderRadius: 4 }}/>
    <Typography variant="caption" sx={{ mt: 1.25, color: 'text.secondary' }}>{progress.percent}%</Typography>
  </Box>;
}
