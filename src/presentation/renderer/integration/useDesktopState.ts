import { useEffect, useState } from 'react';
import type { DesktopApi, Snapshot, StartupProgress } from '../../../shared/desktop-api';
import { defaultHotkeys, noChoices } from '../../../domain/settings';
import { demoSnapshot } from './demo';

export type Run = (action: () => Promise<void>) => void;

const empty: Snapshot = {
  settings: {
    startMode: 'desktop', ps2Executable: '', ps2External: false, ps2BiosDirectory: '', ps2BiosFile: '', ps3Executable: '', ps3External: false,
    gameDirectories: { ps2: [], ps3: [], snes: [], pc: [] }, pcExecutables: {}, gameDisplayModes: {}, general: noChoices, consoleGeneral: {}, gameGeneral: {}, hotkeys: defaultHotkeys, favorites: [], playStats: {},
  },
  bios: [],
  games: [],
  installed: { ps2: false, ps3: false, snes: false }, bundled: {},
  ps3Firmware: false,
  ps3Folder: '',
  session: null,
  notice: '',
  version: '',
  portable: false,
  update: { phase: 'unsupported' },
  updateTokenSaved: false,
};

export function useDesktopState(desktop?: DesktopApi) {
  const [state, setState] = useState<Snapshot>(() => !desktop && new URLSearchParams(location.search).has('demo') ? demoSnapshot(empty) : empty);
  const [ready, setReady] = useState(!desktop);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [refreshing, setRefreshing] = useState(false);
  const [startup, setStartup] = useState<StartupProgress>({ percent: 45, label: 'Preparando a interface' });

  useEffect(() => {
    if (!desktop) return;
    let active = true;
    const apply = (value: Snapshot) => {
      if (active) {
        setState(value);
        setReady(true);
      }
    };
    const unsubscribe = desktop.onSnapshot(apply);
    const updateProgress = (value: StartupProgress) => {
      if (active) setStartup(previous => value.percent >= previous.percent ? value : previous);
    };
    const unsubscribeProgress = desktop.onStartup(updateProgress);
    desktop.startup().then(updateProgress).catch(() => {});
    desktop.snapshot().then(apply).catch((failure: Error) => { if (active) setError(failure.message); });
    return () => { active = false; unsubscribe(); unsubscribeProgress(); };
  }, [desktop]);

  const reportError = (failure: Error) => {
    setError(failure.message);
  };

  const run: Run = action => {
    setError('');
    setBusy(true);
    action().catch(reportError).finally(() => setBusy(false));
  };

  const refresh = () => {
    if (!desktop || busy || refreshing) return;
    setError('');
    setRefreshing(true);
    desktop.refresh().catch(reportError).finally(() => setRefreshing(false));
  };

  return { state, ready, error, busy, refreshing, startup, run, refresh };
}
