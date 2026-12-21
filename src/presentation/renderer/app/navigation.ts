export type Page = 'home' | 'library' | 'settings' | 'session';

export const pageTitles: Record<Page, string> = {
  home: 'Início', library: 'Biblioteca', settings: 'Configurações', session: 'Sessão',
};
