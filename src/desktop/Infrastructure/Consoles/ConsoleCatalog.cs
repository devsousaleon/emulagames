using EmulaGames.Application;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

internal static class ConsoleCatalog
{
    public static readonly IReadOnlyDictionary<string, string[]> Extensions = new Dictionary<string, string[]>
    {
        [Platforms.Ps2] = ["iso", "chd", "cso", "zso", "gz", "bin", "img", "mdf", "elf", "dump"],
        [Platforms.Ps3] = ["iso", "bin", "elf", "self"],
        [Platforms.Snes] = ["sfc", "smc", "fig", "swc", "zip"],
    };

    public static IReadOnlyList<string> GameDirectories(Settings settings, string console, string ps3Folder = "")
    {
        var configured = settings.GameDirectories[console];
        if (console == Platforms.Snes) return configured;
        if (console == Platforms.Ps2)
        {
            var directory = Paths.Directory(settings.Ps2Executable);
            return configured.Count > 0 ? configured : [Path.Combine(directory, "games"), Path.Combine(Paths.Directory(directory), "jogos")];
        }
        var installed = InstalledPs3Games(ps3Folder);
        return configured.Count > 0 ? [.. configured, installed]
            : [Path.Combine(ps3Folder, "jogos"), Path.Combine(ps3Folder, "games"), installed];
    }

    private static string InstalledPs3Games(string ps3Folder) => Path.Combine(ps3Folder, "dev_hdd0", "game");

    // The second folder is where RPCS3 keeps its data, and only the PS3 needs it.
    public static IReadOnlyList<ConsoleGame> Scan(Settings settings, string console, string? ps3Data = null)
    {
        var ps3Folder = ps3Data ?? Paths.Directory(settings.Ps3Executable);
        var games = new Dictionary<string, ConsoleGame>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var installed = Paths.Resolve(InstalledPs3Games(ps3Folder)) + "\\";

        foreach (var root in GameDirectories(settings, console, ps3Folder)) Visit(root);
        return [.. games.Values.OrderBy(game => game.Name, NameOrder.Default)];

        void Add(string path, string format, string? title = null, NativeEntry? nativeEntry = null)
        {
            var id = Paths.GameId(console, path);
            games[id] = new()
            {
                Id = id, Console = console, Path = path, Format = format, Name = title ?? Paths.Stem(path), NativeEntry = nativeEntry,
            };
        }

        void Visit(string directory)
        {
            var full = Paths.Resolve(directory);
            if (!seen.Add(full)) return;
            // Paths come from the configured text, because the game identifiers depend on them.
            var entries = Files.Listing(directory);

            if (console == Platforms.Ps3 && entries.Any(entry => Is(entry.Name, "PS3_GAME") || Is(entry.Name, "USRDIR")))
            {
                // Disc data and installed game files may contain unrelated executables.
                if (Ps3Metadata.FindBoot(directory) is not var (executable, info)) return;
                var nativeEntry = info.Serial is not null && !full.StartsWith(installed, StringComparison.OrdinalIgnoreCase)
                    ? new NativeEntry(info.Serial, directory) : null;
                Add(executable, "PS3_GAME", info.Title ?? Path.GetFileName(full), nativeEntry);
                return;
            }

            // PCSX2 opens the image itself, so cue sheets only tell which files are audio tracks.
            var audioTracks = new HashSet<string>(console == Platforms.Ps2
                ? entries.Where(entry => entry.IsFile && Paths.Extension(entry.Name) == "cue").SelectMany(entry => CueSheet.AudioTrackFiles(entry.Path))
                : [], StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
            {
                var path = Path.Combine(directory, entry.Name);
                if (entry.IsDirectory && entry.Name[0] is not ('.' or '$')) Visit(path);
                if (!entry.IsFile) continue;
                var extension = Paths.Extension(entry.Name);
                if (console == Platforms.Ps3)
                {
                    if (extension == "iso")
                    {
                        var info = Ps3Metadata.ReadIso(path);
                        Add(path, "ISO", info.Title, info.Serial is null ? null : new(info.Serial, path));
                    }
                    else if (Extensions[console].Contains(extension) && entry.Name.StartsWith("eboot.", StringComparison.OrdinalIgnoreCase))
                        Add(path, extension.ToUpperInvariant());
                }
                else if (Extensions[console].Contains(extension) && !audioTracks.Contains(entry.Name)) Add(path, extension.ToUpperInvariant());
            }
        }
    }

    private static bool Is(string left, string right) => left.Equals(right, StringComparison.OrdinalIgnoreCase);
}
