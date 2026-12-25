import Add from '@mui/icons-material/Add';
import GridViewOutlined from '@mui/icons-material/GridViewOutlined';
import PlayArrow from '@mui/icons-material/PlayArrow';
import Search from '@mui/icons-material/Search';
import Star from '@mui/icons-material/Star';
import StarBorder from '@mui/icons-material/StarBorder';
import ViewList from '@mui/icons-material/ViewList';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import ButtonBase from '@mui/material/ButtonBase';
import Chip from '@mui/material/Chip';
import Divider from '@mui/material/Divider';
import Fab from '@mui/material/Fab';
import InputAdornment from '@mui/material/InputAdornment';
import Menu from '@mui/material/Menu';
import MenuItem from '@mui/material/MenuItem';
import Paper from '@mui/material/Paper';
import Table from '@mui/material/Table';
import TableBody from '@mui/material/TableBody';
import TableCell from '@mui/material/TableCell';
import TableContainer from '@mui/material/TableContainer';
import TableHead from '@mui/material/TableHead';
import TableRow from '@mui/material/TableRow';
import TextField from '@mui/material/TextField';
import ToggleButton from '@mui/material/ToggleButton';
import ToggleButtonGroup from '@mui/material/ToggleButtonGroup';
import Typography from '@mui/material/Typography';
import { useEffect, useState } from 'react';
import { platformIds, systems } from '../../../domain/games';
import type { ConsoleId, LibraryGame, PlatformId } from '../../../domain/games';
import type { Snapshot } from '../../../shared/desktop-api';
import {
  canPlay, countByPlatform, gameDetail, gamesLabel, isFavorite, lastPlayed, platformNames, relativeTime,
} from '../app/games';
import { GameCover } from '../components/GameCover';
import { stored } from '../theme/appearance';

const sorts = ['name', 'recent', 'platform'] as const;
const views = ['grid', 'list'] as const;
type Sort = typeof sorts[number];

const listColumn = { '@media (max-width: 920px)': { display: 'none' } };

export function LibraryPage({
  state, filter, setFilter, favoritesOnly, setFavoritesOnly, disabled, pcDisabled, openSettings, choose, play, openDetails,
}: {
  state: Snapshot; filter: PlatformId | 'all'; setFilter: (filter: PlatformId | 'all') => void;
  favoritesOnly: boolean; setFavoritesOnly: (value: boolean) => void;
  disabled: boolean; pcDisabled: boolean; openSettings: () => void;
  choose: (id: ConsoleId, directory?: boolean) => void; play: (game: LibraryGame) => void; openDetails: (game: LibraryGame) => void;
}) {
  const [query, setQuery] = useState('');
  const [sort, setSort] = useState(() => stored('library-sort', sorts, 'name'));
  const [view, setView] = useState(() => stored('library-view', views, 'grid'));
  const [menu, setMenu] = useState<HTMLElement | null>(null);
  useEffect(() => localStorage.setItem('library-sort', sort), [sort]);
  useEffect(() => localStorage.setItem('library-view', view), [view]);

  const counts = countByPlatform(state);
  const term = query.trim().toLocaleLowerCase('pt-BR');
  const games = state.games
    .filter(game => (filter === 'all' || game.console === filter)
      && (!favoritesOnly || isFavorite(state, game))
      && game.name.toLocaleLowerCase('pt-BR').includes(term))
    .sort((left, right) => sort === 'recent' ? lastPlayed(state, right) - lastPlayed(state, left)
      : sort === 'platform' ? platformIds.indexOf(left.console) - platformIds.indexOf(right.console) : 0);
  const directories = platformIds.reduce((total, id) => total + state.settings.gameDirectories[id].length, 0);
  const pick = (action: () => void) => { setMenu(null); action(); };

  const favoriteIcon = favoritesOnly ? <Star/> : <StarBorder/>;

  return <>
    <Box sx={{ display: 'flex', alignItems: 'flex-end', flexWrap: 'wrap', gap: 1.75, mb: 2.5 }}>
      <Box sx={{ flex: 1, minWidth: 220 }}>
        <Typography variant="h1">{favoritesOnly ? 'Favoritos' : 'Biblioteca'}</Typography>
        <Typography variant="body2" sx={{ mt: .5, color: 'text.secondary' }}>{gamesLabel(state.games.length)} em {platformIds.filter(id => counts[id]).length || 0} plataformas
          · {directories === 1 ? '1 pasta monitorada' : directories + ' pastas monitoradas'}</Typography>
      </Box>
      <TextField size="small" type="search" placeholder="Buscar jogo" value={query} onChange={event => setQuery(event.target.value)} sx={{ width: 'min(300px, 100%)' }}
        slotProps={{
          htmlInput: { 'aria-label': 'Buscar jogo' },
          input: { startAdornment: <InputAdornment position="start"><Search fontSize="small"/></InputAdornment> },
        }}/>
      <Button variant="contained" size="large" startIcon={<Add/>} aria-haspopup="menu" aria-expanded={!!menu} onClick={event => setMenu(event.currentTarget)}>Adicionar jogos</Button>
      <Menu open={!!menu} anchorEl={menu} onClose={() => setMenu(null)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }} transformOrigin={{ vertical: 'top', horizontal: 'right' }}>
        <MenuItem disabled={disabled || !state.installed.ps2} onClick={() => pick(() => choose('ps2'))}>Abrir arquivo de PS2…</MenuItem>
        <MenuItem disabled={disabled || !state.installed.ps3} onClick={() => pick(() => choose('ps3'))}>Abrir arquivo de PS3…</MenuItem>
        <MenuItem disabled={disabled || !state.installed.ps3} onClick={() => pick(() => choose('ps3', true))}>Abrir pasta de jogo de PS3…</MenuItem>
        <MenuItem disabled={disabled || !state.installed.snes} onClick={() => pick(() => choose('snes'))}>Abrir ROM do Super Nintendo…</MenuItem>
        <Divider/>
        <MenuItem disabled={pcDisabled} onClick={() => pick(openSettings)}>Adicionar pastas de jogos…</MenuItem>
      </Menu>
    </Box>

    <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 1.5, mb: 2.75 }}>
      <Box role="group" aria-label="Filtrar por plataforma" sx={{ display: 'flex', alignItems: 'center', flexWrap: 'wrap', gap: 1 }}>
        {(['all', ...platformIds] as const).map(id => <Chip key={id} clickable component="button" aria-pressed={filter === id}
          color={filter === id ? 'primary' : 'default'} variant={filter === id ? 'filled' : 'outlined'} onClick={() => setFilter(id)}
          label={(id === 'all' ? 'Todos' : systems[id].abbreviation) + ' · ' + (id === 'all' ? state.games.length : counts[id])}/>)}
        <Divider orientation="vertical" flexItem sx={{ mx: .5 }}/>
        <Chip clickable component="button" icon={favoriteIcon} label="Favoritos" aria-pressed={favoritesOnly}
          color={favoritesOnly ? 'primary' : 'default'} variant={favoritesOnly ? 'filled' : 'outlined'} onClick={() => setFavoritesOnly(!favoritesOnly)}/>
      </Box>
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.25 }}>
        <TextField select size="small" label="Ordenar" value={sort} onChange={event => setSort(event.target.value as Sort)} sx={{ minWidth: 200 }}>
          <MenuItem value="name">Nome</MenuItem>
          <MenuItem value="recent">Jogados recentemente</MenuItem>
          <MenuItem value="platform">Plataforma</MenuItem>
        </TextField>
        <ToggleButtonGroup exclusive size="small" value={view} aria-label="Modo de exibição" onChange={(_event, value) => value && setView(value)}>
          <ToggleButton value="grid" aria-label="Grade"><GridViewOutlined fontSize="small"/></ToggleButton>
          <ToggleButton value="list" aria-label="Lista"><ViewList fontSize="small"/></ToggleButton>
        </ToggleButtonGroup>
      </Box>
    </Box>

    {games.length === 0 ? <Paper variant="outlined" sx={{ px: 2, py: 5, borderRadius: '16px', borderStyle: 'dashed', textAlign: 'center' }}>
      {favoritesOnly ? <StarBorder color="primary" fontSize="large"/> : <GridViewOutlined color="primary" fontSize="large"/>}
      <Typography variant="h2" sx={{ my: 1, fontSize: 17 }}>{term ? 'Nenhum resultado' : favoritesOnly ? 'Nenhum favorito ainda' : 'Nenhum jogo encontrado'}</Typography>
      <Typography variant="body2" sx={{ color: 'text.secondary' }}>{term ? 'Tente outro nome ou altere o filtro.'
        : favoritesOnly ? 'Abra os detalhes de um jogo e toque na estrela para guardá-lo aqui.'
        : filter === 'pc' ? 'Adicione as pastas dos jogos de PC em Configurações.'
        : 'Abra um arquivo pelo botão Adicionar jogos ou adicione uma pasta de jogos em Configurações.'}</Typography>
      {!term && !favoritesOnly && <Button variant="outlined" onClick={openSettings} sx={{ mt: 2 }}>Configurar pastas</Button>}
    </Paper> : view === 'grid' ? <Box component="ul" aria-label="Jogos" sx={{
      display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(150px, 1fr))', gap: '22px 18px', m: 0, p: 0, listStyle: 'none',
    }}>
      {games.map(game => <Box component="li" key={game.id} sx={{
        position: 'relative', minWidth: 0,
        '&:hover .cover, & .Mui-focusVisible .cover': { transform: 'translateY(-3px)', borderColor: 'primary.main', boxShadow: 6 },
        '& .cover-play': { opacity: 0, transition: 'opacity .15s ease' }, '&:hover .cover-play, &:focus-within .cover-play': { opacity: 1 },
      }}>
        <ButtonBase onClick={() => openDetails(game)} aria-label={'Detalhes de ' + game.name} sx={{ display: 'block', width: '100%', borderRadius: '12px' }}>
          <GameCover game={game} favorite={isFavorite(state, game)}/>
        </ButtonBase>
        {!disabled && canPlay(state, game) && <Box className="cover-play" sx={{
          position: 'absolute', top: 0, left: 0, width: '100%', aspectRatio: '3 / 4', display: 'grid', placeItems: 'center', pointerEvents: 'none',
        }}>
          <Fab color="primary" size="medium" aria-label={'Jogar ' + game.name} title="Jogar" onClick={() => play(game)} sx={{ pointerEvents: 'auto' }}><PlayArrow/></Fab>
        </Box>}
        <Typography variant="caption" component="div" noWrap title={game.name} sx={{ mt: 1, fontWeight: 600 }}>{game.name}</Typography>
        <Typography variant="caption" component="div" noWrap sx={{ color: 'text.secondary' }}>{gameDetail(game)}</Typography>
      </Box>)}
    </Box> : <TableContainer component={Paper} variant="outlined" sx={{ borderRadius: '16px' }}>
      <Table size="small" aria-label="Jogos">
        <TableHead><TableRow>
          <TableCell aria-label="Capa"/><TableCell>Jogo</TableCell><TableCell>Plataforma</TableCell>
          <TableCell sx={listColumn}>Formato</TableCell><TableCell sx={listColumn}>Última vez</TableCell><TableCell aria-label="Ações"/>
        </TableRow></TableHead>
        <TableBody>
          {games.map(game => <TableRow key={game.id} hover>
            <TableCell sx={{ width: 50 }}><GameCover game={game} size="small"/></TableCell>
            <TableCell><Button color="inherit" title={game.path} onClick={() => openDetails(game)} sx={{ minWidth: 0, px: 1, ml: -1, textAlign: 'left', whiteSpace: 'normal' }}
              startIcon={isFavorite(state, game) ? <Star sx={{ color: 'favorite' }}/> : undefined}>{game.name}</Button></TableCell>
            <TableCell sx={theme => ({ color: theme.palette.tones[game.console].text })}>{platformNames[game.console]}</TableCell>
            <TableCell sx={listColumn}>{gameDetail(game)}</TableCell>
            <TableCell sx={listColumn}>{relativeTime(lastPlayed(state, game))}</TableCell>
            <TableCell align="right"><Button variant="outlined" startIcon={<PlayArrow/>} aria-label={'Jogar ' + game.name}
              disabled={disabled || !canPlay(state, game)} onClick={() => play(game)}>Jogar</Button></TableCell>
          </TableRow>)}
        </TableBody>
      </Table>
    </TableContainer>}
  </>;
}
