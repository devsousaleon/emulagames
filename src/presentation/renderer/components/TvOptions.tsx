import type { SvgIconComponent } from '@mui/icons-material';
import Box from '@mui/material/Box';
import ButtonBase from '@mui/material/ButtonBase';
import Typography from '@mui/material/Typography';
import { alpha } from '@mui/material/styles';
import { useEffect, useRef, useState } from 'react';
import { useTvInput } from '../integration/useTvInput';
import { PadButton } from './PadHints';

export interface TvOption {
  id: string;
  label: string;
  icon: SvgIconComponent;
  image?: string | null;
  disabled?: boolean;
  run: () => void;
}

export function TvOptions({ title, description, options, close }: {
  title: string; description?: string; options: TvOption[]; close: () => void;
}) {
  const [index, setIndex] = useState(() => Math.max(0, options.findIndex(option => !option.disabled)));
  const selected = useRef<HTMLButtonElement>(null);
  const choose = (option: TvOption) => { if (!option.disabled) option.run(); };
  const move = (step: number) => {
    for (let count = 1; count <= options.length; count++) {
      const next = (index + step * count + options.length * count) % options.length;
      if (!options[next].disabled) return setIndex(next);
    }
  };
  useTvInput(true, command => {
    if (command === 'back' || command === 'menu') close();
    else if (command === 'up' || command === 'down') move(command === 'down' ? 1 : -1);
    else if (command === 'play') choose(options[index]);
  });
  useEffect(() => selected.current?.focus(), [index]);

  return <Box sx={{ position: 'absolute', inset: 0, zIndex: 1, display: 'grid', placeItems: 'center', p: 3, bgcolor: theme => alpha(theme.palette.background.default, .86) }}
    onClick={event => { if (event.target === event.currentTarget) close(); }}>
    <Box role="dialog" aria-modal="true" aria-labelledby="tv-options-title" aria-describedby={description ? 'tv-options-description' : undefined} sx={{
      display: 'flex', flexDirection: 'column', width: 'min(560px, 100%)', maxHeight: '100%', p: 3, border: 1, borderColor: 'divider', borderRadius: '20px', bgcolor: 'background.paper', boxShadow: 12,
    }}>
      <Typography id="tv-options-title" component="h2" sx={{ fontSize: 30, fontWeight: 700, letterSpacing: '-.03em', lineHeight: 1.15 }}>{title}</Typography>
      {description && <Typography id="tv-options-description" sx={{ mt: 1, color: 'text.secondary', fontSize: 18 }}>{description}</Typography>}
      <Box sx={{ display: 'grid', gap: .5, my: 2.25, overflowY: 'auto', scrollbarWidth: 'none' }}>
        {options.map((option, position) => {
          const active = position === index;
          const Icon = option.icon;
          return <ButtonBase key={option.id} ref={active ? selected : undefined} disabled={option.disabled} onClick={() => choose(option)}
            onMouseMove={() => { if (!active && !option.disabled) setIndex(position); }} sx={{
              justifyContent: 'flex-start', gap: 2, px: 2, py: 1.4, borderRadius: '12px', fontFamily: 'inherit', fontSize: 19, fontWeight: 600, textAlign: 'left',
              ...(active && { bgcolor: 'primary.main', color: 'primary.contrastText' }), '&.Mui-disabled': { opacity: .45 },
              '&.Mui-focusVisible': { outline: 'none' },
            }}>{option.image ? <Box component="img" src={option.image} alt="" sx={{ width: 112, borderRadius: '6px' }}/> : <Icon/>}{option.label}</ButtonBase>;
        })}
      </Box>
      <Box sx={{ display: 'flex', gap: 3, fontSize: 15 }}>
        <PadButton letter="A" color="success">Selecionar</PadButton>
        <PadButton letter="B" color="error">Fechar</PadButton>
      </Box>
    </Box>
  </Box>;
}
