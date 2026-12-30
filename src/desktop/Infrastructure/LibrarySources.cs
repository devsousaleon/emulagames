using EmulaGames.Application;
using EmulaGames.Domain;
using EmulaGames.Infrastructure.Consoles;
using EmulaGames.Infrastructure.Pc;

namespace EmulaGames.Infrastructure;

// Disk access runs outside the interface thread.
internal sealed class LibrarySources(IReadOnlyDictionary<string, string> bundled) : ILibrarySources
{
    public Task<Installations> DetectInstallations(Settings settings) => Task.Run(() => new Installations(
        Platforms.Consoles.ToDictionary(id => id, id => settings.UsesBundled(id, bundled) || File.Exists(settings.Executable(id))),
        File.Exists(Path.Combine(Paths.Directory(settings.Ps3Executable), "dev_flash", "vsh", "module", "vsh.self"))));

    public Task<IReadOnlyList<BiosOption>> DiscoverBios(string directory) => Task.Run(() => Ps2Bios.Discover(directory));

    public async Task<IReadOnlyList<ConsoleGame>> ScanConsoles(Settings settings) =>
        [.. (await Task.WhenAll(Platforms.Consoles.Select(id => Task.Run(() => ConsoleCatalog.Scan(settings, id))))).SelectMany(games => games)];

    public Task<IReadOnlyList<PcGame>> ScanPc(Settings settings) => Task.Run(() => PcCatalog.Scan(settings));
}
