import type { PlatformId } from '../../domain/games';
import type { Settings } from '../../domain/settings';
import type { DisplayMode, LaunchMode, Session, Viewport } from '../../domain/session';

export interface LaunchPlan {
  platform: PlatformId;
  mode: LaunchMode;
  label: string;
  application: string;
  installation: { executable: string; cwd: string };
  args: string[];
  gameId?: string;
  directWindow?: boolean;
}

interface SessionWindow {
  isMinimized(): boolean;
  isMaximized(): boolean;
  isFullScreen(): boolean;
  minimize(): void;
  maximize(): void;
  unmaximize(): void;
  setFullScreen(fullscreen: boolean): void;
  focus(): void;
}

export interface WindowBridge {
  send(line: string): void;
  close(): void;
}

export interface GameRuntime {
  start(plan: LaunchPlan, events: {
    ready(pid: number): void;
    failed(message: string, code?: string): void;
    exited(code: number | null, signal: string | null): void;
  }): void;
  openBridge(pid: number, plan: LaunchPlan, display: DisplayMode | 'direct', events: {
    line(line: string): void;
    unavailable(): void;
  }): WindowBridge;
}

interface RunningSession {
  bridge: WindowBridge | null;
  phase: Session['phase'];
  gameId?: string;
  fromTv: boolean;
  startedAt: number;
  processEnded: boolean;
  exitNotice: string;
  closeTimer?: ReturnType<typeof setTimeout>;
  released?: () => void;
}

export function createGameSessions(
  state: { session: Session | null; notice: string; settings: Settings },
  window: SessionWindow,
  runtime: GameRuntime,
  saveSettings: (update: (current: Settings) => Settings) => Promise<void>,
  publish: () => void,
) {
  let session: RunningSession | null = null;
  let viewport: Viewport | null = null;
  let launching = false;

  function sendBridge(line: string) {
    session?.bridge?.send(line);
  }

  function placeViewport() {
    if (state.session?.directWindow && state.session.fullscreen) return;
    if (window.isMinimized()) sendBridge('viewport');
    else if (window.isFullScreen()) sendBridge('viewport fullscreen');
    else if (!viewport) sendBridge('viewport');
    else {
      const { x, y, width, height } = viewport;
      sendBridge('viewport ' + [x, y, width, height].join(' '));
    }
  }

  function setDirectFullscreen(fullscreen: boolean) {
    if (!state.session?.directWindow || state.session.fullscreen === fullscreen) return;
    state.session = { ...state.session, fullscreen };
    if (fullscreen) sendBridge('viewport fullscreen');
    else placeViewport();
  }

  function leaveFullscreen() {
    if (state.session?.tv) state.session = { ...state.session, tv: false };
    if (state.session?.directWindow) {
      setDirectFullscreen(false);
      publish();
    }
    if (window.isFullScreen()) window.setFullScreen(false);
  }

  function patchSession(phase: Session['phase'], detail?: string) {
    if (!session || !state.session) return;
    session.phase = phase;
    const windowSize = phase === 'starting' || phase === 'waiting' ? undefined : state.session.windowSize;
    // A game detached to its own window no longer belongs to the TV interface.
    const tv = phase !== 'external' && state.session.tv;
    state.session = { ...state.session, phase, detail, windowSize, tv };
    if (phase !== 'embedded') {
      if (state.session.directWindow) setDirectFullscreen(false);
      if (!tv && window.isFullScreen()) window.setFullScreen(false);
    } else if (tv) setDirectFullscreen(true);
    publish();
  }

  function recordPlay(gameId: string, seconds: number) {
    return saveSettings(current => {
      const previous = current.playStats[gameId];
      return {
        ...current,
        playStats: { ...current.playStats, [gameId]: { lastPlayed: Date.now(), seconds: (previous?.seconds ?? 0) + seconds } },
      };
    }).then(publish, () => {});
  }

  async function recordElapsed(tracked: RunningSession) {
    if (!tracked.gameId) return;
    const now = Date.now();
    const seconds = Math.max(0, Math.round((now - tracked.startedAt) / 1000));
    // Restart the count so that closing the app while the game ends does not add the same time twice.
    tracked.startedAt = now;
    await recordPlay(tracked.gameId, seconds);
  }

  function endSession(tracked: RunningSession, notice: string) {
    if (session !== tracked) return;
    void recordElapsed(tracked);
    tracked.bridge?.close();
    clearTimeout(tracked.closeTimer);
    tracked.released?.();
    const keepFullscreen = state.session?.tv;
    session = null;
    state.session = null;
    state.notice = notice;
    if (!keepFullscreen && window.isFullScreen()) window.setFullScreen(false);
    publish();
    // The controller only commands the interface while its window has the focus.
    if (tracked.fromTv) window.focus();
  }

  function handleBridgeLine(tracked: RunningSession, line: string) {
    if (session !== tracked || !state.session) return;
    if (line === 'ended') {
      endSession(tracked, tracked.exitNotice);
      return;
    }
    if (line === 'leave-fullscreen') {
      leaveFullscreen();
      return;
    }
    const size = /^size (\d+) (\d+)$/.exec(line);
    if (size) {
      state.session = { ...state.session, windowSize: { width: Number(size[1]), height: Number(size[2]) } };
      publish();
      return;
    }
    if (line === 'external' && tracked.released) {
      const release = tracked.released;
      tracked.released = undefined;
      release();
    }
    if (line === 'native-fallback') {
      state.session = { ...state.session, displayMode: 'native' };
      patchSession(tracked.phase, 'A composição desta janela ficou indisponível. O modo Nativo foi ativado.');
    } else if (line === 'no-window') {
      patchSession('waiting', 'A janela nativa ainda não está disponível para ser fechada.');
    } else if (line === 'embedded' || line === 'waiting' || line === 'starting' || line === 'external') {
      if (tracked.phase !== 'closing' || line === 'external') patchSession(line, line === 'embedded' ? state.session.detail : undefined);
    }
  }

  function startSession(plan: LaunchPlan, tv: boolean) {
    const { platform, application, label, gameId, directWindow = false } = plan;
    const preferredDisplay = gameId ? state.settings.gameDisplayModes[gameId] : undefined;
    const displayMode = directWindow ? 'native' : preferredDisplay ?? (platform === 'pc' ? 'fit' : 'native');
    const tracked: RunningSession = { bridge: null, phase: 'starting', gameId, fromTv: tv, startedAt: Date.now(), processEnded: false, exitNotice: '' };
    session = tracked;
    if (tv && !window.isFullScreen()) window.setFullScreen(true);
    state.session = {
      console: platform, label, phase: 'starting', displayMode, directWindow,
      maximized: window.isMaximized(), fullscreen: !directWindow && window.isFullScreen(), tv,
    };
    state.notice = '';
    publish();
    if (gameId) void recordPlay(gameId, 0);

    const failed = (message: string, code?: string) => {
      const access = platform === 'pc' && (code === 'EACCES' || code === 'EPERM' || code === 'UNKNOWN')
        ? ' Se o jogo exige elevação, abra o EmulaGames como administrador.' : '';
      endSession(tracked, 'Não foi possível abrir ' + application + '. ' + message + access);
    };
    const events: Parameters<GameRuntime['start']>[1] = {
      failed,
      exited(code, signal) {
        tracked.processEnded = true;
        tracked.exitNotice = code !== null && code !== 0
          ? application + ' encerrou com o código ' + code + '.'
          : signal ? application + ' encerrou a sessão (' + signal + ').' : '';
        if (platform !== 'pc' || !tracked.bridge) endSession(tracked, tracked.exitNotice);
      },
      ready(pid) {
        if (session !== tracked) return;
        try {
          tracked.bridge = runtime.openBridge(pid, plan, directWindow ? 'direct' : displayMode, {
            line: line => handleBridgeLine(tracked, line),
            unavailable() {
              if (session !== tracked || !tracked.bridge) return;
              tracked.bridge = null;
              if (tracked.processEnded) endSession(tracked, tracked.exitNotice);
              else patchSession('external', 'A integração da janela ficou indisponível. A sessão continua na janela original.');
            },
          });
          placeViewport();
        } catch (error) {
          patchSession('external', 'A janela abriu separadamente. ' + (error instanceof Error ? error.message : String(error)));
        }
      },
    };
    try {
      runtime.start(plan, events);
    } catch (error) {
      // Windows can reject an executable synchronously, before the process emits any event.
      failed(error instanceof Error ? error.message : String(error), (error as NodeJS.ErrnoException | null)?.code);
    }
  }

  async function launch(prepare: () => Promise<LaunchPlan>, tv = false) {
    if (session || launching) throw new Error('Encerre a sessão atual para abrir outra.');
    launching = true;
    try {
      startSession(await prepare(), tv);
    } finally {
      launching = false;
    }
  }

  function stop() {
    if (!session || !state.session) return;
    if (!session.bridge) throw new Error('Encerre a sessão pela janela aberta.');
    const tracked = session;
    const previous = tracked.phase === 'closing' ? 'embedded' : tracked.phase;
    sendBridge('close');
    patchSession('closing');
    clearTimeout(tracked.closeTimer);
    tracked.closeTimer = setTimeout(() => {
      if (session === tracked && tracked.phase === 'closing') {
        patchSession(previous, 'Se houver uma confirmação aberta, conclua a ação na janela do jogo.');
      }
    }, 2200);
  }

  function attach() {
    if (!session || !state.session) return;
    if (!session.bridge) throw new Error('A integração desta sessão está indisponível. Abra uma nova sessão para tentar novamente.');
    patchSession('starting');
    sendBridge('attach');
    placeViewport();
  }

  async function setDisplayMode(mode: DisplayMode) {
    const current = session;
    if (!current?.bridge || !state.session || state.session.directWindow ||
        current.phase === 'closing' || current.phase === 'external') return;
    if (state.session.displayMode === mode) return;
    if (current.gameId) {
      const id = current.gameId;
      await saveSettings(settings => ({
        ...settings, gameDisplayModes: { ...settings.gameDisplayModes, [id]: mode },
      }));
    }
    if (session !== current || !state.session) return;
    state.session = { ...state.session, displayMode: mode, detail: undefined };
    sendBridge('display ' + mode);
    publish();
  }

  function windowAction(action: unknown) {
    if (!session || !state.session) return;
    if (action === 'minimize') window.minimize();
    else if (action === 'toggle-maximize') {
      if (state.session.fullscreen) return;
      if (window.isMaximized()) window.unmaximize();
      else window.maximize();
    } else if (action === 'toggle-fullscreen') {
      if (state.session.directWindow) {
        if (session.bridge && session.phase === 'embedded') {
          setDirectFullscreen(!state.session.fullscreen);
          publish();
        }
      } else if (window.isFullScreen()) window.setFullScreen(false);
      else if (session.bridge && session.phase === 'embedded') window.setFullScreen(true);
    } else {
      throw new Error('Ação de janela inválida.');
    }
  }

  function setViewport(bounds: Viewport | null) {
    viewport = bounds;
    placeViewport();
  }

  function onFocus() {
    if (state.session?.directWindow && !state.session.fullscreen) sendBridge('raise');
  }

  function onMinimize() {
    if (state.session?.directWindow && state.session.fullscreen) {
      setDirectFullscreen(false);
      publish();
    } else placeViewport();
  }

  function onRestore() {
    if (state.session?.directWindow && state.session.tv && state.session.phase === 'embedded') {
      setDirectFullscreen(true);
      publish();
    } else placeViewport();
  }

  function onWindowModeChanged() {
    if (state.session) {
      state.session = {
        ...state.session, maximized: window.isMaximized(),
        fullscreen: state.session.directWindow ? state.session.fullscreen : window.isFullScreen(),
      };
      publish();
    }
    placeViewport();
  }

  async function releaseForExit() {
    const current = session;
    if (current?.bridge && current.phase !== 'external') {
      await new Promise<void>(resolveRelease => {
        const timer = setTimeout(resolveRelease, 2100);
        current.released = () => { clearTimeout(timer); resolveRelease(); };
        sendBridge('detach');
      });
    }
    if (current) await recordElapsed(current);
    current?.bridge?.close();
  }

  return {
    active: () => launching || session !== null,
    launch, stop, attach, detach: () => sendBridge('detach'), setDisplayMode, windowAction,
    setViewport, leaveFullscreen, onFocus, onMinimize, onRestore, onWindowModeChanged, releaseForExit,
  };
}
