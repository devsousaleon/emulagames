import Box from '@mui/material/Box';
import type { ReactNode } from 'react';
import { systems } from '../../../domain/games';
import type { PlatformId } from '../../../domain/games';

export function KeyHint({ children }: { children: ReactNode }) {
  return <Box component="kbd" sx={{
    px: .75, border: 1, borderColor: 'divider', borderRadius: '5px', color: 'text.secondary',
    fontFamily: 'inherit', fontSize: 11, fontWeight: 600, lineHeight: 1.6,
  }}>{children}</Box>;
}

export function StatusDot({ color = 'text.disabled' }: { color?: 'success.main' | 'error.main' | 'text.disabled' }) {
  return <Box component="span" sx={{ display: 'inline-block', flex: 'none', width: 7, height: 7, borderRadius: '50%', bgcolor: color }}/>;
}

export function PlatformMark({ id }: { id: PlatformId }) {
  return <Box component="span" sx={theme => ({
    display: 'grid', placeItems: 'center', flex: 'none', width: 42, height: 42, border: 1, borderRadius: '10px',
    borderColor: theme.palette.tones[id].line, bgcolor: theme.palette.tones[id].background, color: theme.palette.tones[id].text,
    fontSize: 11, fontWeight: 800,
  })}>{systems[id].abbreviation}</Box>;
}
