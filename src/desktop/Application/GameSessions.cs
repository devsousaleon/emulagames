using System.ComponentModel;
using System.Text.RegularExpressions;
using EmulaGames.Domain;

namespace EmulaGames.Application;

internal interface ISessionWindow
{
    bool IsMinimized { get; }
    bool IsMaximized { get; }
    bool IsFullscreen { get; }
    void Minimize();
    void Maximize();
    void Unmaximize();
    void SetFullscreen(bool fullscreen);
    void Focus();
}

internal interface IWindowBridge
{
    void Send(string line);
    void Close();
}

// Every callback runs on the interface thread, after the call that registered it has returned.
internal interface IGameRuntime
{
    int Start(LaunchPlan plan, Action<int> exited);
    IWindowBridge OpenBridge(int processId, LaunchPlan plan, string display, Action<string> line, Action unavailable);
}

internal interface IStateWatcher
{
    void Begin(LaunchPlan plan);
    void End();
}

internal sealed class GameSessions(
    AppState state, ISessionWindow window, IGameRuntime runtime,
    Func<Func<Settings, Settings>, Task> saveSettings, Action publish,
    Func<DateTimeOffset>? clock = null, Func<TimeSpan, CancellationToken, Task>? delay = null, IStateWatcher? states = null)
{
    private const string DirectDisplay = "direct";
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromMilliseconds(2200);
    private static readonly TimeSpan ReleaseTimeout = TimeSpan.FromMilliseconds(2100);

    private sealed class Running
    {
        public IWindowBridge? Bridge { get; set; }
        public string Phase { get; set; } = SessionPhases.Starting;
        public string? GameId { get; init; }
        public bool FromTv { get; init; }
        public (string Save, string Load)? StateKeys { get; init; }
        public DateTimeOffset StartedAt { get; set; }
        public bool ProcessEnded { get; set; }
        public string ExitNotice { get; set; } = "";
        public CancellationTokenSource? Closing { get; set; }
        public TaskCompletionSource<bool>? Release { get; set; }
    }

    private readonly Func<DateTimeOffset> clock = clock ?? (() => DateTimeOffset.UtcNow);
    private readonly Func<TimeSpan, CancellationToken, Task> delay = delay ?? Task.Delay;
    private Running? running;
    private Viewport? viewport;
    private bool launching;

    // Where the game is in the page, which has no part of it in the fullscreen.
    public Viewport? GameArea => viewport;

    public bool Active => launching || running is not null;

    private void SendBridge(string line) => running?.Bridge?.Send(line);

    private void PlaceViewport()
    {
        if (state.Session is { DirectWindow: true, Fullscreen: true }) return;
        if (window.IsMinimized) SendBridge("viewport");
        else if (window.IsFullscreen) SendBridge("viewport fullscreen");
        else if (viewport is not var (x, y, width, height)) SendBridge("viewport");
        else SendBridge("viewport " + x + " " + y + " " + width + " " + height);
    }

    private void SetDirectFullscreen(bool fullscreen)
    {
        if (state.Session is not { DirectWindow: true } session || session.Fullscreen == fullscreen) return;
        state.Session = session with { Fullscreen = fullscreen };
        if (fullscreen) SendBridge("viewport fullscreen");
        else PlaceViewport();
    }

    public void LeaveFullscreen()
    {
        if (state.Session is { } session) state.Session = session with { Tv = false };
        if (state.Session is { DirectWindow: true })
        {
            SetDirectFullscreen(false);
            publish();
        }
        if (window.IsFullscreen) window.SetFullscreen(false);
    }

    private void PatchSession(string phase, string? detail = null)
    {
        if (running is null || state.Session is not { } session) return;
        running.Phase = phase;
        // A game detached to its own window no longer belongs to the TV interface.
        var tv = phase != SessionPhases.External && session.Tv;
        state.Session = session with
        {
            Phase = phase, Detail = detail, Tv = tv,
            WindowSize = phase is SessionPhases.Starting or SessionPhases.Waiting ? null : session.WindowSize,
        };
        if (phase != SessionPhases.Embedded)
        {
            SetDirectFullscreen(false);
            if (!tv && window.IsFullscreen) window.SetFullscreen(false);
        }
        else if (tv) SetDirectFullscreen(true);
        publish();
    }

    private async Task RecordPlay(string gameId, long seconds)
    {
        try
        {
            await saveSettings(current =>
            {
                var stats = current.PlayStats.ToDictionary(entry => entry.Key, entry => entry.Value);
                stats.TryGetValue(gameId, out var previous);
                stats[gameId] = new(clock().ToUnixTimeMilliseconds(), (previous?.Seconds ?? 0) + seconds);
                return current with { PlayStats = stats };
            });
            publish();
        }
        catch { /* Losing the play time must not interrupt the game. */ }
    }

    private Task RecordElapsed(Running tracked)
    {
        if (tracked.GameId is not { } gameId) return Task.CompletedTask;
        var now = clock();
        var seconds = Math.Max(0, (long)Math.Round((now - tracked.StartedAt).TotalSeconds, MidpointRounding.AwayFromZero));
        // Restart the count so that closing the app while the game ends does not add the same time twice.
        tracked.StartedAt = now;
        return RecordPlay(gameId, seconds);
    }

    private void EndSession(Running tracked, string notice)
    {
        if (running != tracked) return;
        _ = RecordElapsed(tracked);
        states?.End();
        tracked.Bridge?.Close();
        tracked.Closing?.Cancel();
        tracked.Release?.TrySetResult(true);
        var keepFullscreen = state.Session is { Tv: true };
        running = null;
        state.Session = null;
        state.Notice = notice;
        if (!keepFullscreen && window.IsFullscreen) window.SetFullscreen(false);
        publish();
        // The controller only commands the interface while its window has the focus.
        if (tracked.FromTv) window.Focus();
    }

    private void HandleBridgeLine(Running tracked, string line)
    {
        if (running != tracked || state.Session is not { } session) return;
        if (Regex.Match(line, @"^size (\d{1,9}) (\d{1,9})\z") is { Success: true } size)
        {
            state.Session = session with { WindowSize = new(int.Parse(size.Groups[1].Value), int.Parse(size.Groups[2].Value)) };
            publish();
            return;
        }
        switch (line)
        {
            case "ended":
                EndSession(tracked, tracked.ExitNotice);
                break;
            case "close-request":
                if (tracked.Phase == SessionPhases.Embedded) Stop();
                break;
            case "leave-fullscreen":
                LeaveFullscreen();
                break;
            case "native-fallback":
                state.Session = session with { DisplayMode = DisplayModes.Native };
                PatchSession(tracked.Phase, "A composição desta janela ficou indisponível. O modo Nativo foi ativado.");
                break;
            case "no-window":
                PatchSession(SessionPhases.Waiting, "A janela nativa ainda não está disponível para ser fechada.");
                break;
            case SessionPhases.External:
                tracked.Release?.TrySetResult(true);
                PatchSession(line);
                break;
            case SessionPhases.Embedded or SessionPhases.Waiting or SessionPhases.Starting:
                if (tracked.Phase != SessionPhases.Closing) PatchSession(line, line == SessionPhases.Embedded ? session.Detail : null);
                break;
        }
    }

    // Runs a task that cannot happen together with a game.
    public async Task Reserve(Func<Task> work)
    {
        if (Active) throw new InvalidOperationException("Encerre a sessão atual para continuar.");
        launching = true;
        try { await work(); }
        finally { launching = false; }
    }

    public async Task Launch(Func<Task<LaunchPlan>> prepare, bool tv = false)
    {
        if (Active) throw new InvalidOperationException("Encerre a sessão atual para abrir outra.");
        launching = true;
        try { StartSession(await prepare(), tv); }
        finally { launching = false; }
    }

    private void StartSession(LaunchPlan plan, bool tv)
    {
        var display = plan.Platform == Platforms.Pc ? DisplayModes.Fit : DisplayModes.Native;
        if (plan.DirectWindow) display = DisplayModes.Native;
        else if (plan.GameId is { } id && state.Settings.GameDisplayModes.TryGetValue(id, out var preferred)) display = preferred;

        var tracked = running = new Running { GameId = plan.GameId, FromTv = tv, StateKeys = plan.StateKeys, StartedAt = clock() };
        if (tv && !window.IsFullscreen) window.SetFullscreen(true);
        state.Session = new()
        {
            Console = plan.Platform, Label = plan.Label, Phase = SessionPhases.Starting, DisplayMode = display, DirectWindow = plan.DirectWindow,
            Maximized = window.IsMaximized, Fullscreen = !plan.DirectWindow && window.IsFullscreen, Tv = tv, Notice = plan.Notice,
        };
        state.Notice = "";
        publish();
        if (plan.GameId is { } gameId) _ = RecordPlay(gameId, 0);

        int processId;
        try { processId = runtime.Start(plan, code => OnExited(tracked, plan, code)); }
        catch (Exception error)
        {
            const int accessDenied = 5, elevationRequired = 740;
            var elevation = plan.Platform == Platforms.Pc && error is Win32Exception { NativeErrorCode: accessDenied or elevationRequired }
                ? " Se o jogo exige elevação, abra o EmulaGames como administrador." : "";
            EndSession(tracked, "Não foi possível abrir " + plan.Application + ". " + error.Message + elevation);
            return;
        }
        states?.Begin(plan);
        try
        {
            tracked.Bridge = runtime.OpenBridge(processId, plan, plan.DirectWindow ? DirectDisplay : display,
                line => HandleBridgeLine(tracked, line), () => OnBridgeUnavailable(tracked));
            PlaceViewport();
        }
        catch (Exception error)
        {
            PatchSession(SessionPhases.External, "A janela abriu separadamente. " + error.Message);
        }
    }

    private void OnExited(Running tracked, LaunchPlan plan, int code)
    {
        tracked.ProcessEnded = true;
        // Windows reports crashes as unsigned codes, such as 3221225477 for an access violation.
        tracked.ExitNotice = code == 0 ? "" : plan.Application + " encerrou com o código " + unchecked((uint)code) + ".";
        // A PC game may continue in another process, which the bridge follows.
        if (plan.Platform != Platforms.Pc || tracked.Bridge is null) EndSession(tracked, tracked.ExitNotice);
    }

    private void OnBridgeUnavailable(Running tracked)
    {
        if (running != tracked || tracked.Bridge is null) return;
        tracked.Bridge = null;
        if (tracked.ProcessEnded) EndSession(tracked, tracked.ExitNotice);
        else PatchSession(SessionPhases.External, "A integração da janela ficou indisponível. A sessão continua na janela original.");
    }

    public void Stop()
    {
        if (running is not { } tracked || state.Session is null) return;
        if (tracked.Bridge is null) throw new InvalidOperationException("Encerre a sessão pela janela aberta.");
        var previous = tracked.Phase == SessionPhases.Closing ? SessionPhases.Embedded : tracked.Phase;
        SendBridge("close");
        PatchSession(SessionPhases.Closing);
        tracked.Closing?.Cancel();
        tracked.Closing = new();
        ReportPendingClose(tracked, previous, tracked.Closing.Token);
    }

    private async void ReportPendingClose(Running tracked, string previous, CancellationToken cancellation)
    {
        try { await delay(CloseTimeout, cancellation); }
        catch (OperationCanceledException) { return; }
        if (running == tracked && tracked.Phase == SessionPhases.Closing)
            PatchSession(previous, state.Session?.Notice is null ? "Se houver uma confirmação aberta, conclua a ação na janela do jogo."
                : "O jogo ainda está sendo preparado e será encerrado ao fim desta etapa.");
    }

    // The page reads the controller even while another program is in use, so the bridge only obeys with the game in front.
    public void PadAction(string? action)
    {
        if (running is not { Phase: SessionPhases.Embedded } tracked) return;
        switch (action)
        {
            case "save" or "load":
                if (tracked.StateKeys is var (save, load)) SendBridge("press " + (action == "save" ? save : load).Substring(1));
                break;
            case "quit":
                SendBridge("ask-close");
                break;
            default:
                throw new ArgumentException("Ação do controle inválida.");
        }
    }

    public void Attach()
    {
        if (running is null || state.Session is null) return;
        if (running.Bridge is null)
            throw new InvalidOperationException("A integração desta sessão está indisponível. Abra uma nova sessão para tentar novamente.");
        PatchSession(SessionPhases.Starting);
        SendBridge("attach");
        PlaceViewport();
    }

    public void Detach() => SendBridge("detach");

    public async Task SetDisplayMode(string mode)
    {
        if (running is not { Bridge: not null, Phase: not (SessionPhases.Closing or SessionPhases.External) } current) return;
        if (state.Session is not { DirectWindow: false } session || session.DisplayMode == mode) return;
        if (current.GameId is { } id)
        {
            await saveSettings(settings =>
            {
                var modes = settings.GameDisplayModes.ToDictionary(entry => entry.Key, entry => entry.Value);
                modes[id] = mode;
                return settings with { GameDisplayModes = modes };
            });
        }
        if (running != current || state.Session is null) return;
        state.Session = state.Session with { DisplayMode = mode, Detail = null };
        SendBridge("display " + mode);
        publish();
    }

    public void WindowAction(string? action)
    {
        if (running is null || state.Session is not { } session) return;
        var canExpand = running is { Bridge: not null, Phase: SessionPhases.Embedded };
        switch (action)
        {
            case "minimize":
                window.Minimize();
                break;
            case "toggle-maximize":
                if (session.Fullscreen) return;
                if (window.IsMaximized) window.Unmaximize();
                else window.Maximize();
                break;
            case "toggle-fullscreen" when session.DirectWindow:
                if (!canExpand) return;
                SetDirectFullscreen(!session.Fullscreen);
                publish();
                break;
            case "toggle-fullscreen":
                if (window.IsFullscreen) window.SetFullscreen(false);
                else if (canExpand) window.SetFullscreen(true);
                break;
            default:
                throw new ArgumentException("Ação de janela inválida.");
        }
    }

    public void SetViewport(Viewport? bounds)
    {
        viewport = bounds;
        PlaceViewport();
    }

    public void OnFocus()
    {
        if (state.Session is { DirectWindow: true, Fullscreen: false }) SendBridge("raise");
    }

    public void OnMinimize()
    {
        if (state.Session is { DirectWindow: true, Fullscreen: true })
        {
            SetDirectFullscreen(false);
            publish();
        }
        else PlaceViewport();
    }

    public void OnRestore()
    {
        if (state.Session is { DirectWindow: true, Tv: true, Phase: SessionPhases.Embedded })
        {
            SetDirectFullscreen(true);
            publish();
        }
        else PlaceViewport();
    }

    public void OnWindowModeChanged()
    {
        if (state.Session is { } session)
        {
            state.Session = session with { Maximized = window.IsMaximized, Fullscreen = session.DirectWindow ? session.Fullscreen : window.IsFullscreen };
            publish();
        }
        PlaceViewport();
    }

    public async Task ReleaseForExit()
    {
        if (running is not { } current) return;
        if (current.Bridge is not null && current.Phase != SessionPhases.External)
        {
            current.Release = new();
            SendBridge("detach");
            await Task.WhenAny(current.Release.Task, delay(ReleaseTimeout, CancellationToken.None));
        }
        states?.End();
        await RecordElapsed(current);
        current.Bridge?.Close();
    }
}
