import ArrowForward from '@mui/icons-material/ArrowForward';
import FolderOutlined from '@mui/icons-material/FolderOutlined';
import GridViewOutlined from '@mui/icons-material/GridViewOutlined';
import InsertDriveFileOutlined from '@mui/icons-material/InsertDriveFileOutlined';
import PlayArrow from '@mui/icons-material/PlayArrow';
import SmartDisplayOutlined from '@mui/icons-material/SmartDisplayOutlined';
import Alert from '@mui/material/Alert';
import AlertTitle from '@mui/material/AlertTitle';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import ButtonBase from '@mui/material/ButtonBase';
import Card from '@mui/material/Card';
import IconButton from '@mui/material/IconButton';
import Typography from '@mui/material/Typography';
import { alpha } from '@mui/material/styles';
import type { ReactNode } from 'react';
import { consoleIds, systems } from '../../../domain/games';
import type { ConsoleId, LibraryGame, PlatformId } from '../../../domain/games';
import type { LaunchMode } from '../../../domain/session';
import type { Snapshot } from '../../../shared/desktop-api';
import {
  canPlay, countByPlatform, duration, gamesLabel, isFavorite, pendingChecks, platformNames, recentGames, relativeTime,
} from '../app/games';
import { GameCover } from '../components/GameCover';
import { PlatformMark, StatusDot } from '../components/Marks';

function PlatformRow({ id, detail, open, children }: { id: PlatformId; detail: ReactNode; open: () => void; children: ReactNode }) {
  return <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.5 }}>
    <ButtonBase aria-label={'Ver jogos de ' + (id === 'pc' ? 'PC' : platformNames[id])} onClick={open} sx={{ borderRadius: '10px' }}><PlatformMark id={id}/></ButtonBase>
    <Box sx={{ flex: 1, minWidth: 0 }}>
      <Typography variant="body2" noWrap sx={{ fontWeight: 700 }}>{platformNames[id]}</Typography>
      <Typography variant="caption" component="div" noWrap sx={{ color: 'text.secondary' }}>{detail}</Typography>
    </Box>
    <Box sx={{ display: 'flex' }}>{children}</Box>
  </Box>;
}

export function HomePage({ state, ready, disabled, goToLibrary, openSettings, launch, choose, play, openDetails }: {
  state: Snapshot; ready: boolean; disabled: boolean;
  goToLibrary: (id?: PlatformId) => void; openSettings: () => void; launch: (id: ConsoleId, mode: LaunchMode) => void;
  choose: (id: ConsoleId, directory?: boolean) => void; play: (game: LibraryGame) => void; openDetails: (game: LibraryGame) => void;
}) {
  const recent = recentGames(state, 7);
  const [featured, ...others] = recent;
  const shelf = recent.length ? others : state.games.slice(0, 6);
  const counts = countByPlatform(state);
  const pending = ready ? pendingChecks(state) : [];
  const featuredStats = featured && state.settings.playStats[featured.id];

  return <Box sx={{ display: 'grid', gridTemplateColumns: 'minmax(0, 1fr) 320px', gap: 3, alignItems: 'start', '@media (max-width: 920px)': { gridTemplateColumns: 'minmax(0, 1fr)' } }}>
    <Box sx={{ display: 'grid', gap: 3.75, minWidth: 0 }}>
      <Card component="section" aria-labelledby="hero-title" sx={theme => {
        const tone = featured && theme.palette.tones[featured.console];
        return {
          position: 'relative', display: 'flex', alignItems: 'center', minHeight: 300, p: 4.5, borderRadius: '18px',
          borderColor: tone ? tone.line : alpha(theme.palette.primary.main, .35),
          backgroundImage: 'radial-gradient(ellipse at 82% 45%, ' + alpha(tone ? tone.glow : theme.palette.primary.main, .38) + ', transparent 62%)',
        };
      }}>
        {featured ? <>
          <Box aria-hidden="true" sx={{ position: 'absolute', right: '6%', top: '50%', width: 'min(190px, 24%)', transform: 'translateY(-50%) rotate(4deg)', borderRadius: '16px', boxShadow: 12 }}>
            <GameCover game={featured} size="large"/>
          </Box>
          <Box sx={{ width: 'min(480px, 62%)' }}>
            <Typography variant="overline" sx={{ color: 'primary.main' }}>Continuar jogando</Typography>
            <Typography id="hero-title" component="h1" sx={{ my: 1.25, fontSize: 'clamp(30px, 3.6vw, 44px)', fontWeight: 750, letterSpacing: '-.045em', lineHeight: 1.04 }}>{featured.name}</Typography>
            <Typography sx={{ color: 'text.secondary' }}>{platformNames[featured.console]} · {relativeTime(featuredStats?.lastPlayed ?? 0)} · {duration(featuredStats?.seconds ?? 0)} jogados</Typography>
            <Box sx={{ display: 'flex', flexWrap: 'wrap', gap: 1.25, mt: 2.5 }}>
              <Button variant="contained" size="large" startIcon={<PlayArrow/>} disabled={disabled || !canPlay(state, featured)} onClick={() => play(featured)}>Jogar agora</Button>
              <Button variant="outlined" color="inherit" size="large" onClick={() => openDetails(featured)}>Ver detalhes</Button>
            </Box>
          </Box>
        </> : <>
          <Box component="img" src="./controller.png" alt="" sx={{ position: 'absolute', right: '9%', top: '50%', width: 'min(190px, 24%)', transform: 'translateY(-50%) rotate(-10deg)', borderRadius: '24%', boxShadow: 12 }}/>
          <Box sx={{ width: 'min(410px, 63%)' }}>
            <Typography id="hero-title" component="h1" sx={{ fontSize: 'clamp(40px, 5vw, 62px)', fontWeight: 760, letterSpacing: '-.065em', lineHeight: 1 }}>
              Jogos de console<br/><Box component="span" sx={{ color: 'primary.main' }}>e PC</Box>
            </Typography>
            <Typography sx={{ my: 2.5, color: 'text.secondary' }}>Abra jogos de PlayStation 2, PlayStation 3, Super Nintendo e Windows. Os jogos que você abrir aparecem aqui para continuar depois.</Typography>
            <Button variant="contained" size="large" startIcon={<GridViewOutlined/>} onClick={() => goToLibrary()}>Abrir biblioteca</Button>
          </Box>
        </>}
      </Card>

      {shelf.length > 0 && <section aria-labelledby="shelf-title">
        <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 2, mb: 1.5 }}>
          <Typography id="shelf-title" variant="h2">{recent.length ? 'Jogados recentemente' : 'Na sua biblioteca'}</Typography>
          <Button endIcon={<ArrowForward/>} onClick={() => goToLibrary()}>Ver biblioteca</Button>
        </Box>
        <Box component="ul" sx={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(128px, 1fr))', gap: 2, m: 0, p: 0, listStyle: 'none' }}>
          {shelf.map(game => <li key={game.id}>
            <ButtonBase onClick={() => openDetails(game)} sx={{ display: 'block', width: '100%', borderRadius: '12px', textAlign: 'left', '&:hover .cover': { transform: 'translateY(-3px)', borderColor: 'primary.main' } }}>
              <GameCover game={game} favorite={isFavorite(state, game)}/>
              <Typography variant="caption" component="span" sx={{ display: 'block', mt: 1, color: 'text.secondary' }}>
                {recent.length ? relativeTime(state.settings.playStats[game.id]?.lastPlayed ?? 0) : platformNames[game.console]}
              </Typography>
            </ButtonBase>
          </li>)}
        </Box>
      </section>}
    </Box>

    <Box component="aside" sx={{ display: 'grid', gap: 2 }}>
      <Card component="section" aria-labelledby="platforms-title" sx={{ display: 'grid', gap: 1.75, p: 2.25 }}>
        <Typography id="platforms-title" variant="h3" component="h2">Plataformas</Typography>
        {consoleIds.map(id => {
          const installed = state.installed[id];
          const { emulator, name } = systems[id];
          return <PlatformRow key={id} id={id} open={() => goToLibrary(id)} detail={<>
            <StatusDot color={installed ? 'success.main' : ready ? 'error.main' : 'text.disabled'}/> {gamesLabel(counts[id])} · {ready ? installed ? emulator : 'emulador ausente' : 'aguardando'}
          </>}>
            {id === 'ps2'
              ? <IconButton size="small" title="Iniciar BIOS" aria-label="Iniciar BIOS do PS2" disabled={disabled || !installed || !state.settings.ps2BiosFile}
                onClick={() => launch(id, 'bios')}><SmartDisplayOutlined fontSize="small"/></IconButton>
              : <IconButton size="small" title="Abrir arquivo de jogo" aria-label={'Abrir arquivo de ' + name} disabled={disabled || !installed}
                onClick={() => choose(id)}><InsertDriveFileOutlined fontSize="small"/></IconButton>}
            <IconButton size="small" title={'Abrir ' + emulator} aria-label={'Abrir ' + emulator} disabled={disabled || !installed}
              onClick={() => launch(id, 'menu')}><PlayArrow fontSize="small"/></IconButton>
          </PlatformRow>;
        })}
        <PlatformRow id="pc" open={() => goToLibrary('pc')} detail={gamesLabel(counts.pc) + ' · jogos nativos'}>
          <IconButton size="small" title="Configurar pastas" aria-label="Configurar pastas de jogos de PC" onClick={openSettings}><FolderOutlined fontSize="small"/></IconButton>
        </PlatformRow>
      </Card>

      {pending.length > 0 && <Alert severity="error" variant="outlined" role="region" aria-labelledby="attention-title" sx={{ borderRadius: '16px' }}>
        <AlertTitle id="attention-title">{pending.length === 1 ? '1 item precisa de atenção' : pending.length + ' itens precisam de atenção'}</AlertTitle>
        <Box component="ul" sx={{ display: 'grid', gap: .75, m: 0, pl: 2, fontSize: 12 }}>
          {pending.slice(0, 3).map(item => <li key={item.platform + item.label}>
            <strong>{platformNames[item.platform]}:</strong> {item.label} · {item.detail}
          </li>)}
        </Box>
        <Button color="inherit" size="small" endIcon={<ArrowForward/>} onClick={openSettings} sx={{ mt: 1, ml: -.6 }}>Resolver em Configurações</Button>
      </Alert>}
    </Box>
  </Box>;
}
