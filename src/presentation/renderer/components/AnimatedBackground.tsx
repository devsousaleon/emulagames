import Box from '@mui/material/Box';
import { alpha } from '@mui/material/styles';
import { memo } from 'react';

const glows = [
  { color: 'primary', size: '62vw', top: '-28vh', left: '38vw', x: '-12vw', y: '10vh', seconds: 26 },
  { color: 'ps3', size: '52vw', top: '42vh', left: '-4vw', x: '14vw', y: '-12vh', seconds: 32 },
  { color: 'snes', size: '46vw', top: '50vh', left: '62vw', x: '-10vw', y: '-14vh', seconds: 38 },
] as const;

const shapes = {
  triangle: <path d="M12 4 21 20H3Z"/>,
  circle: <circle cx="12" cy="12" r="8.5"/>,
  cross: <path d="M5 5 19 19M19 5 5 19"/>,
  square: <rect x="4" y="4" width="16" height="16" rx="1.5"/>,
};

// Negative delays spread the shapes along the screen from the first frame.
const particles = [
  { shape: 'triangle', left: '18%', size: 26, seconds: 34, delay: -4 },
  { shape: 'circle', left: '29%', size: 18, seconds: 42, delay: -30 },
  { shape: 'cross', left: '40%', size: 22, seconds: 38, delay: -17 },
  { shape: 'square', left: '51%', size: 16, seconds: 46, delay: -39 },
  { shape: 'circle', left: '62%', size: 30, seconds: 40, delay: -9 },
  { shape: 'triangle', left: '72%', size: 18, seconds: 48, delay: -26 },
  { shape: 'square', left: '83%', size: 26, seconds: 36, delay: -20 },
  { shape: 'cross', left: '94%', size: 20, seconds: 44, delay: -35 },
] as const;

// Only transform and opacity are animated, so the compositor moves the layers without repainting.
export const AnimatedBackground = memo(function AnimatedBackground({ paused }: { paused: boolean }) {
  const animationPlayState = paused ? 'paused' : 'running';
  return <Box aria-hidden="true" sx={{ position: 'fixed', inset: 0, zIndex: -1, overflow: 'hidden', pointerEvents: 'none' }}>
    {glows.map(({ color, size, top, left, x, y, seconds }) => <Box key={color} sx={theme => {
      const tint = color === 'primary' ? theme.palette.primary.main : theme.palette.tones[color].glow;
      return {
        position: 'absolute', top, left, width: size, aspectRatio: '1',
        backgroundImage: 'radial-gradient(circle closest-side, ' + alpha(tint, theme.palette.mode === 'dark' ? .2 : .24) + ', transparent)',
        animation: 'background-drift-' + color + ' ' + seconds + 's ease-in-out infinite alternate', animationPlayState,
        ['@keyframes background-drift-' + color]: { to: { transform: 'translate(' + x + ', ' + y + ') scale(1.18)' } },
      };
    }}/>)}
    <Box sx={theme => ({
      position: 'absolute', inset: 0,
      backgroundImage: 'radial-gradient(' + alpha(theme.palette.text.primary, .09) + ' 1px, transparent 1px)', backgroundSize: '26px 26px',
      maskImage: 'linear-gradient(to bottom, black, transparent 75%)',
    })}/>
    {particles.map(({ shape, left, size, seconds, delay }) => <Box key={left} component="svg" viewBox="0 0 24 24" sx={{
      position: 'absolute', top: '100%', left, width: size, height: size, opacity: 0,
      color: 'primary.main', fill: 'none', stroke: 'currentColor', strokeWidth: 1.6, strokeLinecap: 'round', strokeLinejoin: 'round',
      animation: 'background-float ' + seconds + 's linear ' + delay + 's infinite', animationPlayState,
      '@keyframes background-float': {
        '0%': { opacity: 0, transform: 'translateY(0) rotate(0)' },
        '15%, 75%': { opacity: .26 },
        '100%': { opacity: 0, transform: 'translateY(-110vh) rotate(200deg)' },
      },
    }}>{shapes[shape]}</Box>)}
  </Box>;
});
