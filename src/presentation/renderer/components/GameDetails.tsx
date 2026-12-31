import Close from '@mui/icons-material/Close';
import FolderOutlined from '@mui/icons-material/FolderOutlined';
import PlayArrow from '@mui/icons-material/PlayArrow';
import SportsEsportsOutlined from '@mui/icons-material/SportsEsportsOutlined';
import HistoryOutlined from '@mui/icons-material/HistoryOutlined';
import TuneOutlined from '@mui/icons-material/TuneOutlined';
import Star from '@mui/icons-material/Star';
import StarBorder from '@mui/icons-material/StarBorder';
import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Chip from '@mui/material/Chip';
import Drawer from '@mui/material/Drawer';
import IconButton from '@mui/material/IconButton';
import Typography from '@mui/material/Typography';
import { alpha } from '@mui/material/styles';
import type { Game, LibraryGame } from '../../../domain/games';
import type { Snapshot } from '../../../shared/desktop-api';
import { duration, emulatorOf, gameDetail, isFavorite, platformNames, relativeTime, unavailableReason } from '../app/games';
import type { ControlsTarget } from './ControlsDialog';
import { GameCover } from './GameCover';

export function GameDetails({ game, state, disabled, pcDisabled, close, play, toggleFavorite, showInFolder, choosePcExecutable, openControls, openQuality, openStates }: {
  game: LibraryGame; state: Snapshot; disabled: boolean; pcDisabled: boolean; close: () => void;
  play: (game: LibraryGame) => void; toggleFavorite?: (game: LibraryGame) => void;
  showInFolder?: (game: LibraryGame) => void; choosePcExecutable: (id: string) => void; openControls?: (target: ControlsTarget) => void;
  openQuality?: (game: Game) => void; openStates?: (game: Game) => void;
}) {
  const favorite = isFavorite(state, game);
  const stats = state.settings.playStats[game.id];
  const unavailable = unavailableReason(state, game);
  const facts: { label: string; value: string; path?: boolean }[] = [
    { label: 'Tempo jogado', value: duration(stats?.seconds ?? 0) },
    { label: 'Última sessão', value: relativeTime(stats?.lastPlayed ?? 0) },
    { label: game.console === 'pc' ? 'Executável' : 'Formato', value: gameDetail(game) },
    { label: game.console === 'pc' ? 'Pasta' : 'Arquivo', value: game.path, path: true },
  ];

  return <Drawer open anchor="right" onClose={close} slotProps={{
    paper: { role: 'dialog', 'aria-modal': true, 'aria-labelledby': 'details-title', sx: { width: 'min(440px, 100%)' } },
  }}>
    <Box sx={theme => {
      const tone = theme.palette.tones[game.console];
      return {
        position: 'relative', flex: 'none', height: 200, mb: 9, bgcolor: tone.background,
        backgroundImage: 'radial-gradient(ellipse at 80% 20%, ' + alpha(tone.glow, .55) + ', transparent 70%)',
      };
    }}>
      <Box sx={{ position: 'absolute', left: 28, bottom: -60, width: 128, borderRadius: '12px', boxShadow: 8 }}><GameCover game={game}/></Box>
      <Box sx={{ position: 'absolute', top: 16, right: 16, display: 'flex', gap: 1, '& .MuiIconButton-root, & .MuiIconButton-root:hover': { bgcolor: 'background.paper' } }}>
        {toggleFavorite && <IconButton aria-pressed={favorite} sx={{ color: favorite ? 'favorite' : undefined }}
          aria-label={favorite ? 'Remover dos favoritos' : 'Adicionar aos favoritos'} onClick={() => toggleFavorite(game)}>
          {favorite ? <Star/> : <StarBorder/>}
        </IconButton>}
        <IconButton aria-label="Fechar" onClick={close}><Close/></IconButton>
      </Box>
    </Box>
    <Box sx={{ display: 'grid', gridTemplateColumns: 'minmax(0, 1fr)', gap: 2.25, px: 3.5, pb: 3.5 }}>
      <div>
        <Chip size="small" label={platformNames[game.console] + ' · ' + emulatorOf(game.console)} sx={theme => ({
          bgcolor: theme.palette.tones[game.console].background, color: theme.palette.tones[game.console].text,
        })}/>
        <Typography id="details-title" component="h2" sx={{ mt: 1.25, fontSize: 25, fontWeight: 700, letterSpacing: '-.035em', lineHeight: 1.12 }}>{game.name}</Typography>
      </div>
      <Box sx={{ display: 'flex', flexWrap: 'wrap', gap: 1.25 }}>
        <Button variant="contained" size="large" autoFocus startIcon={<PlayArrow/>} disabled={disabled || !!unavailable}
          onClick={() => play(game)} sx={{ flex: 1 }}>Jogar</Button>
        {game.console === 'pc' && <Button variant="outlined" color="inherit" disabled={pcDisabled} onClick={() => choosePcExecutable(game.id)}>
          {game.executable ? 'Trocar executável' : 'Selecionar executável'}
        </Button>}
      </Box>
      {unavailable && <Alert severity="warning">{unavailable}</Alert>}
      <Box component="dl" sx={{ m: 0 }}>
        {facts.map(({ label, value, path }) => <Box key={label} sx={{
          display: 'flex', justifyContent: 'space-between', gap: 2, py: 1.4, borderBottom: 1, borderColor: 'divider', fontSize: 13,
        }}>
          <Box component="dt" sx={{ flex: 'none', color: 'text.secondary' }}>{label}</Box>
          <Box component="dd" title={path ? value : undefined} sx={{
            minWidth: 0, m: 0, textAlign: 'right', ...(path && { overflow: 'hidden', whiteSpace: 'nowrap', textOverflow: 'ellipsis', direction: 'rtl' }),
          }}>{path ? <bdi dir="ltr">{value}</bdi> : value}</Box>
        </Box>)}
      </Box>
      {game.console !== 'pc' && openStates && <Button startIcon={<HistoryOutlined/>} onClick={() => openStates(game)} sx={{ justifySelf: 'start' }}>
        Estados salvos
      </Button>}
      {game.console !== 'pc' && openControls && <Button startIcon={<SportsEsportsOutlined/>} onClick={() => openControls({ console: game.console, game })} sx={{ justifySelf: 'start' }}>
        Controles deste jogo
      </Button>}
      {game.console !== 'pc' && openQuality && <Button startIcon={<TuneOutlined/>} onClick={() => openQuality(game)} sx={{ justifySelf: 'start' }}>
        Imagem e som deste jogo
      </Button>}
      {showInFolder && <Button startIcon={<FolderOutlined/>} onClick={() => showInFolder(game)} sx={{ justifySelf: 'start' }}>
        Mostrar no Explorador
      </Button>}
    </Box>
  </Drawer>;
}
