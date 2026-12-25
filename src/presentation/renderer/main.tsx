import createCache from '@emotion/cache';
import { CacheProvider } from '@emotion/react';
import CssBaseline from '@mui/material/CssBaseline';
import { ThemeProvider } from '@mui/material/styles';
import { useMemo } from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './app/App';
import { useAppearance } from './theme/appearance';
import { createAppTheme } from './theme/theme';

// The nonce matches the style-src directive in index.html, which blocks any other inline style element.
const styles = createCache({ key: 'mui', nonce: 'emulagames-styles' });

function Root() {
  const appearance = useAppearance();
  const { mode, accent } = appearance;
  const theme = useMemo(() => createAppTheme(mode, accent), [mode, accent]);
  return <CacheProvider value={styles}>
    <ThemeProvider theme={theme}>
      <CssBaseline enableColorScheme/>
      <App appearance={appearance}/>
    </ThemeProvider>
  </CacheProvider>;
}

const element = document.getElementById('root');
if (element) createRoot(element).render(<Root/>);
