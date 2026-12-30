using System;
using System.Diagnostics;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

internal sealed partial class WindowBridge
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Box {
        public int Left, Top, Right, Bottom;
        public int Width { get { return Right - Left; } }
        public int Height { get { return Bottom - Top; } }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Placement {
        public uint Length, Flags, ShowCommand;
        public int MinX, MinY, MaxX, MaxY;
        public Box Normal;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message {
        public IntPtr Window;
        public uint Id;
        public UIntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public Point Point;
        public uint Private;
    }

    private delegate bool WindowCallback(IntPtr hwnd, IntPtr unused);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr unused);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Box box);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out Box box);
    [DllImport("user32.dll")] private static extern bool GetWindowPlacement(IntPtr hwnd, ref Placement placement);
    [DllImport("user32.dll")] private static extern bool SetWindowPlacement(IntPtr hwnd, ref Placement placement);
    [DllImport("kernel32.dll")] private static extern IntPtr OpenThread(uint access, bool inherit, uint thread);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetThreadDescription(IntPtr thread, out IntPtr description);
    [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr memory);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int length);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int length);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
    [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr hwnd);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetStyle(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)] private static extern int SetStyle(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] private static extern bool AdjustWindowRect(ref Box rectangle, uint style, bool menu);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr hwnd, int command);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hwnd, ref Point point);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(int extendedStyle, string className, string title, int style,
        int x, int y, int width, int height, IntPtr owner, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool PeekMessage(out Message message, IntPtr hwnd, uint min, uint max, uint remove);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref Message message);
    [DllImport("user32.dll", EntryPoint = "DispatchMessageW")] private static extern IntPtr DispatchMessage(ref Message message);
    [DllImport("kernel32.dll")] private static extern void SetLastError(uint error);

    private const int StyleIndex = -16, ExtendedStyleIndex = -20;
    private const int Child = 0x40000000, Popup = unchecked((int)0x80000000);
    private const int Caption = 0x00C00000, Frame = 0x00040000, SystemMenu = 0x00080000;
    private const int MinMax = 0x00030000, Minimized = 0x20000000, Maximized = 0x01000000;
    private const int AppWindow = 0x00040000;
    private const int ToolWindow = 0x00000080, ClipChildren = 0x02000000;
    private const uint Async = 0x4000, NoActivate = 0x0010, FrameChanged = 0x0020;
    private const uint Show = 0x0040, Hide = 0x0080, NoSize = 0x0001, NoMove = 0x0002, NoZOrder = 0x0004;
    private const uint ThreadQueryLimitedInformation = 0x0800;
    private const uint WmClose = 0x0010, WmActivate = 0x0006, WmSetFocus = 0x0007, WmKillFocus = 0x0008;

    private sealed class DockedWindow {
        public IntPtr Handle, Parent, Owner;
        public Box Original;
        public Placement Placement;
        public int Style, ExtendedStyle;
        public bool IsMain, WasVisible;
    }

    private sealed class Candidate {
        public IntPtr Handle;
        public bool IsMain;
        public long Area;
        public int Priority;
    }

    private readonly ConcurrentQueue<string> commands = new ConcurrentQueue<string>();
    private readonly uint pid;
    private readonly ProcessTree processes;
    private readonly IntPtr host;
    private IntPtr surface;
    private readonly string console;
    private readonly bool pauseUnfocused;
    private readonly bool preferGame, directWindow;
    private string display;
    private DockedWindow active, parked, detachedActive, detachedParked;
    private Box viewport;
    private Box surfaceBounds;
    private bool hasViewport, fullscreen, outside, dirty = true, quitting;
    private DateTime deadline = DateTime.UtcNow.AddSeconds(18);
    private uint lastDpi;
    private string previous = "";
    private string previousSize = "";
    private bool sawGameWindow, announcedFocus;
    private DateTime lastFocus, lastPause, openedAt;
    private bool pauseConfirmed;

    private WindowBridge(uint pid, IntPtr host, string console, bool preferGame, string display, bool pauseUnfocused)
    {
        this.pid = pid;
        this.host = host;
        this.console = console;
        this.preferGame = preferGame;
        this.pauseUnfocused = pauseUnfocused;
        directWindow = console == "pc" && display == "direct";
        this.display = directWindow ? "native" : display;
        if (console == "pc") processes = new ProcessTree(pid);
    }

    private bool BelongsToProcess(IntPtr hwnd)
    {
        uint owner;
        return hwnd != IntPtr.Zero && IsWindow(hwnd) &&
            GetWindowThreadProcessId(hwnd, out owner) != 0 &&
            (processes == null ? owner == pid : processes.Contains(owner));
    }

    private List<Candidate> FindWindows()
    {
        var list = new List<Candidate>();
        IntPtr foreground = processes == null ? IntPtr.Zero : GetForegroundWindow();
        EnumWindows(delegate(IntPtr hwnd, IntPtr unused) {
            if (!BelongsToProcess(hwnd) || !IsWindowVisible(hwnd)) return true;

            var className = new StringBuilder(128);
            GetClassName(hwnd, className, className.Capacity);
            if (processes != null) {
                if (className.ToString() == "ConsoleWindowClass" || className.ToString() == "CASCADIA_HOSTING_WINDOW_CLASS") return true;
                if (GetWindow(hwnd, 4) != IntPtr.Zero || (GetStyle(hwnd, ExtendedStyleIndex) & ToolWindow) != 0) return true;
                Box client;
                if (GetClientRect(hwnd, out client) && client.Width >= 300 && client.Height >= 180) {
                    list.Add(new Candidate {
                        Handle = hwnd, Area = (long)client.Width * client.Height, Priority = hwnd == foreground ? 3 : 2
                    });
                }
                return true;
            }

            bool snes = console == "snes";
            if (!snes && !className.ToString().StartsWith("Qt", StringComparison.Ordinal)) return true;

            var buffer = new StringBuilder(512);
            GetWindowText(hwnd, buffer, buffer.Capacity);
            string title = buffer.ToString();
            if (String.IsNullOrWhiteSpace(title)) return true;

            // ares uses the name of the game as the title, so its window is recognized by the class.
            bool main = snes ? className.ToString() == "hiroWindow" :
                console == "ps3" ? title.StartsWith("RPCS3", StringComparison.OrdinalIgnoreCase) :
                title.StartsWith("PCSX2", StringComparison.OrdinalIgnoreCase);
            bool game = !snes && (title.IndexOf("FPS", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("OSDSYS", StringComparison.OrdinalIgnoreCase) >= 0);
            if (GetWindow(hwnd, 4) != IntPtr.Zero && !game) return true;

            Box rect;
            if (!GetWindowRect(hwnd, out rect)) return true;
            int style = GetStyle(hwnd, StyleIndex);
            if (IsIconic(hwnd) && main) {
                var placement = NewPlacement();
                if (GetWindowPlacement(hwnd, ref placement)) rect = placement.Normal;
            }
            if (rect.Width < (snes ? 250 : 300) || rect.Height < 180) return true;
            if (!main && !game && !(preferGame && (style & Frame) != 0)) return true;

            list.Add(new Candidate {
                Handle = hwnd, IsMain = main && !game,
                Area = (long)rect.Width * rect.Height,
                Priority = game ? 3 : main ? 1 : 2
            });
            return true;
        }, IntPtr.Zero);
        return list.OrderByDescending(window => window.Priority).ThenByDescending(window => window.Area).ToList();
    }

    private static Placement NewPlacement()
    {
        return new Placement { Length = (uint)Marshal.SizeOf(typeof(Placement)) };
    }

    private DockedWindow Remember(Candidate candidate)
    {
        IntPtr hwnd = candidate.Handle;
        Box original;
        if (!GetWindowRect(hwnd, out original)) return null;

        var window = new DockedWindow {
            Handle = hwnd, IsMain = candidate.IsMain, Original = original,
            Parent = GetParent(hwnd), Owner = GetWindow(hwnd, 4), WasVisible = IsWindowVisible(hwnd),
            Style = GetStyle(hwnd, StyleIndex), ExtendedStyle = GetStyle(hwnd, ExtendedStyleIndex),
            Placement = NewPlacement()
        };
        GetWindowPlacement(hwnd, ref window.Placement);
        return window;
    }

    // ares still discounts the borders that the window lost, and the image would not reach the edges.
    private Box LostBorders(DockedWindow window)
    {
        var borders = new Box();
        // ares calculates them with this same function, which ignores the scale of the current monitor.
        if (console == "snes") AdjustWindowRect(ref borders, unchecked((uint)window.Style), false);
        return borders;
    }

    private bool Dock(DockedWindow window)
    {
        IntPtr hwnd = window.Handle;
        if (IsIconic(hwnd) || (GetStyle(hwnd, StyleIndex) & Maximized) != 0) ShowWindowAsync(hwnd, 9);
        SetStyle(hwnd, StyleIndex, (window.Style & ~(Popup | Caption | Frame | SystemMenu | MinMax | Minimized | Maximized)) | Child);
        SetStyle(hwnd, ExtendedStyleIndex, window.ExtendedStyle & ~AppWindow);
        SetLastError(0);
        IntPtr oldParent = SetParent(hwnd, surface);
        if ((oldParent == IntPtr.Zero && Marshal.GetLastWin32Error() != 0) || GetParent(hwnd) != surface) {
            Restore(window, true);
            return false;
        }
        dirty = true;
        return true;
    }

    private DockedWindow Integrate(Candidate candidate)
    {
        var window = Remember(candidate);
        if (window == null) return null;
        if (directWindow) {
            PrepareDirectWindow(window);
            return window;
        }
        if (display != "native") {
            if (StartProjection(window)) return window;
            display = "native";
            Console.WriteLine("native-fallback");
        }
        return Dock(window) ? window : null;
    }

    private void Restore(DockedWindow window, bool visible)
    {
        if (window == null || !BelongsToProcess(window.Handle)) return;
        IntPtr targetParent = (window.Style & Child) != 0 ? window.Parent : IntPtr.Zero;
        if ((GetStyle(window.Handle, StyleIndex) & Child) != 0 || targetParent != IntPtr.Zero)
            SetParent(window.Handle, targetParent);
        SetStyle(window.Handle, StyleIndex, window.Style);
        SetStyle(window.Handle, ExtendedStyleIndex, window.ExtendedStyle);
        if (targetParent == IntPtr.Zero) {
            SetOwner(window.Handle, IsWindow(window.Owner) ? window.Owner : IntPtr.Zero);
        }

        Box raw = window.Original;
        SetWindowPos(window.Handle, IntPtr.Zero, raw.Left, raw.Top, raw.Width, raw.Height,
            Async | NoActivate | FrameChanged | (visible ? Show : Hide));
        if (!visible || !window.WasVisible) return;
        if (window.Placement.ShowCommand == 3) SetWindowPlacement(window.Handle, ref window.Placement);
        ShowWindowAsync(window.Handle, window.Placement.ShowCommand == 3 ? 3 : 5);
    }

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPointer(IntPtr hwnd, int index, IntPtr value);

    private static void SetOwner(IntPtr hwnd, IntPtr owner)
    {
        if (IntPtr.Size == 8) SetWindowLongPointer(hwnd, -8, owner);
        else SetStyle(hwnd, -8, owner.ToInt32());
    }

    private void Sync()
    {
        if (processes != null && !processes.Refresh(sawGameWindow)) {
            quitting = true;
            Console.WriteLine("ended");
            return;
        }
        if (outside) return;
        if (active != null && !BelongsToProcess(active.Handle)) {
            RestoreFullscreenWindow();
            StopProjection();
            active = null;
            previousSize = "";
        }
        if (parked != null && !BelongsToProcess(parked.Handle)) parked = null;

        Candidate best = FindWindows().FirstOrDefault();
        if (active != null && best != null && best.Handle != active.Handle &&
            ((active.IsMain && !best.IsMain) || (processes != null && PreferPcWindow(best)))) {
            var current = active;
            RestoreFullscreenWindow();
            if (StopProjection() || directWindow) Restore(current, true);
            var game = Integrate(best);
            if (game != null) {
                parked = current;
                ShowWindowAsync(parked.Handle, 0);
                active = game;
            } else if (GetParent(current.Handle) != surface) {
                active = Integrate(new Candidate { Handle = current.Handle, IsMain = current.IsMain });
            }
        }

        if (active == null && best != null && !best.IsMain) active = Integrate(best);
        if (active == null && parked != null) {
            var previousWindow = parked;
            parked = null;
            Restore(previousWindow, true);
            active = Integrate(new Candidate { Handle = previousWindow.Handle, IsMain = previousWindow.IsMain });
        }
        if (active == null && best != null && best.IsMain) active = Integrate(best);

        if (active == null) {
            HideSurface();
            Publish(DateTime.UtcNow > deadline ? "waiting" : "starting");
            return;
        }
        sawGameWindow = true;
        PositionSurface();
        if (outside) return;
        Box size;
        if (GetClientRect(active.Handle, out size)) PublishSize(size);
        Publish("embedded");
    }

    // An emulator inside another window does not know when the game is in use. Without the active window, ares does not accept commands.
    private void AnnounceFocus()
    {
        if ((console != "snes" && !pauseUnfocused) || active == null || outside) return;
        bool focused = IsInUse();
        if (console != "snes") {
            // The others pause without the keyboard focus, which the buttons of EmulaGames also take. Windows has no window in front for a moment during a change.
            DateTime now = DateTime.UtcNow;
            if (openedAt == default(DateTime)) openedAt = now;
            if (focused) {
                lastFocus = now;
                pauseConfirmed = false;
            }
            else if (now - lastFocus < TimeSpan.FromMilliseconds(400)) return;
            if (!focused && !announcedFocus) {
                if (!MissedPause(now)) return;
                // Only a change of focus pauses, so the game receives it again before the next notice.
                focused = true;
            }
            PostMessage(active.Handle, focused ? WmSetFocus : WmKillFocus, IntPtr.Zero, IntPtr.Zero);
            announcedFocus = focused;
            if (!focused) lastPause = now;
            return;
        }
        // The projected window also receives the real notices, so the state is repeated while the game is in use.
        // To pause, ares also needs to know when another program was already in front.
        if (focused || announcedFocus || pauseUnfocused) PostMessage(active.Handle, WmActivate, new IntPtr(focused ? 1 : 0), IntPtr.Zero);
        announcedFocus = focused;
    }

    private bool IsInUse()
    {
        IntPtr foreground = GetForegroundWindow();
        return BelongsToProcess(foreground) || ((directWindow || IsWindowVisible(surface)) && (foreground == host || foreground == surface));
    }

    // The emulators ignore the change while they open a game.
    private bool MissedPause(DateTime now)
    {
        if (console == "ps2") {
            foreach (int seconds in new[] { 2, 6 }) {
                DateTime moment = openedAt.AddSeconds(seconds);
                if (now >= moment && lastPause < moment) return true;
            }
            return false;
        }
        // RPCS3 may take minutes to open a game, and pauses one second after the notice.
        if (pauseConfirmed || now - lastPause < TimeSpan.FromSeconds(3)) return false;
        pauseConfirmed = HasPauseMessage();
        return !pauseConfirmed;
    }

    // RPCS3 keeps drawing while paused, so neither the image nor the frame rate tells. A thread with this name shows the message of the pause.
    private bool HasPauseMessage()
    {
        try {
            using (var process = Process.GetProcessById((int)pid)) {
                foreach (ProcessThread thread in process.Threads) {
                    IntPtr handle = OpenThread(ThreadQueryLimitedInformation, false, (uint)thread.Id);
                    if (handle == IntPtr.Zero) continue;
                    IntPtr name = IntPtr.Zero;
                    try {
                        if (GetThreadDescription(handle, out name) >= 0 && Marshal.PtrToStringUni(name) == "Pause Message Thread") return true;
                    }
                    finally {
                        LocalFree(name);
                        CloseHandle(handle);
                    }
                }
            }
            return false;
        }
        // Without an answer, the game must not keep receiving the focus.
        catch (EntryPointNotFoundException) { return true; }
        catch (ArgumentException) { return true; }
        catch (InvalidOperationException) { return true; }
        catch (System.ComponentModel.Win32Exception) { return true; }
    }

    private bool PreferPcWindow(Candidate candidate)
    {
        if (parked != null) return false;
        Box client;
        return !IsWindowVisible(active.Handle) || candidate.Handle == GetForegroundWindow() ||
            (GetClientRect(active.Handle, out client) && candidate.Area >= (long)client.Width * client.Height * 2);
    }

    private void PublishSize(Box size)
    {
        if (size.Width < 1 || size.Height < 1) return;
        string measurement = "size " + size.Width + " " + size.Height;
        if (measurement == previousSize) return;
        previousSize = measurement;
        Console.WriteLine(measurement);
    }

    private void HideSurface()
    {
        if (IsWindowVisible(surface)) ShowWindowAsync(surface, 0);
    }

    private void PositionSurface()
    {
        if (directWindow) {
            PositionDirectWindow();
            return;
        }
        if (!fullscreen) RestoreFullscreenWindow();
        if (!fullscreen && thumbnail == IntPtr.Zero && GetParent(active.Handle) != surface && !Dock(active)) {
            Detach();
            return;
        }
        Box bounds;
        if (IsIconic(host) || !IsWindowVisible(host) || !GetViewportBounds(out bounds)) {
            HideSurface();
            ReleaseProjectionFocus();
            return;
        }
        if (fullscreen) {
            PrepareFullscreenWindow();
            if (thumbnail == IntPtr.Zero) {
                PositionFullscreenGame(bounds);
                return;
            }
        }
        bool resized = bounds.Width != surfaceBounds.Width || bounds.Height != surfaceBounds.Height;
        if (resized || bounds.Left != surfaceBounds.Left || bounds.Top != surfaceBounds.Top || !IsWindowVisible(surface)) {
            SetWindowPos(surface, IntPtr.Zero, bounds.Left, bounds.Top, bounds.Width, bounds.Height, NoActivate | NoZOrder | Show);
            surfaceBounds = bounds;
        }
        if (thumbnail != IntPtr.Zero) {
            if (!PositionProjection(bounds.Width, bounds.Height)) SetDisplay("native", true);
            else if (fullscreen) FocusFullscreenGame();
        } else if (dirty || resized) {
            Box borders = LostBorders(active);
            SetWindowPos(active.Handle, IntPtr.Zero, 0, 0, bounds.Width + borders.Width, bounds.Height + borders.Height, Async | NoActivate | FrameChanged | Show);
            dirty = false;
        }
    }

    private bool GetViewportBounds(out Box bounds)
    {
        if (fullscreen) {
            // The monitor rectangle is already in physical pixels and includes the taskbar area.
            var monitor = new MonitorInfo { Size = (uint)Marshal.SizeOf(typeof(MonitorInfo)) };
            bool found = GetMonitorInfo(MonitorFromWindow(host, 2), ref monitor);
            bounds = monitor.Bounds;
            return found;
        }
        bounds = new Box();
        var origin = new Point();
        if (!hasViewport || !ClientToScreen(host, ref origin)) return false;
        uint dpi = GetDpiForWindow(host);
        lastDpi = dpi == 0 ? 96u : dpi;
        bounds = new Box {
            Left = origin.X + Pixels(viewport.Left), Top = origin.Y + Pixels(viewport.Top),
            Right = origin.X + Pixels(viewport.Right), Bottom = origin.Y + Pixels(viewport.Bottom)
        };
        return true;
    }

    private int Pixels(int dip)
    {
        return (int)Math.Round(dip * lastDpi / 96.0);
    }

    private void Publish(string state)
    {
        if (previous == state) return;
        previous = state;
        Console.WriteLine(state);
    }

    private void Detach()
    {
        if (outside) return;
        IntPtr foreground = active == null ? IntPtr.Zero : active.Handle;
        RestoreFullscreenWindow();
        StopProjection();
        Restore(parked, true);
        Restore(active, true);
        detachedActive = active;
        detachedParked = parked;
        active = parked = null;
        HideSurface();
        outside = true;
        if (foreground != IntPtr.Zero) SetForegroundWindow(foreground);
        Publish("external");
    }

    private void RequestClose()
    {
        // A modal confirmation owns the input queue until it is dismissed.
        var windows = FindWindows();
        IntPtr main = active != null && active.IsMain ? active.Handle :
            parked != null ? parked.Handle :
            windows.Where(window => window.IsMain).Select(window => window.Handle).FirstOrDefault();
        IntPtr target = main != IntPtr.Zero ? main :
            active != null ? active.Handle : windows.Select(window => window.Handle).FirstOrDefault();
        if (target == IntPtr.Zero && detachedParked != null && BelongsToProcess(detachedParked.Handle)) target = detachedParked.Handle;
        if (target == IntPtr.Zero && detachedActive != null && BelongsToProcess(detachedActive.Handle)) target = detachedActive.Handle;
        if (target == IntPtr.Zero) Publish("no-window");
        else {
            // Restore the original position before the game creates a confirmation dialog.
            if (thumbnail != IntPtr.Zero) Detach();
            if (!PostMessage(target, WmClose, IntPtr.Zero, IntPtr.Zero)) Publish("no-window");
        }
    }

    private void SetDisplay(string mode, bool fallback)
    {
        if (mode == display && !fallback) return;
        if (thumbnail != IntPtr.Zero && mode != "native") {
            display = mode;
            dirty = true;
            return;
        }
        RestoreFullscreenWindow();
        bool wasProjected = StopProjection();
        if (active != null && (wasProjected || mode != "native")) Restore(active, true);
        display = mode;
        dirty = true;
        if (active != null && display != "native" && !StartProjection(active)) {
            display = "native";
            fallback = true;
        }
        if (fallback) Console.WriteLine("native-fallback");
        if (active != null && !fullscreen && display == "native" && GetParent(active.Handle) != surface && !Dock(active)) Detach();
    }

    private void Handle(string line)
    {
        var parts = line.Split(' ');
        switch (parts[0]) {
            case "viewport":
                bool wasFullscreen = fullscreen;
                fullscreen = parts.Length == 2 && parts[1] == "fullscreen";
                if (directWindow && fullscreen && !wasFullscreen) RequestDirectFocus();
                hasViewport = parts.Length == 5;
                if (hasViewport) {
                    viewport.Left = int.Parse(parts[1], CultureInfo.InvariantCulture);
                    viewport.Top = int.Parse(parts[2], CultureInfo.InvariantCulture);
                    viewport.Right = viewport.Left + int.Parse(parts[3], CultureInfo.InvariantCulture);
                    viewport.Bottom = viewport.Top + int.Parse(parts[4], CultureInfo.InvariantCulture);
                }
                dirty = true;
                break;
            case "raise":
                if (directWindow && !fullscreen) raiseDirectWindow = true;
                break;
            case "close": RequestClose(); break;
            case "press":
                if (active != null && !outside && IsInUse()) PressFunctionKey(int.Parse(parts[1], CultureInfo.InvariantCulture));
                break;
            case "ask-close":
                if (active != null && !outside && IsInUse()) Console.WriteLine("close-request");
                break;
            case "detach": Detach(); break;
            case "attach":
                if (!outside) break;
                active = detachedActive != null && BelongsToProcess(detachedActive.Handle)
                    ? Integrate(new Candidate { Handle = detachedActive.Handle, IsMain = detachedActive.IsMain }) : null;
                parked = active != null && detachedParked != null && BelongsToProcess(detachedParked.Handle)
                    ? detachedParked : null;
                if (parked != null) ShowWindowAsync(parked.Handle, 0);
                detachedActive = detachedParked = null;
                dirty = true;
                outside = false;
                deadline = DateTime.UtcNow.AddSeconds(18);
                break;
            case "display":
                if (!directWindow && parts.Length == 2 && (parts[1] == "native" || parts[1] == "fit" || parts[1] == "stretch")) {
                    SetDisplay(parts[1], false);
                }
                break;
            case "exit": quitting = true; break;
        }
    }

    private void Run()
    {
        // A separate owned surface keeps Qt widgets above the page of the application.
        surface = CreateSurface();
        var input = new Thread(delegate() {
            string line;
            while ((line = Console.ReadLine()) != null) commands.Enqueue(line);
            commands.Enqueue("exit");
        });
        input.IsBackground = true;
        input.Start();

        try {
            while (!quitting && IsWindow(host)) {
                Message message;
                while (PeekMessage(out message, IntPtr.Zero, 0, 0, 1)) {
                    TranslateMessage(ref message);
                    DispatchMessage(ref message);
                }
                string line;
                while (commands.TryDequeue(out line)) Handle(line);
                if (quitting) break;
                Sync();
                AnnounceFocus();
                UpdateFullscreenHotkey();
                Thread.Sleep(55);
            }
        }
        finally {
            if (fullscreenHotkey) UnregisterHotKey(surface, FullscreenHotkeyId);
            RestoreFullscreenWindow();
            StopProjection();
            Restore(parked, true);
            Restore(active, true);
            DestroyWindow(surface);
            if (processes != null) processes.Dispose();
        }
    }

    public static int Main(string[] args)
    {
        if (args.Length != 6) return 2;
        try {
            SetThreadDpiAwarenessContext(new IntPtr(-4));
            var bridge = new WindowBridge(
                uint.Parse(args[0], CultureInfo.InvariantCulture),
                new IntPtr(Int64.Parse(args[1], CultureInfo.InvariantCulture)),
                args[2], args[3] != "menu", args[4], args[5] == "pause");
            bridge.Run();
            return 0;
        }
        catch (Exception error) {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }
}
