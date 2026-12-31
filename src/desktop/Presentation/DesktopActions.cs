using System.Text.Json;
using EmulaGames.Application;
using EmulaGames.Domain;
using EmulaGames.Infrastructure;
using EmulaGames.Infrastructure.Consoles;
using EmulaGames.Infrastructure.Pc;
using EmulaGames.Infrastructure.Updates;

namespace EmulaGames.Presentation;

internal interface IDesktopWindow : ISessionWindow
{
    bool IsVisible { get; }
    // Measured in the units of the page, which ignore the scale of the monitor.
    (double Width, double Height) ContentSize { get; }
    void Close();
    string? PickFile(string title, string? initial, string description, IReadOnlyList<string> extensions);
    string? PickFolder(string title, string? initial);
}

internal sealed record StartupProgress(int Percent, string Label);

// Answers the calls of the interface described in src/shared/desktop-api.ts.
internal sealed class DesktopActions
{
    private const string SnesRomSuggestion = @"C:\Games\Super Nintendo\Roms", PcGameSuggestion = @"C:\Games";
    private const string Ps3FirmwarePage = "https://www.playstation.com/pt-br/support/hardware/ps3/system-software/";
    private const string Pcsx2SourcePage = "https://github.com/PCSX2/pcsx2/tree/v", Rpcs3SourcePage = "https://github.com/RPCS3/rpcs3/tree/";
    private const string UpdateTokenPage = "https://github.com/settings/personal-access-tokens/new";
    private const string MissingGame = "O jogo não consta na biblioteca atual.";

    private static readonly JsonSerializerOptions Fields = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly AppState state;
    private readonly string userData;
    private readonly GameLibrary library;
    private readonly GameSessions sessions;
    private readonly AppUpdates updates;
    private readonly AccessToken accessToken;
    private readonly IReadOnlyDictionary<string, BundledEmulator>? emulators;
    private readonly SaveStates states;
    private readonly IDesktopWindow window;
    private readonly ISystemShell shell;
    private readonly Action publish;
    private readonly Dictionary<string, Func<JsonElement, Task<object?>>> actions = [];

    public DesktopActions(
        AppState state, string userData, GameLibrary library, GameSessions sessions, AppUpdates updates, AccessToken accessToken,
        IDesktopWindow window, ISystemShell shell, Func<StartupProgress> getStartup, Action publish, SaveStates states, IReadOnlyDictionary<string, BundledEmulator>? emulators = null, Action? requestSetup = null)
    {
        (this.state, this.userData, this.library, this.sessions) = (state, userData, library, sessions);
        (this.updates, this.accessToken, this.window, this.shell, this.publish) = (updates, accessToken, window, shell, publish);
        (this.states, this.emulators) = (states, emulators);

        actions["snapshot"] = _ => Task.FromResult<object?>(Snapshot());
        actions["startup"] = _ => Task.FromResult<object?>(getStartup());
        On("refresh", _ => library.Refresh());
        On("pickSetting", args => PickSetting(Text(args, 0)));
        On("useBundled", args => UseBundled(Text(args, 0)));
        On("openSourcePage", args => OpenSourcePage(Text(args, 0)));
        On("setGeneral", SetGeneral);
        On("setHotkeys", SetHotkeys);
        On("setBios", args => SetBios(Text(args, 0)));
        actions["controls"] = async args =>
        {
            var console = ControlsConsole(args);
            var settings = state.Settings;
            var gameId = GameOf(args, 1, console);
            var folder = console == Platforms.Ps3 ? Ps3Folder(settings) : "";
            return await Task.Run(() => GameControls.Load(userData, console, folder, gameId));
        };
        On("saveControls", SaveControls);
        On("installPs3Firmware", _ => InstallPs3Firmware());
        On("openPs3FirmwarePage", _ => shell.OpenPage(Ps3FirmwarePage));
        actions["backupSaves"] = async _ => await BackupSaves();
        actions["restoreSaves"] = async _ => await RestoreSaves();
        On("addDirectory", args => AddDirectory(Text(args, 0)));
        On("removeDirectory", args => RemoveDirectory(Text(args, 0), Text(args, 1)));
        On("choosePcExecutable", args => ChoosePcExecutable(Text(args, 0)));
        On("launchPcGame", args => LaunchPcGame(Text(args, 0), Flag(args, 1) == true));
        On("toggleFavorite", args => ToggleFavorite(Text(args, 0)));
        On("showInFolder", args => ShowInFolder(Text(args, 0)));
        On("launch", args => Launch(Text(args, 0), Text(args, 1), Text(args, 2), Flag(args, 3) == true, Text(args, 4)));
        actions["savedStates"] = async args => await states.List(FindGame(Text(args, 0)).Id);
        On("deleteSavedState", args => states.Delete(FindGame(Text(args, 0)).Id, Text(args, 1)));
        On("chooseGame", args => ChooseGame(Text(args, 0), Flag(args, 1)));
        On("stop", _ => sessions.Stop());
        On("detach", _ => sessions.Detach());
        On("attach", _ => sessions.Attach());
        On("padAction", args => sessions.PadAction(Text(args, 0)));
        On("setDisplayMode", args => SetDisplayMode(Text(args, 0)));
        On("windowAction", args => sessions.WindowAction(Text(args, 0)));
        On("checkForUpdate", _ => updates.Check());
        On("installUpdate", _ => updates.InstallNow());
        On("installApp", _ =>
        {
            if (requestSetup is null) throw new InvalidOperationException("O EmulaGames já está instalado.");
            if (sessions.Active) throw new InvalidOperationException("Encerre o jogo antes de instalar o EmulaGames.");
            requestSetup();
            window.Close();
        });
        On("setUpdateToken", args => ChangeUpdateToken(() => accessToken.Set(Text(args, 0))));
        On("clearUpdateToken", _ => ChangeUpdateToken(accessToken.Clear));
        On("openUpdateTokenPage", _ => shell.OpenPage(UpdateTokenPage));
        On("setTvFullscreen", args => SetTvFullscreen(Flag(args, 0)));
        On("setStartMode", args => SetStartMode(Text(args, 0)));
        On("quit", _ => window.Close());
        On("shutdownComputer", _ => ShutdownComputer());
        On("viewport", args => SetViewport(args.GetArrayLength() > 0 ? args[0] : default));
    }

    private void On(string name, Func<JsonElement, Task> action) => actions[name] = async args =>
    {
        await action(args);
        return null;
    };

    private void On(string name, Action<JsonElement> action) => actions[name] = args =>
    {
        action(args);
        return Task.FromResult<object?>(null);
    };

    public async Task<object?> Invoke(string method, JsonElement args)
    {
        if (!actions.TryGetValue(method, out var action) || args.ValueKind != JsonValueKind.Array) throw new ArgumentException("Solicitação inválida.");
        return await action(args);
    }

    private static string? Text(JsonElement args, int index) =>
        args.GetArrayLength() > index && args[index].ValueKind == JsonValueKind.String ? args[index].GetString() : null;

    private static bool? Flag(JsonElement args, int index) =>
        args.GetArrayLength() > index && args[index].ValueKind is JsonValueKind.True or JsonValueKind.False ? args[index].GetBoolean() : null;

    public object Snapshot() => new
    {
        state.Settings, state.Bios,
        // The serializer only writes the fields of each kind of game when the items are plain objects.
        Games = state.Games.Cast<object>(),
        state.Installed, state.Bundled, state.Ps3Firmware, state.Ps3Folder, state.Session, state.Notice, state.Version, state.Portable, state.Update,
        UpdateTokenSaved = accessToken.Value is not null,
    };

    private LibraryGame FindGame(string? id) =>
        state.Games.FirstOrDefault(item => item.Id == id) ?? throw new InvalidOperationException(MissingGame);

    private PcGame FindPcGame(string? id) =>
        state.Games.OfType<PcGame>().FirstOrDefault(item => item.Id == id)
            ?? throw new InvalidOperationException("O jogo de PC não consta na biblioteca atual.");

    private static string Platform(string? id) =>
        Platforms.All.Contains(id) ? id! : throw new ArgumentException("Plataforma inválida.");

    private async Task PickSetting(string? key)
    {
        var settings = state.Settings;
        (string? Path, Func<Settings, string, Settings> Change) field = key switch
        {
            "ps2Executable" => (settings.Ps2Executable, (current, path) => current with { Ps2Executable = path, Ps2External = true }),
            "ps3Executable" => (settings.Ps3Executable, (current, path) => current with { Ps3Executable = path, Ps3External = true }),
            "ps2BiosDirectory" => (settings.Ps2BiosDirectory, (current, path) => current with { Ps2BiosDirectory = path }),
            _ => throw new ArgumentException("Configuração inválida."),
        };
        var choice = key == "ps2BiosDirectory"
            ? window.PickFolder("Selecionar pasta da BIOS do PS2", field.Path)
            : window.PickFile("Selecionar executável do emulador", field.Path, "Executável Windows", ["exe"]);
        if (choice is null) return;
        await library.SaveSettings(current => field.Change(current, choice));
        await library.Refresh();
    }

    private async Task UseBundled(string? console)
    {
        await library.SaveSettings(settings => settings.WithBundled(console ?? ""));
        await library.Refresh();
    }

    // The licenses of these emulators ask for a link to the source code of the exact version.
    private void OpenSourcePage(string? console)
    {
        if (console is null || !state.Bundled.TryGetValue(console, out var version)) return;
        if (console == Platforms.Ps2) shell.OpenPage(Pcsx2SourcePage + version);
        if (console == Platforms.Ps3) shell.OpenPage(Rpcs3SourcePage + version.Split('-').Last());
    }

    private string Ps3Folder(Settings settings)
    {
        var bundled = settings.UsesBundled(Platforms.Ps3, state.Bundled);
        if (!bundled && !File.Exists(settings.Ps3Executable)) throw new InvalidOperationException("Selecione o executável do RPCS3 em Configurações.");
        return Rpcs3.Folder(settings, userData, bundled);
    }

    private async Task InstallPs3Firmware()
    {
        if (sessions.Active) throw new InvalidOperationException("Encerre a sessão atual para instalar o firmware.");
        var settings = state.Settings;
        BundledEmulator? bundled = null;
        if (!settings.UsesBundled(Platforms.Ps3, state.Bundled) || emulators?.TryGetValue(Platforms.Ps3, out bundled) != true)
            throw new InvalidOperationException("Esta instalação usa o RPCS3 integrado. No seu, abra File → Install Firmware.");
        if (window.PickFile("Selecionar o firmware do PS3", null, "Firmware do PS3", ["pup"]) is not { } file) return;
        // The session keeps the game and the installation from using the same files.
        await sessions.Reserve(() => Task.Run(() =>
        {
            var folder = Rpcs3.Folder(settings, userData, true);
            return Rpcs3.InstallFirmware(Rpcs3.Prepare(userData, folder, true, bundled!), folder, file);
        }));
        await library.Refresh();
    }

    // Without a choice of the user, there is no result.
    private async Task<SaveBackupResult?> BackupSaves()
    {
        if (window.PickFolder("Selecionar onde guardar o backup dos saves", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)) is not { } folder) return null;
        var settings = state.Settings;
        var file = Path.Combine(folder, "Saves do EmulaGames " + DateTime.Now.ToString("yyyy-MM-dd HH'h'mm") + ".zip");
        SaveBackupResult? result = null;
        await sessions.Reserve(() => Task.Run(() => result = SaveBackup.Create(userData, SavesPs3Folder(settings), file)));
        return result ?? throw new InvalidOperationException("Ainda não há saves para guardar.");
    }

    private async Task<SaveBackupResult?> RestoreSaves()
    {
        if (sessions.Active) throw new InvalidOperationException("Encerre a sessão atual para restaurar os saves.");
        if (window.PickFile("Selecionar o backup dos saves", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Backup dos saves", ["zip"]) is not { } file) return null;
        var settings = state.Settings;
        SaveBackupResult? result = null;
        await sessions.Reserve(() => Task.Run(() => result = SaveBackup.Restore(userData, SavesPs3Folder(settings), file)));
        return result;
    }

    // Without an RPCS3, the saves of the PS3 stay where the bundled one would look for them.
    private string SavesPs3Folder(Settings settings) => Rpcs3.Folder(settings, userData, settings.UsesBundled(Platforms.Ps3, state.Bundled) || !File.Exists(settings.Ps3Executable));

    private async Task SetGeneral(JsonElement args)
    {
        var console = Text(args, 0);
        var choices = args.GetArrayLength() > 1 && args[1].ValueKind == JsonValueKind.Object ? args[1].Deserialize<GeneralChoices>(Fields) : null;
        if (choices is null || choices != choices.Valid() || (console is not null && !Platforms.Consoles.Contains(console))) throw new ArgumentException("Configuração inválida.");
        var gameId = console is null ? null : GameOf(args, 2, console);
        await library.SaveSettings(settings => settings.WithGeneral(console, choices, gameId));
        publish();
    }

    private async Task SetHotkeys(JsonElement args)
    {
        var hotkeys = args[0].ValueKind == JsonValueKind.Object ? args[0].Deserialize<Hotkeys>(Fields) : null;
        if (hotkeys is null || !hotkeys.IsValid()) throw new ArgumentException("Configuração inválida.");
        await library.SaveSettings(settings => settings with { Hotkeys = hotkeys });
        publish();
    }

    private async Task SetBios(string? file)
    {
        if (file is null || !state.Bios.Any(item => item.File == file)) throw new InvalidOperationException("BIOS indisponível.");
        await library.SaveSettings(settings => settings with { Ps2BiosFile = file });
        publish();
    }

    private static string ControlsConsole(JsonElement args) =>
        Text(args, 0) is Platforms.Ps2 or Platforms.Ps3 or Platforms.Snes ? Text(args, 0)! : throw new ArgumentException("Console inválido.");

    // Without a game, the choices are the ones of the console.
    private string? GameOf(JsonElement args, int index, string console)
    {
        if (Text(args, index) is not { } id) return null;
        return FindGame(id) is { } game && game.Console == console ? id : throw new ArgumentException(MissingGame);
    }

    private Task SaveControls(JsonElement args)
    {
        // The emulator writes the same file when it closes, which would discard the change.
        if (sessions.Active) throw new InvalidOperationException("Encerre a sessão atual para alterar os controles.");
        var console = ControlsConsole(args);
        var settings = state.Settings;
        var ports = args.GetArrayLength() > 1 && args[1].ValueKind == JsonValueKind.Array ? args[1].Deserialize<ControllerPort[]>(Fields) : null;
        var gameId = GameOf(args, 2, console);
        var folder = console == Platforms.Ps3 ? Ps3Folder(settings) : "";
        return Task.Run(() => GameControls.Save(userData, console, folder, gameId, ports));
    }

    private async Task SetStartMode(string? mode)
    {
        if (mode is null || !StartModes.All.Contains(mode)) throw new ArgumentException("Modo de abertura inválido.");
        await library.SaveSettings(settings => settings with { StartMode = mode });
        publish();
    }

    private async Task AddDirectory(string? platform)
    {
        var id = Platform(platform);
        var (title, suggestion) = id switch
        {
            Platforms.Pc => ("Selecionar pasta de jogos de PC", PcGameSuggestion),
            Platforms.Snes => ("Selecionar pasta de ROMs do Super Nintendo", SnesRomSuggestion),
            _ => ("Adicionar pasta de jogos", null),
        };
        if (window.PickFolder(title, state.Settings.GameDirectories[id].FirstOrDefault() ?? suggestion) is not { } choice) return;
        var directory = Paths.Resolve(choice);
        bool Included(Settings settings) => settings.GameDirectories[id].Contains(directory, StringComparer.OrdinalIgnoreCase);
        if (Included(state.Settings)) return;
        await library.SaveSettings(settings => Included(settings) ? settings
            : settings.WithDirectories(id, [.. settings.GameDirectories[id], directory]));
        await library.Refresh();
    }

    private async Task RemoveDirectory(string? platform, string? directory)
    {
        var id = Platform(platform);
        await library.SaveSettings(settings => settings.WithDirectories(id, [.. settings.GameDirectories[id].Where(item => item != directory)]));
        await library.Refresh();
    }

    private async Task ChoosePcExecutable(string? id)
    {
        var game = FindPcGame(id);
        if (window.PickFile("Selecionar executável de " + game.Name, game.Executable ?? game.Path, "Executáveis Windows", ["exe"]) is not { } file) return;
        if (!await Task.Run(() => PcCatalog.IsExecutableOf(game.Path, file)))
            throw new InvalidOperationException("Selecione um arquivo .exe dentro da pasta de " + game.Name + ".");
        FindPcGame(id);
        await library.SaveSettings(settings =>
        {
            var executables = settings.PcExecutables.ToDictionary(entry => entry.Key, entry => entry.Value);
            executables[game.Id] = file;
            return settings with { PcExecutables = executables };
        });
        await library.Refresh();
    }

    private async Task ToggleFavorite(string? id)
    {
        var game = FindGame(id);
        await library.SaveSettings(settings => settings with
        {
            Favorites = settings.Favorites.Contains(game.Id) ? [.. settings.Favorites.Where(item => item != game.Id)] : [.. settings.Favorites, game.Id],
        });
        publish();
    }

    private void ShowInFolder(string? id)
    {
        var game = FindGame(id);
        shell.ShowInFolder((game as PcGame)?.Executable ?? game.Path);
    }

    private Task LaunchPcGame(string? id, bool tv)
    {
        var game = FindPcGame(id);
        return sessions.Launch(() => Task.Run(() => PcCatalog.PlanLaunch(game)), tv);
    }

    private Task LaunchConsole(string console, string mode, string? path = null, string? name = null, bool tv = false, string? state = null)
    {
        var settings = this.state.Settings;
        return sessions.Launch(() => Task.Run(() => ConsoleLaunch.Plan(settings, userData, console, mode, path, name, emulators, state)), tv);
    }

    private Task Launch(string? console, string? mode, string? gameId, bool tv, string? savedState)
    {
        if (!Platforms.Consoles.Contains(console) || !LaunchModes.All.Contains(mode)) throw new ArgumentException("Modo de inicialização inválido.");
        var game = state.Games.FirstOrDefault(item => item.Console == console && item.Id == gameId);
        if (mode == LaunchModes.Game && game is null) throw new InvalidOperationException(MissingGame);
        return LaunchConsole(console!, mode!, game?.Path, game?.Name, tv, savedState is null || game is null ? null : states.StateFile(game.Id, savedState));
    }

    private async Task ChooseGame(string? console, bool? directory)
    {
        if (!Platforms.Consoles.Contains(console) || directory is not { } folder || (folder && console != Platforms.Ps3)) throw new ArgumentException("Escolha inválida.");
        var id = console!;
        var initial = state.Settings.GameDirectories[id].FirstOrDefault();
        if (folder)
        {
            if (window.PickFolder("Selecionar pasta de um jogo do PS3", initial) is not { } path) return;
            if (await Task.Run(() => Ps3Metadata.FindBoot(path)) is not var (executable, info))
                throw new InvalidOperationException("A pasta precisa conter PS3_GAME/USRDIR/EBOOT.BIN ou USRDIR/EBOOT.BIN.");
            await LaunchConsole(id, LaunchModes.Game, executable, info.Title ?? Path.GetFileName(path));
        }
        else
        {
            var extensions = ConsoleCatalog.Extensions[id];
            if (window.PickFile("Selecionar jogo", initial, "Jogos de " + id.ToUpperInvariant(), extensions) is not { } path) return;
            if (!extensions.Contains(Paths.Extension(path))) throw new InvalidOperationException("Formato de jogo incompatível.");
            await LaunchConsole(id, LaunchModes.Game, path);
        }
    }

    private Task SetDisplayMode(string? mode) =>
        mode is not null && DisplayModes.All.Contains(mode) ? sessions.SetDisplayMode(mode) : throw new ArgumentException("Modo de exibição inválido.");

    private void ChangeUpdateToken(Action change)
    {
        change();
        publish();
        _ = updates.Check();
    }

    private Task ShutdownComputer() => sessions.Active
        ? throw new InvalidOperationException("Encerre a sessão atual antes de desligar o computador.") : shell.ShutdownComputer();

    private void SetTvFullscreen(bool? requested)
    {
        if (requested is not { } active) throw new ArgumentException("Modo de tela inválido.");
        // A running session controls the fullscreen state from its own toolbar.
        if (active && state.Session is not null) return;
        // Startup decides how to reveal the window, and changing a hidden one would show it early.
        if (!window.IsVisible) return;
        if (window.IsFullscreen != active) window.SetFullscreen(active);
    }

    private void SetViewport(JsonElement bounds)
    {
        if (window.IsFullscreen) return;
        if (bounds.ValueKind != JsonValueKind.Object)
        {
            sessions.SetViewport(null);
            return;
        }
        double Side(string name) => bounds.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : -1;
        var (x, y, width, height) = (Side("x"), Side("y"), Side("width"), Side("height"));
        var content = window.ContentSize;
        if (x < 0 || y < 0 || width < 1 || height < 1 || x + width > content.Width + 2 || y + height > content.Height + 2) return;
        sessions.SetViewport(new((int)Math.Round(x), (int)Math.Round(y), (int)width, (int)height));
    }
}
