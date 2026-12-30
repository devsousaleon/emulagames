using EmulaGames.Domain;

namespace EmulaGames.Application;

internal interface ILibrarySources
{
    Task<Installations> DetectInstallations(Settings settings);
    Task<IReadOnlyList<BiosOption>> DiscoverBios(string directory);
    Task<IReadOnlyList<ConsoleGame>> ScanConsoles(Settings settings);
    Task<IReadOnlyList<PcGame>> ScanPc(Settings settings);
}

internal sealed class GameLibrary(AppState state, Func<Settings, Task> store, ILibrarySources sources, Action publish)
{
    private Task writes = Task.CompletedTask;
    private int refreshRevision;

    // Updates receive the settings left by the previous write, so concurrent changes are never lost.
    public Task SaveSettings(Func<Settings, Settings> update) => writes = Write(writes, update);

    private async Task Write(Task previous, Func<Settings, Settings> update)
    {
        try { await previous; }
        catch { /* The caller of the previous write has already received its error. */ }
        var settings = update(state.Settings);
        await store(settings);
        state.Settings = settings;
    }

    public async Task Refresh()
    {
        while (true)
        {
            var current = ++refreshRevision;
            var settings = state.Settings;
            var bios = sources.DiscoverBios(settings.Ps2BiosDirectory);
            var installations = sources.DetectInstallations(settings);
            var consoles = sources.ScanConsoles(settings);
            var pc = sources.ScanPc(settings);
            await Task.WhenAll(bios, installations, consoles, pc);
            if (current != refreshRevision) return;
            // Favorites and play time do not affect the scan. Only a change to its inputs requires another one.
            if (!SameInputs(state.Settings, settings)) continue;

            var options = await bios;
            if (!options.Any(item => item.File == state.Settings.Ps2BiosFile))
            {
                var preferred = options.FirstOrDefault(item => item.File.Equals("scph39001.bin", StringComparison.OrdinalIgnoreCase))
                    ?? options.FirstOrDefault();
                state.Settings = state.Settings with { Ps2BiosFile = preferred?.File ?? "" };
            }
            state.Bios = options;
            state.Installed = (await installations).Installed;
            state.Ps3Firmware = (await installations).Ps3Firmware;
            state.Ps3Folder = (await installations).Ps3Folder;
            state.Games = [.. (await consoles).Concat<LibraryGame>(await pc).OrderBy(game => game.Name, NameOrder.Default)];
            publish();
            return;
        }
    }

    private static bool SameInputs(Settings left, Settings right) =>
        left.Ps2Executable == right.Ps2Executable && left.Ps2External == right.Ps2External && left.Ps2BiosDirectory == right.Ps2BiosDirectory &&
        left.Ps3Executable == right.Ps3Executable && left.Ps3External == right.Ps3External &&
        ReferenceEquals(left.GameDirectories, right.GameDirectories) && ReferenceEquals(left.PcExecutables, right.PcExecutables);
}
