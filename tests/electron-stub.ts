// Substitui o Electron nos testes: guarda os canais registrados e responde aos seletores de arquivo.
type Handler = (event: unknown, ...args: unknown[]) => Promise<unknown>;

export const handlers = new Map<string, Handler>();
export const picker = { path: '' };
export const ipcMain = {
  handle: (channel: string, handler: Handler) => { handlers.set(channel, handler); },
  on() {},
};
export const dialog = {
  showOpenDialog: async () => ({ canceled: false, filePaths: [picker.path] }),
};
export const opened: string[] = [];
export const shell = { showItemInFolder() {}, openExternal: async (url: string) => { opened.push(url); } };
