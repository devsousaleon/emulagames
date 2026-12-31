using EmulaGames.Application;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

internal static class ConsoleLaunch
{
    private const string PreparationNotice =
        "Primeira abertura deste jogo: o RPCS3 prepara os arquivos por alguns minutos, e a imagem pode ficar parada. Nas próximas vezes, o jogo abre mais rápido.";

    public static LaunchPlan Plan(Settings settings, string data, string console, string mode, string? gamePath = null, string? name = null,
        IReadOnlyDictionary<string, BundledEmulator>? emulators = null, string? state = null)
    {
        if (console != Platforms.Ps2 && mode == LaunchModes.Bios)
            throw new InvalidOperationException("Este modo de inicialização está disponível apenas no PS2.");
        var emulator = Platforms.Emulator(console);
        BundledEmulator? bundled = null;
        if (!settings.IsExternal(console)) emulators?.TryGetValue(console, out bundled);
        if (console == Platforms.Snes && bundled is null)
            throw new InvalidOperationException("O ares só acompanha o executável portátil do EmulaGames. Abra o jogo por ele.");
        var original = settings.Executable(console) ?? "";
        if (bundled is null && !File.Exists(original))
            throw new InvalidOperationException("Executável do " + emulator + " indisponível. Selecione-o em Configurações.");
        if (mode == LaunchModes.Game && !File.Exists(gamePath))
            throw new InvalidOperationException("O arquivo do jogo está indisponível. Atualize a biblioteca ou escolha outro arquivo.");

        var installation = new Installation(original, Paths.Directory(original));
        var gameId = gamePath is null ? null : Paths.GameId(console, gamePath);
        var choices = settings.Choices(console, gameId);
        string[] arguments = [];
        string? notice = null;
        var ps3Folder = "";
        if (console == Platforms.Ps2)
        {
            var bios = Ps2Bios.Discover(settings.Ps2BiosDirectory);
            if (!bios.Any(item => item.File == settings.Ps2BiosFile))
                throw new InvalidOperationException("Selecione uma BIOS do PS2 em Configurações.");
            installation = Pcsx2.Prepare(data, settings, choices, bios, mode != LaunchModes.Menu, bundled);
            GameControls.Apply(data, console, "", gameId);
            // Without its interface, PCSX2 opens a window that only has the image.
            if (mode == LaunchModes.Bios) arguments = ["-nogui", "-nofullscreen", "-bios"];
            else if (gamePath is not null) arguments = ["-nogui", "-nofullscreen", .. Saved(), "--", gamePath];
            // PCSX2 adds its own name to this path, which results in the profile folder.
            if (bundled is not null) arguments = ["-datapath", data, .. arguments];
        }
        else if (console == Platforms.Ps3)
        {
            var folder = Rpcs3.Folder(settings, data, bundled is not null);
            if (bundled is not null) installation = Rpcs3.Prepare(data, folder, gamePath is not null, bundled);
            ps3Folder = folder;
            Rpcs3.ApplyGeneral(data, folder, choices);
            GameControls.Apply(data, console, folder, gameId);
            Rpcs3.ApplyHotkeys(data, folder, settings);
            Rpcs3.SyncGames(data, folder, ConsoleCatalog.Scan(settings, Platforms.Ps3, folder));
            if (gamePath is not null)
            {
                // The state already has the path of the game.
                arguments = ["--no-gui", .. state is null ? [gamePath] : Saved()];
                if (!Rpcs3.IsPrepared(folder, gamePath)) notice = PreparationNotice;
            }
        }
        else
        {
            (installation, arguments) = Ares.Prepare(data, settings, choices, bundled!, gamePath, Saved());
        }

        string[] Saved() => state is null ? [] : SaveStates.Arguments(console, data, gamePath!, state);

        return new()
        {
            States = gamePath is null ? null : SaveStates.Source(console, data, ps3Folder, gamePath),
            Platform = console, Mode = mode, Application = emulator, Installation = installation, Arguments = arguments,
            Label = name ?? (gamePath is not null ? Paths.Stem(gamePath) : mode == LaunchModes.Bios ? "Menu da BIOS" : "Interface do " + emulator),
            GameId = gameId,
            PauseUnfocused = choices.PauseUnfocused == true, Notice = notice, StateKeys = settings.Hotkeys.StateKeys(),
        };
    }
}
