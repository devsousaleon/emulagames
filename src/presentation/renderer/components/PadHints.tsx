import Box from '@mui/material/Box';
import type { ReactNode } from 'react';

export function PadButton({ letter, color, children }: { letter: string; color: 'success' | 'warning' | 'error'; children: ReactNode }) {
  return <Box component="span" sx={{ display: 'inline-flex', alignItems: 'center', gap: 1.25 }}>
    <Box component="b" sx={{ display: 'grid', placeItems: 'center', width: 28, height: 28, borderRadius: '50%', bgcolor: color + '.main', color: color + '.contrastText', fontSize: 12 }}>{letter}</Box>
    {children}
  </Box>;
}

export function PadKey({ children }: { children: ReactNode }) {
  return <Box component="span" sx={{ flex: 'none', px: 1.1, py: .4, borderRadius: '6px', bgcolor: 'action.selected', color: 'text.secondary', fontSize: 12, fontWeight: 800 }}>{children}</Box>;
}
