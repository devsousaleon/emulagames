using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;
using EmulaGames.Application;
using EmulaGames.Domain;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace EmulaGames.Presentation;

internal sealed class MainWindow : Form, IDesktopWindow
{
    // The preferences kept by the page belong to this address, so changing it would discard them.
    private const string Host = "emulagames.example", Page = "https://" + Host + "/index.html";
    private const float BaseDpi = 96;
    private static readonly Color Background = Color.FromArgb(17, 19, 28);
    private static readonly Size InitialSize = new(1350, 900), SmallestSize = new(860, 670);
    private static readonly JsonSerializerOptions Format = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly WebView2 web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Background };
    private FormWindowState lastState = FormWindowState.Normal, stateBeforeMinimize = FormWindowState.Normal;
    private Rectangle windowedBounds;
    private bool windowedMaximized, changingMode, loaded;

    public event Action? GotFocusAgain, WasMinimized, WasRestored, ModeChanged, FullscreenKeyPressed;

    public MainWindow()
    {
        Text = "EmulaGames";
        BackColor = Background;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        using (var icon = typeof(MainWindow).Assembly.GetManifestResourceStream("EmulaGames.Icon")) Icon = new(icon);
        Controls.Add(web);
        // The page never handles this key, which the browser reports to the window instead.
        web.KeyDown += (_, key) => { if (key.KeyCode == Keys.F11) FullscreenKeyPressed?.Invoke(); };

        // The scale of the monitor is only known after the window exists.
        _ = Handle;
        var area = Screen.FromHandle(Handle).WorkingArea;
        MinimumSize = Scaled(SmallestSize, area.Size);
        Size = Scaled(InitialSize, area.Size);
        Location = new(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
    }

    private float DpiScale => DeviceDpi / BaseDpi;

    private Size Scaled(Size size, Size limit) =>
        new(Math.Min((int)(size.Width * DpiScale), limit.Width), Math.Min((int)(size.Height * DpiScale), limit.Height));

    public bool IsMinimized => WindowState == FormWindowState.Minimized;
    public bool IsMaximized => WindowState == FormWindowState.Maximized;
    public bool IsFullscreen { get; private set; }
    public bool IsVisible => Visible;
    public (double Width, double Height) ContentSize => (ClientSize.Width / DpiScale, ClientSize.Height / DpiScale);

    public void Minimize() => WindowState = FormWindowState.Minimized;
    public void Maximize() => WindowState = FormWindowState.Maximized;
    public void Unmaximize() => WindowState = FormWindowState.Normal;

    void ISessionWindow.Focus()
    {
        Activate();
        // Windows may refuse to bring the window to the front, and a page with focus would answer to the controller in the background.
        if (GetForegroundWindow() == Handle) web.Focus();
    }

    public void ShowAgain()
    {
        if (!Visible) return;
        if (IsMinimized) WindowState = stateBeforeMinimize;
        ((ISessionWindow)this).Focus();
    }

    public void SetFullscreen(bool fullscreen)
    {
        if (IsFullscreen == fullscreen) return;
        changingMode = true;
        try
        {
            IsFullscreen = fullscreen;
            if (fullscreen)
            {
                windowedMaximized = IsMaximized;
                if (windowedMaximized) WindowState = FormWindowState.Normal;
                windowedBounds = Bounds;
                FormBorderStyle = FormBorderStyle.None;
                Bounds = Screen.FromHandle(Handle).Bounds;
            }
            else
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                Bounds = windowedBounds;
                if (windowedMaximized && !IsMinimized) WindowState = FormWindowState.Maximized;
            }
            lastState = WindowState;
        }
        finally { changingMode = false; }
        ModeChanged?.Invoke();
    }

    protected override void OnResize(EventArgs args)
    {
        base.OnResize(args);
        if (changingMode || WindowState == lastState) return;
        var previous = lastState;
        lastState = WindowState;
        if (IsMinimized)
        {
            stateBeforeMinimize = previous;
            WasMinimized?.Invoke();
        }
        else if (previous == FormWindowState.Minimized) WasRestored?.Invoke();
        else ModeChanged?.Invoke();
    }

    protected override void OnActivated(EventArgs args)
    {
        base.OnActivated(args);
        web.Focus();
        GotFocusAgain?.Invoke();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs args)
    {
        base.OnDpiChanged(args);
        MinimumSize = Scaled(SmallestSize, Screen.FromHandle(Handle).WorkingArea.Size);
        if (IsFullscreen) Bounds = Screen.FromHandle(Handle).Bounds;
    }

    protected override void OnHandleCreated(EventArgs args)
    {
        base.OnHandleCreated(args);
        const int immersiveDarkMode = 20;
        var dark = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0 ? 1 : 0;
        // Windows versions without a dark title bar refuse this attribute, and the light one stays.
        _ = DwmSetWindowAttribute(Handle, immersiveDarkMode, ref dark, sizeof(int));
    }

    // Without the game in front, the image would show another program.
    public Bitmap? CaptureGame(Viewport? viewport)
    {
        const uint rootOwner = 3;
        if (GetAncestor(GetForegroundWindow(), rootOwner) != Handle || IsMinimized) return null;
        Rectangle area;
        if (IsFullscreen) area = Bounds;
        else if (viewport is var (x, y, width, height))
            area = new(PointToScreen(new((int)(x * DpiScale), (int)(y * DpiScale))), new((int)(width * DpiScale), (int)(height * DpiScale)));
        else return null;
        if (area.Width < 1 || area.Height < 1) return null;
        var image = new Bitmap(area.Width, area.Height);
        try
        {
            using var graphics = Graphics.FromImage(image);
            graphics.CopyFromScreen(area.Location, Point.Empty, area.Size);
            return image;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            image.Dispose();
            return null;
        }
    }

    public string? PickFile(string title, string? initial, string description, IReadOnlyList<string> extensions)
    {
        var patterns = string.Join(";", extensions.Select(extension => "*." + extension));
        using var dialog = new OpenFileDialog { Title = title, Filter = description + "|" + patterns, RestoreDirectory = true };
        if (Directory.Exists(initial)) dialog.InitialDirectory = initial;
        else if (File.Exists(initial))
        {
            dialog.InitialDirectory = Path.GetDirectoryName(initial);
            dialog.FileName = Path.GetFileName(initial);
        }
        return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
    }

    public string? PickFolder(string title, string? initial) => FolderDialog.Show(Handle, title, initial);

    public async Task LoadPage(string profile, string files, Func<string, JsonElement, Task<object?>> invoke)
    {
        await web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, profile));
        var browser = web.CoreWebView2;
        var settings = browser.Settings;
        settings.AreBrowserAcceleratorKeysEnabled = settings.AreDefaultContextMenusEnabled = settings.AreDefaultScriptDialogsEnabled = false;
        settings.AreDevToolsEnabled = Debugger.IsAttached;
        settings.IsZoomControlEnabled = settings.IsPinchZoomEnabled = settings.IsSwipeNavigationEnabled = settings.IsStatusBarEnabled = false;
        settings.IsGeneralAutofillEnabled = settings.IsPasswordAutosaveEnabled = settings.IsReputationCheckingRequired = false;

        browser.SetVirtualHostNameToFolderMapping(Host, files, CoreWebView2HostResourceAccessKind.Deny);
        browser.NavigationStarting += (_, navigation) => navigation.Cancel = navigation.Uri != Page;
        browser.NewWindowRequested += (_, request) => request.Handled = true;
        browser.ProcessFailed += (_, failure) => BeginInvoke(() => Recover(failure.ProcessFailedKind));
        browser.WebMessageReceived += (_, message) =>
        {
            if (message.Source == Page) Answer(message.WebMessageAsJson, invoke);
        };

        var finished = new TaskCompletionSource<bool>();
        browser.NavigationCompleted += (_, navigation) => finished.TrySetResult(navigation.IsSuccess);
        browser.Navigate(Page);
        if (!await finished.Task) throw new InvalidOperationException("Não foi possível carregar a interface do EmulaGames.");
        loaded = true;
    }

    private async void Answer(string json, Func<string, JsonElement, Task<object?>> invoke)
    {
        // Dialogs run their own message loop, which WebView2 does not support inside its events.
        await Task.Yield();
        int? id = null;
        try
        {
            using var message = JsonDocument.Parse(json);
            var request = message.RootElement.Clone();
            if (request.TryGetProperty("id", out var number)) id = number.GetInt32();
            var data = await invoke(request.GetProperty("method").GetString()!, request.GetProperty("args"));
            if (id is not null) Send(new { id, data });
        }
        catch (Exception error)
        {
            if (id is not null) Send(new { id, error = error.Message });
        }
    }

    public void Publish(string name, object data)
    {
        if (loaded) Send(new { name, data });
    }

    private void Send(object message)
    {
        if (!IsDisposed && web.CoreWebView2 is { } browser) browser.PostWebMessageAsJson(JsonSerializer.Serialize(message, Format));
    }

    private void Recover(CoreWebView2ProcessFailedKind kind)
    {
        if (IsDisposed) return;
        if (kind == CoreWebView2ProcessFailedKind.RenderProcessExited) web.CoreWebView2.Reload();
        else if (kind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
        {
            MessageBox.Show(this, "A interface parou de funcionar. Abra o EmulaGames novamente.", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr window, uint kind);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
