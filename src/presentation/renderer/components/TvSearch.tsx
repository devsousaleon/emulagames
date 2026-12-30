import Box from '@mui/material/Box';
import ButtonBase from '@mui/material/ButtonBase';
import Typography from '@mui/material/Typography';
import { useState } from 'react';
import type { LibraryGame } from '../../../domain/games';
import { platformNames, searchGames } from '../app/games';
import { useTvInput } from '../integration/useTvInput';
import { GameCover } from './GameCover';
import { PadButton } from './PadHints';

const columns = 6;
const characters = [...'ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789'];
const actions = ['Espaço', 'Apagar', 'Limpar'] as const;
const letterRows = characters.length / columns;
const actionWidth = columns / actions.length;

const highlighted = { bgcolor: 'primary.main', color: 'primary.contrastText' };

export function TvSearch({ games, select, close }: { games: LibraryGame[]; select: (game: LibraryGame) => void; close: () => void }) {
  const [query, setQuery] = useState('');
  const [cursor, setCursor] = useState({ row: 0, column: 0 });
  // A number selects a result, and null keeps the selection on the keyboard.
  const [result, setResult] = useState<number | null>(null);
  const matches = searchGames(games, query);
  const results = matches.slice(0, 7);
  const position = result === null || !results.length ? null : Math.min(result, results.length - 1);
  const onActions = cursor.row === letterRows;

  const press = (key: string) => setQuery(current => key === 'Limpar' ? ''
    : key === 'Apagar' ? current.slice(0, -1)
    : (current + (key === 'Espaço' ? ' ' : key)).trimStart().slice(0, 40));

  useTvInput(true, command => {
    if (command === 'back' || command === 'menu') return close();
    if (position !== null) {
      if (command === 'left') setResult(null);
      else if (command === 'up') setResult(Math.max(0, position - 1));
      else if (command === 'down') setResult(Math.min(results.length - 1, position + 1));
      else if (command === 'play') select(results[position]);
      return;
    }
    const step = onActions ? actionWidth : 1;
    const column = onActions ? cursor.column - cursor.column % actionWidth : cursor.column;
    if (command === 'up') setCursor({ ...cursor, row: Math.max(0, cursor.row - 1) });
    else if (command === 'down') setCursor({ ...cursor, row: Math.min(letterRows, cursor.row + 1) });
    else if (command === 'left') setCursor({ ...cursor, column: Math.max(0, column - step) });
    else if (command === 'right') {
      if (column + step < columns) setCursor({ ...cursor, column: column + step });
      else if (results.length) setResult(0);
    } else if (command === 'play') {
      press(onActions ? actions[Math.floor(cursor.column / actionWidth)] : characters[cursor.row * columns + cursor.column]);
    }
  }, key => {
    press(key === 'Backspace' ? 'Apagar' : key);
    // Enter on a physical keyboard opens the first result instead of pressing a key on the screen.
    setResult(0);
  });

  return <Box role="dialog" aria-modal="true" aria-labelledby="tv-search-title" sx={{
    position: 'absolute', inset: 0, zIndex: 1, display: 'flex', flexDirection: 'column', gap: 3, px: '5vw', pt: 4.5, bgcolor: 'background.default',
  }}>
    <Box>
      <Typography id="tv-search-title" variant="overline" sx={{ color: 'primary.main' }}>Buscar jogo</Typography>
      <Typography aria-live="polite" sx={{ minHeight: '1.2em', fontSize: 'clamp(30px, 4vw, 48px)', fontWeight: 700, letterSpacing: '-.03em', lineHeight: 1.2, whiteSpace: 'pre-wrap', color: query ? 'text.primary' : 'text.secondary' }}>
        {query || 'Digite o nome do jogo'}
      </Typography>
    </Box>
    <Box sx={{ display: 'flex', flex: 1, gap: '4vw', minHeight: 0 }}>
      <Box role="group" aria-label="Teclado" sx={{ display: 'grid', gridTemplateColumns: 'repeat(' + columns + ', 1fr)', gap: 1, alignContent: 'start', flex: 'none', width: 'min(440px, 42vw)' }}>
        {characters.map((character, index) => <ButtonBase key={character} tabIndex={-1} onClick={() => press(character)} sx={{
          height: 'min(58px, 7.5vh)', borderRadius: '10px', bgcolor: 'background.paper', fontFamily: 'inherit', fontSize: 21, fontWeight: 650,
          ...(position === null && index === cursor.row * columns + cursor.column && highlighted),
        }}>{character}</ButtonBase>)}
        {actions.map((action, index) => <ButtonBase key={action} tabIndex={-1} onClick={() => press(action)} sx={{
          gridColumn: 'span ' + actionWidth, height: 'min(58px, 7.5vh)', borderRadius: '10px', bgcolor: 'background.paper', fontFamily: 'inherit', fontSize: 17, fontWeight: 650,
          ...(position === null && onActions && index === Math.floor(cursor.column / actionWidth) && highlighted),
        }}>{action}</ButtonBase>)}
      </Box>
      <Box role="group" aria-label="Resultados" sx={{ flex: 1, minWidth: 0, overflow: 'hidden' }}>
        {results.map((game, index) => <ButtonBase key={game.id} tabIndex={-1} onClick={() => select(game)} sx={{
          display: 'flex', justifyContent: 'flex-start', gap: 2, width: '100%', px: 1.5, py: 1, borderRadius: '12px', textAlign: 'left',
          ...(index === position && highlighted),
        }}>
          <GameCover game={game} size="small"/>
          <Box sx={{ minWidth: 0 }}>
            <Typography noWrap sx={{ fontSize: 19, fontWeight: 650 }}>{game.name}</Typography>
            <Typography sx={{ fontSize: 14, opacity: .75 }}>{platformNames[game.console]}</Typography>
          </Box>
        </ButtonBase>)}
        {query && !results.length && <Typography sx={{ color: 'text.secondary', fontSize: 18 }}>Nenhum jogo encontrado.</Typography>}
        {matches.length > results.length && <Typography sx={{ mt: 1, px: 1.5, color: 'text.secondary', fontSize: 15 }}>
          Mais {matches.length - results.length}. Continue digitando para filtrar.
        </Typography>}
      </Box>
    </Box>
    <Box component="footer" sx={{ display: 'flex', alignItems: 'center', gap: 4, py: 2.5, fontSize: 15 }}>
      <PadButton letter="A" color="success">Selecionar</PadButton>
      <PadButton letter="B" color="error">Fechar</PadButton>
      <Box component="span" sx={{ ml: 'auto', color: 'text.secondary', fontSize: 13 }}>Também é possível digitar no teclado</Box>
    </Box>
  </Box>;
}
