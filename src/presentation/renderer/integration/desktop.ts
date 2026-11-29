import type { DesktopApi } from '../../../shared/desktop-api';

declare global {
  interface Window { arcade?: DesktopApi }
}

export const desktop = window.arcade;
