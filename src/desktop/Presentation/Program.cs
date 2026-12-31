using System.Diagnostics;
using System.Windows.Forms;
using EmulaGames.Application;
using EmulaGames.Domain;
using EmulaGames.Infrastructure;
using EmulaGames.Infrastructure.Consoles;
using EmulaGames.Infrastructure.Updates;
using EmulaGames.Infrastructure.Windows;
using Microsoft.Web.WebView2.Core;
using FormsApplication = System.Windows.Forms.Application;

namespace EmulaGames.Presentation;

internal static class Program
{
    private const string Name = "EmulaGames";

    [STAThread]
    private static int Main(string[] arguments)
    {
        // The installer asks this before it replaces the current version.
        if (arguments.Length == 1 && arguments[0] == "--check") return Check();
        FormsApplication.EnableVisualStyles();
        var profile = ProfileDirectory();
        using var instance = new SingleInstance(profile);
        if (!instance.IsFirst)
        {
            instance.OpenFirst();
            return 0;
        }

        var context = new WindowsFormsSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(context);
        FormsApplication.ThreadException += (_, failure) => ShowError(failure.Exception.Message);
        using var window = new MainWindow();
        var exitCode = 0;
        window.FormClosed += (_, _) => FormsApplication.ExitThread();
        context.Post(async _ =>
        {
            try { await Start(window, profile, instance, context); }
            catch (Exception error)
            {
                // Closing the window during the startup also interrupts it.
                if (window.IsDisposed) return;
                if (error is WebView2RuntimeNotFoundException) OfferRuntime();
                else ShowError(error.Message);
                exitCode = 1;
                FormsApplication.ExitThread();
            }
        }, null);
        FormsApplication.Run();
        InstallUpdate();
        return exitCode;
    }

    private static InstalledUpdates? installedUpdates;
    private static bool windowsIsClosing;

    private static void InstallUpdate()
    {
        // Windows would interrupt the change halfway. The update waits for the next time.
        if (windowsIsClosing || installedUpdates?.Command(Process.GetCurrentProcess().Id) is not { } command) return;
        try { using (Process.Start(command)) { } }
        catch (System.ComponentModel.Win32Exception) { /* The current version continues. */ }
    }

    // Everything that the application needs to open has to be in its folder.
    private static int Check()
    {
        try
        {
            var folder = AppContext.BaseDirectory;
            foreach (var reference in typeof(Program).Assembly.GetReferencedAssemblies()) System.Reflection.Assembly.Load(reference);
            return new[] { "window-bridge.exe", "WebView2Loader.dll", @"ui\index.html", @"ui\app.js" }.All(file => File.Exists(Path.Combine(folder, file))) ? 0 : 1;
        }
        catch (Exception error) when (error is BadImageFormatException || Files.IsAccessError(error)) { return 1; }
    }

    // Windows 11 always includes the runtime, but some Windows 10 installations do not.
    private static void OfferRuntime()
    {
        const string page = "https://developer.microsoft.com/pt-br/microsoft-edge/webview2/consumer/";
        var answer = MessageBox.Show(
            "O EmulaGames precisa do Microsoft Edge WebView2, que não está instalado neste computador.\n\nDeseja abrir a página de download da Microsoft?",
            Name, MessageBoxButtons.YesNo, MessageBoxIcon.Information);
        if (answer == DialogResult.Yes) new WindowsShell().OpenPage(page);
    }

    private static void ShowError(string message) => MessageBox.Show(message, Name, MessageBoxButtons.OK, MessageBoxIcon.Error);

    private static string? AbsolutePath(string variable) =>
        Environment.GetEnvironmentVariable(variable) is { } path && Paths.IsAbsolute(path) ? path : null;

    private static string ProfileDirectory()
    {
        var data = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var legacy = Path.Combine(data, "Estação Play");
        return AbsolutePath("ARCADE_DATA_DIR") ?? (Directory.Exists(legacy) ? legacy : Path.Combine(data, Name));
    }

    private static async Task Start(MainWindow window, string profile, SingleInstance instance, SynchronizationContext context)
    {
        var portableProgress = AbsolutePath("EMULAGAMES_STARTUP_PROGRESS");
        var progress = new StartupProgress(45, "Preparando a interface");
        var progressWrites = Task.CompletedTask;

        void Report(int percent, string label)
        {
            progress = new(percent, label);
            window.Publish("startup", progress);
            if (portableProgress is null) return;
            // The portable launcher reads this file to update its own window.
            progressWrites = progressWrites.ContinueWith(_ =>
            {
                try { File.WriteAllText(portableProgress, percent + "\n" + label, Files.Utf8); }
                catch (Exception error) when (Files.IsAccessError(error)) { }
            }, TaskScheduler.Default);
        }

        var store = new SettingsStore(Path.Combine(profile, "settings.json"),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        var (settings, notice) = store.Load();
        var accessToken = new AccessToken(Path.Combine(profile, "github-access.bin"));
        // Only an installation and the portable launcher can replace the program, so other runs do not look for updates.
        var installation = AppInstallation.Find(AppContext.BaseDirectory);
        installedUpdates = installation is null ? null : new(new(), () => accessToken.Value, profile, installation);
        var portableUpdates = installation is null && AbsolutePath("EMULAGAMES_UPDATE_REQUEST") is { } request
            ? new PortableUpdates(new(), () => accessToken.Value, profile, request) : null;
        ReleaseUpdates? updateAdapters = installedUpdates is null ? portableUpdates : installedUpdates;
        // The portable launcher tells where the bundled emulators are. Other runs may point to a generated executable.
        var package = installation?.Setup ?? AbsolutePath("EMULAGAMES_PACKAGE");
        var emulators = await Task.Run(() => new[] { (Console: Platforms.Ps2, Name: "pcsx2"), (Console: Platforms.Snes, Name: "ares"), (Console: Platforms.Ps3, Name: "rpcs3") }
            .Select(item => (item.Console, Emulator: BundledEmulator.Find(package, item.Name)))
            .Where(item => item.Emulator is not null).ToDictionary(item => item.Console, item => item.Emulator!));
        var bundled = emulators.ToDictionary(item => item.Key, item => item.Value.Version);
        var state = new AppState
        {
            Settings = settings, Bundled = bundled, Notice = notice, Version = FormsApplication.ProductVersion, Portable = portableUpdates is not null,
            Update = new(updateAdapters is null ? "unsupported" : "idle"),
        };
        Report(64, "Configurações carregadas");

        DesktopActions? actions = null;
        void Publish() => window.Publish("snapshot", actions!.Snapshot());
        var library = new GameLibrary(state, value => Task.Run(() => store.Save(value)), new LibrarySources(bundled, profile), Publish);
        var runtime = new WindowsGameRuntime(Path.Combine(AppContext.BaseDirectory, "window-bridge.exe"), () => window.Handle, context);
        GameSessions sessions = null!;
        var states = new SaveStates(profile, () => window.CaptureGame(sessions.GameArea));
        sessions = new(state, window, runtime, library.SaveSettings, Publish, states: states);
        var updates = new AppUpdates(state, updateAdapters, () => sessions.Active, window.Close, Publish);
        actions = new(state, profile, library, sessions, updates, accessToken, window, new WindowsShell(), () => progress, Publish, states, emulators,
            portableUpdates is null ? null : portableUpdates.RequestSetup);

        window.GotFocusAgain += sessions.OnFocus;
        window.WasMinimized += sessions.OnMinimize;
        window.WasRestored += sessions.OnRestore;
        window.ModeChanged += sessions.OnWindowModeChanged;
        window.FullscreenKeyPressed += () => { if (state.Session is { Fullscreen: true }) sessions.LeaveFullscreen(); };
        window.FormClosed += (_, closed) =>
        {
            windowsIsClosing = closed.CloseReason == CloseReason.WindowsShutDown;
            updates.Stop();
        };
        ConfirmClose(window, state, sessions);
        instance.OnOpened(() => context.Post(_ => window.ShowAgain(), null));

        void Reveal()
        {
            if (state.Settings.StartMode == StartModes.Tv) window.SetFullscreen(true);
            window.Show();
            window.ShowAgain();
        }

        await window.LoadPage(Path.Combine(profile, "webview"), Path.Combine(AppContext.BaseDirectory, "ui"), actions.Invoke);
        Report(82, "Localizando jogos e emuladores");
        if (portableProgress is null) Reveal();
        await library.Refresh();
        Report(100, "EmulaGames pronto");
        if (portableProgress is not null) Reveal();
        updates.Start();
    }

    private static void ConfirmClose(MainWindow window, AppState state, GameSessions sessions)
    {
        var (allowed, asking) = (false, false);
        window.FormClosing += async (_, closing) =>
        {
            if (allowed || state.Session is null || closing.CloseReason == CloseReason.WindowsShutDown) return;
            closing.Cancel = true;
            if (asking) return;
            asking = true;
            try
            {
                // The answer comes after this event has already canceled the closing.
                await Task.Yield();
                var answer = MessageBox.Show(window,
                    "Existe uma sessão em andamento.\n\nDeseja fechar o EmulaGames e continuar o jogo na janela original?",
                    Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.Yes) return;
                await sessions.ReleaseForExit();
                allowed = true;
                window.Close();
            }
            finally { asking = false; }
        };
    }
}
