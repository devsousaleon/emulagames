import Star from '@mui/icons-material/Star';
import Box from '@mui/material/Box';
import { systems } from '../../../domain/games';
import type { LibraryGame } from '../../../domain/games';

const sizes = {
  small: { padding: '3px', radius: '6px', ring: 5, title: 0, tag: 8 },
  normal: { padding: '11px', radius: '12px', ring: 15, title: 15, tag: 10 },
  large: { padding: '16px', radius: '16px', ring: 24, title: 21, tag: 10 },
};

export function GameCover({ game, favorite = false, size = 'normal' }: {
  game: LibraryGame; favorite?: boolean; size?: keyof typeof sizes;
}) {
  const { padding, radius, ring, title, tag } = sizes[size];
  return <Box className="cover" aria-hidden="true" sx={theme => {
    const tone = theme.palette.tones[game.console];
    return {
      position: 'relative', isolation: 'isolate', display: 'flex', flexDirection: 'column',
      justifyContent: size === 'small' ? 'flex-end' : 'space-between', width: size === 'small' ? 34 : '100%',
      aspectRatio: '3 / 4', overflow: 'hidden', p: padding, border: 1, borderColor: tone.line, borderRadius: radius,
      bgcolor: tone.background, color: tone.text, textAlign: 'left',
      transition: 'transform .15s ease, border-color .15s ease, box-shadow .15s ease',
      '&::before': {
        content: '""', position: 'absolute', zIndex: -1, right: '-34%', bottom: '-22%', width: '92%', aspectRatio: '1',
        border: ring + 'px solid ' + tone.line, borderRadius: '50%',
      },
    };
  }}>
    <Box component="span" sx={{
      alignSelf: 'flex-start', px: size === 'small' ? '2px' : '7px', py: size === 'small' ? '1px' : '3px', borderRadius: '6px',
      bgcolor: size === 'small' ? 'transparent' : 'background.paper', fontSize: tag, fontWeight: 800, letterSpacing: '.03em', lineHeight: 1.4,
    }}>{systems[game.console].abbreviation}</Box>
    {favorite && <Star sx={{ position: 'absolute', top: 9, right: 9, fontSize: 17, color: 'favorite' }}/>}
    {size !== 'small' && <Box component="strong" sx={{
      fontSize: title, fontWeight: 780, lineHeight: 1.12, letterSpacing: '-.02em', overflowWrap: 'anywhere',
    }}>{game.name}</Box>}
  </Box>;
}
