import { alpha, createTheme } from '@mui/material/styles';
import type { PlatformId } from '../../../domain/games';
import type { Accent, Mode } from './appearance';

interface Tone { background: string; line: string; text: string; glow: string }

declare module '@mui/material/styles' {
  interface Palette { tones: Record<PlatformId, Tone>; favorite: string }
  interface PaletteOptions { tones: Record<PlatformId, Tone>; favorite: string }
}

export const accentColors: Record<Accent, Record<Mode, string>> = {
  blue: { light: '#1f5fd0', dark: '#8ab8ff' },
  purple: { light: '#6a45d1', dark: '#b7a5ff' },
  green: { light: '#177a4e', dark: '#6fdcab' },
  red: { light: '#c62f3b', dark: '#ff9a9a' },
  orange: { light: '#b35309', dark: '#ffb877' },
};

const tones: Record<Mode, Record<PlatformId, Tone>> = {
  dark: {
    ps2: { background: '#2b2545', line: '#4a3f73', text: '#d8ccff', glow: '#6c4fd0' },
    ps3: { background: '#1d353c', line: '#345b63', text: '#a3e9e6', glow: '#2b8a8f' },
    snes: { background: '#3d2739', line: '#6d4e5f', text: '#ffd0e6', glow: '#a24d7a' },
    pc: { background: '#23394c', line: '#40627d', text: '#b9dfff', glow: '#3f7bb3' },
  },
  light: {
    ps2: { background: '#e9e3ff', line: '#c9bcf5', text: '#4b329f', glow: '#a48df0' },
    ps3: { background: '#d8f1f0', line: '#a5d8d6', text: '#12595c', glow: '#6cc5c4' },
    snes: { background: '#fde3ef', line: '#f0b9d3', text: '#8a2a5b', glow: '#e48db7' },
    pc: { background: '#dcecfb', line: '#aacdec', text: '#1c4e7c', glow: '#7db4e3' },
  },
};

export function createAppTheme(mode: Mode, accent: Accent) {
  const dark = mode === 'dark';
  const primary = accentColors[accent][mode];
  const divider = dark ? '#2a2e3d' : '#dcdfe9';
  return createTheme({
    palette: {
      mode,
      primary: { main: primary, contrastText: dark ? '#10121a' : '#ffffff' },
      success: { main: dark ? '#75e6b6' : '#177a4e' },
      warning: { main: dark ? '#ffd166' : '#f2b100' },
      error: { main: dark ? '#ff9fbf' : '#b3264f' },
      background: { default: dark ? '#10121a' : '#f4f5f9', paper: dark ? '#171a25' : '#ffffff' },
      text: { primary: dark ? '#f2f2fa' : '#1a1c28', secondary: dark ? '#a3a8bf' : '#585d75' },
      divider,
      tones: tones[mode],
      favorite: dark ? '#ffd166' : '#a86a00',
    },
    shape: { borderRadius: 10 },
    typography: {
      fontFamily: '"Segoe UI Variable", "Segoe UI", system-ui, sans-serif',
      h1: { fontSize: 33, fontWeight: 700, letterSpacing: '-.05em', lineHeight: 1.15 },
      h2: { fontSize: 20, fontWeight: 700, letterSpacing: '-.03em', lineHeight: 1.25 },
      h3: { fontSize: 15, fontWeight: 700, letterSpacing: '-.02em', lineHeight: 1.35 },
      body1: { fontSize: 14 },
      body2: { fontSize: 13 },
      caption: { fontSize: 12, lineHeight: 1.45 },
      overline: { fontSize: 12, fontWeight: 700, letterSpacing: '.09em', lineHeight: 1.5 },
      button: { fontSize: 13, fontWeight: 650, textTransform: 'none' },
    },
    components: {
      MuiCssBaseline: {
        styleOverrides: {
          body: { minWidth: 320 },
          '@media (prefers-reduced-motion: reduce)': {
            '*, *::before, *::after': { animation: 'none !important', transition: 'none !important' },
          },
        },
      },
      MuiButtonBase: {
        styleOverrides: {
          root: { '&.Mui-focusVisible': { outline: '2px solid ' + primary, outlineOffset: 2 } },
        },
      },
      MuiButton: {
        defaultProps: { disableElevation: true },
        styleOverrides: {
          root: { minHeight: 36, whiteSpace: 'nowrap' },
          outlined: { '&.MuiButton-colorInherit': { borderColor: divider } },
        },
      },
      MuiPaper: { styleOverrides: { root: { backgroundImage: 'none' } } },
      MuiCard: {
        defaultProps: { variant: 'outlined' },
        styleOverrides: { root: { borderRadius: 16 } },
      },
      MuiChip: { styleOverrides: { root: { fontWeight: 600 } } },
      MuiToggleButton: {
        styleOverrides: {
          root: {
            '&.Mui-selected, &.Mui-selected:hover': { color: primary, backgroundColor: alpha(primary, .14) },
          },
        },
      },
    },
  });
}
