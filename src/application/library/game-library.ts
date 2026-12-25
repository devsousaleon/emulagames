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

const scanInputs = [
  'ps2Executable', 'ps2BiosDirectory', 'ps3Executable', 'snesExecutable', 'gameDirectories', 'pcExecutables',
] as const satisfies readonly (keyof Settings)[];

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
  let refreshRevision = 0;

  // Updates receive the settings left by the previous write, so concurrent changes are never lost.
  function saveSettings(update: (current: Settings) => Settings) {
    const write = writes.catch(() => {}).then(async () => {
      const settings = update(state.settings);
      await store.save(settings);
      state.settings = settings;
    });
    writes = write;
    return write;
  }

  async function refresh(): Promise<void> {
    const current = ++refreshRevision;
    const settings = state.settings;
    const [bios, installations, consoles, pc] = await Promise.all([
      sources.discoverBios(settings.ps2BiosDirectory),
      sources.detectInstallations(settings),
      sources.scanConsoles(settings),
      sources.scanPc(settings),
    ]);
    if (current !== refreshRevision) return;
    // Favorites and play time do not affect the scan. Only a change to its inputs requires another one.
    if (scanInputs.some(key => state.settings[key] !== settings[key])) return refresh();

    if (!bios.some(item => item.file === state.settings.ps2BiosFile)) {
      const preferred = bios.find(item => item.file.toLowerCase() === 'scph39001.bin') ?? bios[0];
      state.settings = { ...state.settings, ps2BiosFile: preferred?.file ?? '' };
    }
    state.bios = bios;
    state.installed = installations.installed;
    state.ps3Firmware = installations.ps3Firmware;
    state.games = [...consoles, ...pc].sort((left, right) => left.name.localeCompare(right.name, 'pt-BR'));
    publish();
  }

  return { refresh, saveSettings };
}
