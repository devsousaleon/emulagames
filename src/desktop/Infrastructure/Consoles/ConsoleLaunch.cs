using EmulaGames.Application;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

internal static class ConsoleLaunch
{
    private const string PreparationNotice =
        "Primeira abertura deste jogo: o RPCS3 prepara os arquivos por alguns minutos, e a imagem pode ficar parada. Nas próximas vezes, o jogo abre mais rápido.";

    public static LaunchPlan Plan(Settings settings, string data, string console, string mode, string? gamePath = null, string? name = null,
        IReadOnlyDictionary<string, BundledEmulator>? emulators = null)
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
        string[] arguments = [];
        string? notice = null;
        if (console == Platforms.Ps2)
        {
            var bios = Ps2Bios.Discover(settings.Ps2BiosDirectory);
            if (!bios.Any(item => item.File == settings.Ps2BiosFile))
                throw new InvalidOperationException("Selecione uma BIOS do PS2 em Configurações.");
            installation = Pcsx2.Prepare(data, settings, bios, mode != LaunchModes.Menu, bundled);
            GameControls.Apply(data, console, "", gamePath is null ? null : Paths.GameId(console, gamePath));
            // Without its interface, PCSX2 opens a window that only has the image.
            if (mode == LaunchModes.Bios) arguments = ["-nogui", "-nofullscreen", "-bios"];
            else if (gamePath is not null) arguments = ["-nogui", "-nofullscreen", "--", gamePath];
            // PCSX2 adds its own name to this path, which results in the profile folder.
            if (bundled is not null) arguments = ["-datapath", data, .. arguments];
        }
        else if (console == Platforms.Ps3)
        {
            var folder = Rpcs3.Folder(settings, data, bundled is not null);
            if (bundled is not null) installation = Rpcs3.Prepare(data, folder, gamePath is not null, bundled);
            Rpcs3.ApplyGeneral(data, folder, settings);
            GameControls.Apply(data, console, folder, gamePath is null ? null : Paths.GameId(console, gamePath));
            Rpcs3.ApplyHotkeys(data, folder, settings);
            Rpcs3.SyncGames(data, folder, ConsoleCatalog.Scan(settings, Platforms.Ps3, folder));
            if (gamePath is not null)
            {
                arguments = ["--no-gui", gamePath];
                if (!Rpcs3.IsPrepared(folder, gamePath)) notice = PreparationNotice;
            }
        }
        else
        {
            (installation, arguments) = Ares.Prepare(data, settings, bundled!, gamePath);
        }

        return new()
        {
            Platform = console, Mode = mode, Application = emulator, Installation = installation, Arguments = arguments,
            Label = name ?? (gamePath is not null ? Paths.Stem(gamePath) : mode == LaunchModes.Bios ? "Menu da BIOS" : "Interface do " + emulator),
            GameId = gamePath is null ? null : Paths.GameId(console, gamePath),
            PauseUnfocused = settings.Choices(console).PauseUnfocused == true, Notice = notice,
        };
    }
}
