using System.Text.RegularExpressions;
using EmulaGames.Application;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Pc;

internal static class PcCatalog
{
    private const RegexOptions Names = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly Regex UtilityName = new(
        @"^(?:unins|eauninstall|setup(?:reg)?|settings|config(?:uration)?|3dsetup|dx(?:web)?setup|vcredist|easyinfo|ereg|crash(?:report|pad|handler)|unitycrash)|[_ -]uninst(?:all)?\z|[_ -]code\z", Names);
    private static readonly Regex UtilityFolder = new(
        @"^(?:[_-]?redist|_commonredist|support|system|install(?:er)?s?|uninstall|3dsetup|directx|emulador(?:es)?|emulators?)\z", Names);

    public static bool IsWindowsExecutable(string file) => Paths.Extension(file) == "exe";

    public static bool IsExecutableOf(string directory, string file)
    {
        if (!Paths.IsAbsolute(file) || !IsWindowsExecutable(file) || !File.Exists(file)) return false;
        try
        {
            return Files.RealPath(file).StartsWith(Files.RealPath(directory).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception error) when (Files.IsAccessError(error)) { return false; }
    }

    public static IReadOnlyList<PcGame> Scan(Settings settings)
    {
        var games = new List<PcGame>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var emulators = new HashSet<string>(Platforms.Consoles.Select(settings.Executable).OfType<string>().Select(Paths.Resolve), StringComparer.OrdinalIgnoreCase);

        // Read explicit game folders first so overlapping roots still produce one entry per folder.
        foreach (var directory in settings.GameDirectories[Platforms.Pc].Select(Paths.Resolve).OrderByDescending(path => path.Length))
            Visit(directory, true);
        return games;

        void Visit(string directory, bool isRoot)
        {
            if (!seen.Add(directory)) return;
            var entries = Files.Listing(directory);
            var executables = entries.Where(entry => entry.IsFile && IsWindowsExecutable(entry.Name) && !emulators.Contains(entry.Path))
                .Select(entry => entry.Path).ToList();
            var candidates = executables.Where(file => !UtilityName.IsMatch(Paths.Stem(file))).ToList();
            var id = Paths.GameId(Platforms.Pc, directory);
            settings.PcExecutables.TryGetValue(id, out var chosen);
            var validChoice = chosen is not null && IsExecutableOf(directory, chosen);
            if (candidates.Count > 0 || validChoice || (isRoot && executables.Count > 0))
            {
                games.Add(new()
                {
                    Id = id, Console = Platforms.Pc, Path = directory,
                    Name = Path.GetFileName(directory) is { Length: > 0 } name ? name : directory,
                    Executable = validChoice ? chosen : chosen is null && candidates.Count == 1 ? candidates[0] : null,
                });
                return;
            }
            foreach (var entry in entries)
                if (entry.IsDirectory && entry.Name[0] is not ('.' or '$') && !UtilityFolder.IsMatch(entry.Name)) Visit(entry.Path, false);
        }
    }

    public static LaunchPlan PlanLaunch(PcGame game)
    {
        if (game.Executable is not { } file || !IsExecutableOf(game.Path, file))
            throw new InvalidOperationException("Selecione um executável disponível para " + game.Name + ".");
        return new()
        {
            Platform = Platforms.Pc, Mode = LaunchModes.Game, Label = game.Name, Application = game.Name,
            Installation = new(file, Paths.Directory(file)), GameId = game.Id,
            DirectWindow = Path.GetFileName(file).Equals("pes2020.exe", StringComparison.OrdinalIgnoreCase),
        };
    }
}
