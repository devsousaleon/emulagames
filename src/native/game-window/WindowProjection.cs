using System;
using System.Runtime.InteropServices;

internal sealed partial class WindowBridge
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ThumbnailProperties
    {
        public uint Flags;
        public Box Destination, Source;
        public byte Opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool Visible, ClientOnly;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Style;
        public WindowProcedure Procedure;
        public int ClassExtra, WindowExtra;
        public IntPtr Instance, Icon, Cursor, Background;
        public string Menu, Name;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint Size;
        public Box Bounds, WorkArea;
        public uint Flags;
    }

    private delegate IntPtr WindowProcedure(IntPtr hwnd, uint message, IntPtr w, IntPtr l);
    [DllImport("dwmapi.dll")] private static extern int DwmRegisterThumbnail(IntPtr destination, IntPtr source, out IntPtr thumbnail);
    [DllImport("dwmapi.dll")] private static extern int DwmUpdateThumbnailProperties(IntPtr thumbnail, ref ThumbnailProperties properties);
    [DllImport("dwmapi.dll")] private static extern int DwmUnregisterThumbnail(IntPtr thumbnail);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint source, uint target, bool attach);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr hwnd, ref Point point);
    [DllImport("user32.dll")] private static extern IntPtr ChildWindowFromPointEx(IntPtr hwnd, Point point, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClass(ref WindowClass windowClass);
    [DllImport("user32.dll", EntryPoint = "DefWindowProcW")] private static extern IntPtr DefWindowProc(IntPtr hwnd, uint message, IntPtr w, IntPtr l);
    [DllImport("user32.dll", EntryPoint = "LoadCursorW")] private static extern IntPtr LoadCursor(IntPtr instance, IntPtr id);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string module);
    [DllImport("gdi32.dll")] private static extern IntPtr GetStockObject(int index);

    private IntPtr thumbnail;
    private Box projectedArea, sourceArea;
    private WindowProcedure surfaceProcedure;
    private DockedWindow fullscreenWindow;
    private Box fullscreenBounds;
    private DateTime nextFocusAttempt;
    private DateTime directFocusUntil;
    private bool directHasLayout, raiseDirectWindow;
    private const int FullscreenHotkeyId = 1;
    private const int NoActivateWindow = 0x08000000, WindowEdges = 0x00020300;
    private const uint WmHotkey = 0x0312, NoRepeat = 0x4000, F11 = 0x7A;
    private bool fullscreenHotkey;

    private IntPtr CreateSurface()
    {
        surfaceProcedure = SurfaceMessage;
        var windowClass = new WindowClass {
            Name = "EmulaGamesGameSurface", Procedure = surfaceProcedure, Instance = GetModuleHandle(null),
            Cursor = LoadCursor(IntPtr.Zero, new IntPtr(32512)), Background = GetStockObject(4)
        };
        if (RegisterClass(ref windowClass) == 0) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        IntPtr hwnd = CreateWindowEx(ToolWindow, windowClass.Name, "", Popup | ClipChildren,
            0, 0, 0, 0, host, IntPtr.Zero, windowClass.Instance, IntPtr.Zero);
        if (hwnd == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        return hwnd;
    }

    private bool StartProjection(DockedWindow window)
    {
        if (IsIconic(window.Handle) || (GetStyle(window.Handle, StyleIndex) & Maximized) != 0) {
            ShowWindowAsync(window.Handle, 9);
        }
        IntPtr picture;
        if (DwmRegisterThumbnail(surface, window.Handle, out picture) != 0) return false;
        thumbnail = picture;
        SetStyle(surface, ExtendedStyleIndex, GetStyle(surface, ExtendedStyleIndex) | NoActivateWindow);
        dirty = true;
        return true;
    }

    private bool StopProjection()
    {
        if (thumbnail == IntPtr.Zero) return false;
        DwmUnregisterThumbnail(thumbnail);
        thumbnail = IntPtr.Zero;
        SetStyle(surface, ExtendedStyleIndex, GetStyle(surface, ExtendedStyleIndex) & ~NoActivateWindow);
        projectedArea = new Box();
        sourceArea = new Box();
        return true;
    }

    private void PrepareFullscreenWindow()
    {
        if (fullscreenWindow == active) return;
        fullscreenWindow = active;
        IntPtr source = active.Handle;
        if (thumbnail == IntPtr.Zero) {
            // Foreground game input must belong to the game's own top-level window.
            Restore(active, true);
            SetStyle(source, StyleIndex, (active.Style & ~(Child | Caption | Frame | SystemMenu | MinMax | Minimized | Maximized)) | Popup);
            SetStyle(source, ExtendedStyleIndex, active.ExtendedStyle & ~(AppWindow | WindowEdges));
            HideSurface();
        } else {
            // Keep the projected image above its source without activating the projection window.
            SetOwner(surface, source);
        }
        SetOwner(source, host);
        nextFocusAttempt = DateTime.MinValue;
        dirty = true;
    }

    private void PrepareDirectWindow(DockedWindow window)
    {
        // Keep the game's original top-level window and input queue throughout the session.
        if (IsIconic(window.Handle) || (window.Style & Maximized) != 0) ShowWindowAsync(window.Handle, 9);
        SetStyle(window.Handle, StyleIndex, (window.Style & ~(Caption | Frame | SystemMenu | MinMax | Minimized | Maximized)) | Popup);
        SetStyle(window.Handle, ExtendedStyleIndex, window.ExtendedStyle & ~WindowEdges);
        directHasLayout = false;
        raiseDirectWindow = true;
        RequestDirectFocus();
        dirty = true;
    }

    private void RequestDirectFocus()
    {
        nextFocusAttempt = DateTime.MinValue;
        directFocusUntil = DateTime.UtcNow.AddSeconds(1);
    }

    private void PositionDirectWindow()
    {
        IntPtr game = active.Handle;
        Box bounds;
        if (IsIconic(host) || !IsWindowVisible(host) || !GetViewportBounds(out bounds)) {
            if (directHasLayout && IsWindowVisible(game)) {
                if (GetForegroundWindow() == game && !IsIconic(host)) SetForegroundWindow(host);
                ShowWindowAsync(game, 0);
            }
            return;
        }

        IntPtr foreground = GetForegroundWindow();
        bool raise = raiseDirectWindow && foreground == host;
        raiseDirectWindow = false;
        Box actual;
        bool sizeChanged = fullscreen && GetWindowRect(game, out actual) && DifferentBounds(bounds, actual);
        if (raise || dirty || !IsWindowVisible(game) || DifferentBounds(bounds, fullscreenBounds) || sizeChanged) {
            uint flags = Async | NoActivate | FrameChanged | Show;
            if (!raise) flags |= NoZOrder;
            SetWindowPos(game, IntPtr.Zero, bounds.Left, bounds.Top, bounds.Width, bounds.Height, flags);
            fullscreenBounds = bounds;
            directHasLayout = true;
            dirty = false;
        }
        if (DateTime.UtcNow < directFocusUntil) FocusFullscreenGame();
    }

    private static bool DifferentBounds(Box first, Box second)
    {
        return first.Left != second.Left || first.Top != second.Top ||
            first.Right != second.Right || first.Bottom != second.Bottom;
    }

    private void RestoreFullscreenWindow()
    {
        if (fullscreenWindow == null) return;
        SetOwner(surface, host);
        if (console == "snes") SetWindowRgn(fullscreenWindow.Handle, IntPtr.Zero, true);
        Restore(fullscreenWindow, true);
        fullscreenWindow = null;
        dirty = true;
    }

    [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr hwnd, IntPtr region, bool redraw);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);

    private static bool ClipWindow(IntPtr hwnd, int width, int height)
    {
        IntPtr region = CreateRectRgn(0, 0, width, height);
        if (region == IntPtr.Zero) return false;
        // Windows owns the region after it accepts it.
        if (SetWindowRgn(hwnd, region, true) != 0) return true;
        DeleteObject(region);
        return false;
    }

    private void PositionFullscreenGame(Box bounds)
    {
        if (dirty || DifferentBounds(bounds, fullscreenBounds)) {
            Box borders = LostBorders(active);
            // The extra size must not appear on the next monitor.
            if (borders.Width > 0 && !ClipWindow(active.Handle, bounds.Width, bounds.Height)) borders = new Box();
            SetWindowPos(active.Handle, IntPtr.Zero, bounds.Left, bounds.Top, bounds.Width + borders.Width, bounds.Height + borders.Height,
                Async | NoActivate | FrameChanged | NoZOrder | Show);
            fullscreenBounds = bounds;
            dirty = false;
        }
        FocusFullscreenGame();
    }

    private void FocusFullscreenGame()
    {
        IntPtr foreground = GetForegroundWindow();
        if (foreground != host && foreground != surface) return;
        DateTime now = DateTime.UtcNow;
        if (now < nextFocusAttempt) return;
        nextFocusAttempt = now.AddMilliseconds(350);
        ActivateGame(foreground);
    }

    private void ActivateGame(IntPtr foreground)
    {
        IntPtr source = active.Handle;
        if (foreground == source || SetForegroundWindow(source)) return;
        if (foreground != host && foreground != surface) return;
        uint ignored;
        uint foregroundThread = GetWindowThreadProcessId(foreground, out ignored);
        uint thread = GetCurrentThreadId();
        if (foregroundThread == 0 || foregroundThread == thread || !AttachThreadInput(thread, foregroundThread, true)) return;
        try { SetForegroundWindow(source); }
        finally { AttachThreadInput(thread, foregroundThread, false); }
    }

    private bool PositionProjection(int width, int height)
    {
        IntPtr source = active.Handle;
        Box client;
        if (IsIconic(source) || !GetClientRect(source, out client) || client.Width < 1 || client.Height < 1) return true;

        // Leave an edge of the client area on the desktop so the source can keep painting.
        Box current;
        var clientOrigin = new Point();
        if (GetWindowRect(source, out current) && ClientToScreen(source, ref clientOrigin)) {
            var monitor = new MonitorInfo { Size = (uint)Marshal.SizeOf(typeof(MonitorInfo)) };
            int x = GetMonitorInfo(MonitorFromWindow(host, 2), ref monitor) ? monitor.Bounds.Left : GetSystemMetrics(76);
            int y = GetSystemMetrics(77) + GetSystemMetrics(79) - 16 - (clientOrigin.Y - current.Top);
            if (current.Left != x || current.Top != y) {
                SetWindowPos(source, IntPtr.Zero, x, y, 0, 0, Async | NoActivate | NoSize | NoZOrder);
            }
        }

        var target = new Box { Right = width, Bottom = height };
        if (display == "fit" && !fullscreen) {
            double scale = Math.Min(width / (double)client.Width, height / (double)client.Height);
            int scaledWidth = Math.Max(1, (int)Math.Round(client.Width * scale));
            int scaledHeight = Math.Max(1, (int)Math.Round(client.Height * scale));
            target.Left = (width - scaledWidth) / 2;
            target.Top = (height - scaledHeight) / 2;
            target.Right = target.Left + scaledWidth;
            target.Bottom = target.Top + scaledHeight;
        }
        if (!dirty && sourceArea.Width == client.Width && sourceArea.Height == client.Height &&
            projectedArea.Left == target.Left && projectedArea.Top == target.Top &&
            projectedArea.Right == target.Right && projectedArea.Bottom == target.Bottom) return true;

        var properties = new ThumbnailProperties {
            Flags = 0x1 | 0x8 | 0x10,
            Destination = target, Visible = true, ClientOnly = true
        };
        if (DwmUpdateThumbnailProperties(thumbnail, ref properties) != 0) return false;
        projectedArea = target;
        sourceArea = client;
        dirty = false;
        return true;
    }

    private void ReleaseProjectionFocus()
    {
        if (thumbnail != IntPtr.Zero && active != null && GetForegroundWindow() == active.Handle && !IsIconic(host)) {
            SetForegroundWindow(host);
        }
    }

    private static IntPtr PackPoint(Point point)
    {
        return new IntPtr(unchecked((int)((uint)(ushort)point.X | ((uint)(ushort)point.Y << 16))));
    }

    private static Point UnpackPoint(IntPtr packed)
    {
        long bits = packed.ToInt64();
        return new Point { X = unchecked((short)bits), Y = unchecked((short)(bits >> 16)) };
    }

    private IntPtr SurfaceMessage(IntPtr hwnd, uint message, IntPtr w, IntPtr l)
    {
        if (message == WmHotkey && w.ToInt64() == FullscreenHotkeyId) {
            if (fullscreenHotkey) Console.WriteLine("leave-fullscreen");
            return IntPtr.Zero;
        }
        if (thumbnail != IntPtr.Zero && active != null && message >= 0x0200 && message <= 0x020E &&
            ForwardPointer(message, w, l)) return IntPtr.Zero;
        return DefWindowProc(hwnd, message, w, l);
    }

    private void UpdateFullscreenHotkey()
    {
        bool shouldRegister = false;
        if ((fullscreenWindow != null || (directWindow && fullscreen && active != null)) &&
            !outside && IsWindowVisible(host) && !IsIconic(host)) {
            IntPtr foreground = GetForegroundWindow();
            shouldRegister = foreground == host || foreground == surface || BelongsToProcess(foreground);
        }
        if (shouldRegister == fullscreenHotkey) return;
        if (shouldRegister) fullscreenHotkey = RegisterHotKey(surface, FullscreenHotkeyId, NoRepeat, F11);
        else {
            UnregisterHotKey(surface, FullscreenHotkeyId);
            fullscreenHotkey = false;
        }
    }

    private bool ForwardPointer(uint message, IntPtr w, IntPtr l)
    {
        var point = UnpackPoint(l);
        bool wheel = message == 0x020A || message == 0x020E;
        if (wheel && !ScreenToClient(surface, ref point)) return false;
        Box area = projectedArea;
        if (point.X < area.Left || point.X >= area.Right || point.Y < area.Top || point.Y >= area.Bottom) return false;
        point.X = (int)((long)(point.X - area.Left) * sourceArea.Width / area.Width);
        point.Y = (int)((long)(point.Y - area.Top) * sourceArea.Height / area.Height);
        IntPtr target = active.Handle;
        if (message == 0x0201 || message == 0x0204 || message == 0x0207 || message == 0x020B) {
            ActivateGame(GetForegroundWindow());
        }
        while (true) {
            IntPtr child = ChildWindowFromPointEx(target, point, 7);
            if (child == target || child == IntPtr.Zero) break;
            if (!ClientToScreen(target, ref point) || !ScreenToClient(child, ref point)) return false;
            target = child;
        }
        if (wheel && !ClientToScreen(target, ref point)) return false;
        return PostMessage(target, message, w, PackPoint(point));
    }
}
