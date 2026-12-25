import GridViewOutlined from '@mui/icons-material/GridViewOutlined';
import HomeOutlined from '@mui/icons-material/HomeOutlined';
import Menu from '@mui/icons-material/Menu';
import MenuOpen from '@mui/icons-material/MenuOpen';
import SettingsOutlined from '@mui/icons-material/SettingsOutlined';
import SmartDisplayOutlined from '@mui/icons-material/SmartDisplayOutlined';
import StarBorder from '@mui/icons-material/StarBorder';
import TvOutlined from '@mui/icons-material/TvOutlined';
import Box from '@mui/material/Box';
import Chip from '@mui/material/Chip';
import Divider from '@mui/material/Divider';
import Drawer from '@mui/material/Drawer';
import IconButton from '@mui/material/IconButton';
import List from '@mui/material/List';
import ListItem from '@mui/material/ListItem';
import ListItemButton from '@mui/material/ListItemButton';
import ListItemIcon from '@mui/material/ListItemIcon';
import ListItemText from '@mui/material/ListItemText';
import { alpha } from '@mui/material/styles';
import type { SvgIconComponent } from '@mui/icons-material';
import Typography from '@mui/material/Typography';
import { consoleIds, systems } from '../../../domain/games';
import type { Snapshot } from '../../../shared/desktop-api';
import { pendingChecks } from '../app/games';
import type { Page } from '../app/navigation';
import { StatusDot } from './Marks';

export type NavTarget = Page | 'favorites';

interface Entry {
  icon: SvgIconComponent;
  label: string;
  badge?: number;
  alert?: boolean;
  live?: boolean;
  selected?: boolean;
  disabled?: boolean;
  onClick: () => void;
}

function NavItem({ entry, collapsed }: { entry: Entry; collapsed: boolean }) {
  const { icon: EntryIcon, label, badge, alert = false, live, selected = false, disabled, onClick } = entry;
  return <ListItem disablePadding>
    <ListItemButton component="button" selected={selected} disabled={disabled} onClick={onClick}
      aria-current={selected ? 'page' : undefined} aria-label={collapsed ? label : undefined} title={collapsed ? label : undefined}
      sx={theme => ({
        position: 'relative', minHeight: 44, px: 1.5, border: 1, borderColor: 'transparent', borderRadius: '10px',
        justifyContent: collapsed ? 'center' : 'flex-start', color: 'text.secondary',
        '&.Mui-selected, &.Mui-selected:hover': {
          color: 'primary.main', borderColor: alpha(theme.palette.primary.main, .28), bgcolor: alpha(theme.palette.primary.main, .13),
        },
      })}>
      <ListItemIcon sx={{ minWidth: collapsed ? 0 : 32, color: 'inherit' }}><EntryIcon sx={{ fontSize: 20 }}/></ListItemIcon>
      {!collapsed && <ListItemText primary={label} slotProps={{ primary: { noWrap: true, sx: { fontSize: 13, fontWeight: 600 } } }}/>}
      {live && <Box component="span" role="img" aria-label="Em andamento" sx={{
        width: 7, height: 7, borderRadius: '50%', bgcolor: 'success.main', ...(collapsed && { position: 'absolute', top: 7, right: 7 }),
      }}/>}
      {!!badge && (!collapsed || alert) && <Chip component="span" size="small" label={badge} color={alert ? 'error' : 'default'} sx={{
        height: 19, fontSize: 11, '& .MuiChip-label': { px: .9 }, ...(collapsed && { position: 'absolute', top: 2, right: 0 }),
      }}/>}
    </ListItemButton>
  </ListItem>;
}

export function Sidebar({ current, navigate, state, ready, connected, collapsed, toggleCollapsed, openTv, width }: {
  current: NavTarget; navigate: (target: NavTarget) => void; state: Snapshot; ready: boolean; connected: boolean;
  collapsed: boolean; toggleCollapsed?: () => void; openTv: () => void; width: string;
}) {
  const target = (id: NavTarget) => ({ selected: current === id, onClick: () => navigate(id) });
  const entries: Entry[] = [
    { icon: HomeOutlined, label: 'Início', ...target('home') },
    { icon: GridViewOutlined, label: 'Biblioteca', badge: state.games.length, ...target('library') },
    { icon: StarBorder, label: 'Favoritos', badge: state.settings.favorites.length, ...target('favorites') },
    { icon: SettingsOutlined, label: 'Configurações', badge: ready ? pendingChecks(state).length : 0, alert: true, ...target('settings') },
    ...(state.session ? [{ icon: SmartDisplayOutlined, label: 'Sessão', live: true, ...target('session') }] : []),
    { icon: TvOutlined, label: 'Modo TV', disabled: !!state.session, onClick: openTv },
  ];

  return <Drawer component="aside" variant="permanent" sx={{ width, flex: 'none' }}
    slotProps={{ paper: { sx: { width, px: 1.5, pt: 3, pb: 1.5, overflowX: 'hidden', bgcolor: 'background.paper' } } }}>
    <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: collapsed ? 'center' : 'flex-start', gap: 1.5, px: collapsed ? 0 : 1, mb: 3.5 }}>
      <Box component="img" src="./controller.png" alt="" sx={{ width: 38, height: 38, borderRadius: '12px' }}/>
      {!collapsed && <Box sx={{ minWidth: 0 }}>
        <Typography noWrap sx={{ fontSize: 16, fontWeight: 700, letterSpacing: '-.035em' }}>EmulaGames</Typography>
        <Typography noWrap sx={{ color: 'text.secondary', fontSize: 11 }}>Biblioteca de jogos</Typography>
      </Box>}
    </Box>
    <Box component="nav" aria-label="Navegação principal">
      <List disablePadding sx={{ display: 'grid', gap: .5 }}>
        {entries.map(entry => <NavItem key={entry.label} entry={entry} collapsed={collapsed}/>)}
      </List>
    </Box>
    {connected && <Box component="section" aria-label="Emuladores" sx={{ display: 'grid', gap: 1.25, justifyItems: collapsed ? 'center' : 'stretch', mt: 3, px: 1.5 }}>
      {!collapsed && <Typography component="h2" variant="overline" sx={{ color: 'text.secondary', fontSize: 11 }}>Emuladores</Typography>}
      {consoleIds.map(id => <Box key={id} title={systems[id].emulator + (state.installed[id] ? ' detectado' : ' não encontrado')}
        sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
        <StatusDot color={state.installed[id] ? 'success.main' : ready ? 'error.main' : 'text.disabled'}/>
        {!collapsed && <>
          <Typography variant="caption">{systems[id].emulator}</Typography>
          <Typography variant="caption" sx={{ ml: 'auto', color: 'text.secondary' }}>{ready ? state.installed[id] ? 'pronto' : 'ausente' : '…'}</Typography>
        </>}
      </Box>)}
    </Box>}
    <Box sx={{ mt: 'auto', pt: 1.5 }}>
      <Divider/>
      <Box sx={{ display: 'flex', flexDirection: collapsed ? 'column' : 'row', alignItems: 'center', gap: 1, pt: 1, pl: collapsed ? 0 : 1 }}>
        <StatusDot color={connected ? 'success.main' : 'text.disabled'}/>
        {!collapsed && <Typography variant="caption" noWrap sx={{ color: 'text.secondary' }}>
          {connected ? ready ? 'Aplicativo local' : 'Conectando…' : 'Prévia Web'}
        </Typography>}
        {toggleCollapsed && <IconButton size="small" aria-label={collapsed ? 'Expandir menu' : 'Recolher menu'} onClick={toggleCollapsed}
          sx={{ ml: collapsed ? 0 : 'auto' }}>
          {collapsed ? <Menu fontSize="small"/> : <MenuOpen fontSize="small"/>}
        </IconButton>}
      </Box>
    </Box>
  </Drawer>;
}
