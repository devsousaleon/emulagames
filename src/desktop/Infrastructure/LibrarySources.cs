using EmulaGames.Application;
using EmulaGames.Domain;
using EmulaGames.Infrastructure.Consoles;
using EmulaGames.Infrastructure.Pc;

namespace EmulaGames.Infrastructure;

// Disk access runs outside the interface thread.
internal sealed class LibrarySources(IReadOnlyDictionary<string, string> bundled, string data) : ILibrarySources
{
    private string Ps3Folder(Settings settings) => Rpcs3.Folder(settings, data, settings.UsesBundled(Platforms.Ps3, bundled));

    public Task<Installations> DetectInstallations(Settings settings) => Task.Run(() =>
    {
        var folder = Ps3Folder(settings);
        return new Installations(
            Platforms.Consoles.ToDictionary(id => id, id => settings.UsesBundled(id, bundled) || File.Exists(settings.Executable(id))),
            File.Exists(Path.Combine(folder, "dev_flash", "vsh", "module", "vsh.self")), folder);
    });

    public Task<IReadOnlyList<BiosOption>> DiscoverBios(string directory) => Task.Run(() => Ps2Bios.Discover(directory));

    public async Task<IReadOnlyList<ConsoleGame>> ScanConsoles(Settings settings) =>
        [.. (await Task.WhenAll(Platforms.Consoles.Select(id => Task.Run(() => ConsoleCatalog.Scan(settings, id, Ps3Folder(settings)))))).SelectMany(games => games)];

    public Task<IReadOnlyList<PcGame>> ScanPc(Settings settings) => Task.Run(() => PcCatalog.Scan(settings));
}
