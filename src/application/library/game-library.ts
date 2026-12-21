import type { ConsoleId, Game, LibraryGame, PcGame } from '../../domain/games';
import type { BiosOption, Settings } from '../../domain/settings';

interface Installations {
  installed: Record<ConsoleId, boolean>;
  ps3Firmware: boolean;
}

interface LibraryState extends Installations {
  settings: Settings;
  bios: BiosOption[];
  games: LibraryGame[];
}

export function createGameLibrary(
  state: LibraryState,
  store: { save(settings: Settings): Promise<void> },
  sources: {
    detectInstallations(settings: Settings): Promise<Installations>;
    discoverBios(directory: string): Promise<BiosOption[]>;
    scanConsoles(settings: Settings): Promise<Game[]>;
    scanPc(settings: Settings): Promise<PcGame[]>;
  },
  publish: () => void,
) {
  let writes = Promise.resolve();
  let settingsRevision = 0;
  let refreshRevision = 0;

  function saveSettings(update: Settings | ((current: Settings) => Settings)) {
    const write = writes.catch(() => {}).then(async () => {
      const settings = typeof update === 'function' ? update(state.settings) : update;
      await store.save(settings);
      state.settings = settings;
      settingsRevision++;
    });
    writes = write;
    return write;
  }

  async function refresh() {
    const current = ++refreshRevision;
    const revision = settingsRevision;
    const settings = state.settings;
    const [bios, installations, consoles, pc] = await Promise.all([
      sources.discoverBios(settings.ps2BiosDirectory),
      sources.detectInstallations(settings),
      sources.scanConsoles(settings),
      sources.scanPc(settings),
    ]);
    if (current !== refreshRevision || revision !== settingsRevision) return;

    if (!bios.some(item => item.file === settings.ps2BiosFile)) {
      const preferred = bios.find(item => item.file.toLowerCase() === 'scph39001.bin') ?? bios[0];
      state.settings = { ...settings, ps2BiosFile: preferred?.file ?? '' };
    }
    state.bios = bios;
    state.installed = installations.installed;
    state.ps3Firmware = installations.ps3Firmware;
    state.games = [...consoles, ...pc].sort((left, right) => left.name.localeCompare(right.name, 'pt-BR'));
    publish();
  }

  return { refresh, saveSettings };
}
