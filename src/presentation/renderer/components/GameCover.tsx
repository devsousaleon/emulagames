import { systems } from '../../../domain/games';
import type { LibraryGame } from '../../../domain/games';
import { Glyph } from './Glyph';

export function GameCover({ game, favorite = false, size = 'normal' }: {
  game: LibraryGame; favorite?: boolean; size?: 'small' | 'normal' | 'large';
}) {
  return <div className={'cover ' + game.console + ' ' + size} aria-hidden="true">
    <i className="cover-ring"/>
    <span className="cover-tag">{systems[game.console].abbreviation}</span>
    {favorite && <span className="cover-favorite"><Glyph name="star" size={13} filled/></span>}
    {size !== 'small' && <strong className="cover-title">{game.name}</strong>}
  </div>;
}
