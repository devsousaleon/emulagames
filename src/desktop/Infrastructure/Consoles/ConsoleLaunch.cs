using EmulaGames.Application;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

internal static class ConsoleLaunch
{
    public static LaunchPlan Plan(Settings settings, string data, string console, string mode, string? gamePath = null, string? name = null)
    {
        if (console != Platforms.Ps2 && mode == LaunchModes.Bios)
            throw new InvalidOperationException("Este modo de inicialização está disponível apenas no PS2.");
        var original = settings.Executable(console);
        var emulator = Platforms.Emulator(console);
        if (!File.Exists(original))
            throw new InvalidOperationException("Executável do " + emulator + " indisponível. Selecione-o em Configurações.");
        if (mode == LaunchModes.Game && !File.Exists(gamePath))
            throw new InvalidOperationException("O arquivo do jogo está indisponível. Atualize a biblioteca ou escolha outro arquivo.");

        var installation = new Installation(original, Paths.Directory(original));
        string[] arguments = [];
        if (console == Platforms.Ps2)
        {
            var bios = Ps2Bios.Discover(settings.Ps2BiosDirectory);
            if (!bios.Any(item => item.File == settings.Ps2BiosFile))
                throw new InvalidOperationException("Selecione uma BIOS do PS2 em Configurações.");
            installation = Pcsx2.Prepare(data, settings, bios);
            if (mode == LaunchModes.Bios) arguments = ["-nofullscreen", "-bios"];
            else if (gamePath is not null) arguments = ["-nofullscreen", "--", gamePath];
        }
        else if (console == Platforms.Ps3)
        {
            Rpcs3.SyncGames(data, original, ConsoleCatalog.Scan(settings, Platforms.Ps3));
            if (gamePath is not null) arguments = ["--no-gui", gamePath];
        }
        else
        {
            installation = Zsnes.Prepare(data, settings);
            if (gamePath is not null) arguments = [Paths.Resolve(gamePath)];
        }

        return new()
        {
            Platform = console, Mode = mode, Application = emulator, Installation = installation, Arguments = arguments,
            Label = name ?? (gamePath is not null ? Paths.Stem(gamePath) : mode == LaunchModes.Bios ? "Menu da BIOS" : "Interface do " + emulator),
            GameId = gamePath is null ? null : Paths.GameId(console, gamePath),
        };
    }
}
