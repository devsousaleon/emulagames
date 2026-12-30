using System.Text.RegularExpressions;
using EmulaGames.Application;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

internal static class Pcsx2
{
    private const RegexOptions Names = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const string GameListSection = @"^\[GameList\][\t ]*\r?\n([\s\S]*?)(?=^\[|\z)";

    public static IReadOnlyList<string> LegacyDirectories(string documents)
    {
        string contents;
        try { contents = File.ReadAllText(Path.Combine(documents, "PCSX2", "inis", "PCSX2.ini")); }
        catch (Exception error) when (Files.IsAccessError(error)) { return []; }
        var section = Regex.Match(contents, GameListSection, RegexOptions.Multiline).Groups[1].Value;
        return [.. Regex.Matches(section, @"^(?:Paths|RecursivePaths)\s*=\s*(.+)$", RegexOptions.Multiline).Cast<Match>()
            .Select(match => match.Groups[1].Value.Trim())
            .Where(path => Paths.IsAbsolute(path) && Directory.Exists(path))];
    }

    private static void CopyNewer(string source, string destination)
    {
        var current = new FileInfo(source);
        var previous = new FileInfo(destination);
        if (previous.Exists && previous.Length == current.Length &&
            Math.Abs((previous.LastWriteTimeUtc - current.LastWriteTimeUtc).TotalMilliseconds) < 10) return;
        File.Copy(source, destination, true);
        File.SetLastWriteTimeUtc(destination, current.LastWriteTimeUtc);
    }

    private static void SyncFolder(string source, string destination)
    {
        if (!Directory.Exists(source)) return;
        foreach (var entry in Files.Read(source))
        {
            Directory.CreateDirectory(destination);
            var target = Path.Combine(destination, entry.Name);
            if (entry.IsDirectory) SyncFolder(entry.Path, target);
            if (entry.IsFile) CopyNewer(entry.Path, target);
        }
    }

    internal static string SetSetting(string ini, string section, string key, string value)
    {
        var row = key + " = " + value;
        var lines = Regex.Split(ini, @"\r?\n").ToList();
        var start = lines.FindIndex(line => line.Trim() == "[" + section + "]");
        if (start == -1) lines.AddRange(["[" + section + "]", row, ""]);
        else
        {
            var end = lines.FindIndex(start + 1, line => Regex.IsMatch(line, @"^\[.*\]\s*\z"));
            if (end == -1) end = lines.Count;
            var index = lines.FindIndex(start + 1, end - start - 1, line => line.Split('=')[0].Trim() == key);
            if (index == -1) lines.Insert(start + 1, row);
            else lines[index] = row;
        }
        return string.Join("\r\n", lines);
    }

    private static string Configure(string ini, Settings settings)
    {
        foreach (var (section, key, value) in new[]
        {
            ("UI", "SettingsVersion", "1"),
            ("UI", "SetupWizardIncomplete", "false"),
            ("UI", "StartFullscreen", "false"),
            ("UI", "DoubleClickTogglesFullscreen", "false"),
            ("UI", "RenderToSeparateWindow", "false"),
            ("UI", "HideMainWindowWhenRunning", "false"),
            ("AutoUpdater", "CheckAtStartup", "false"),
            ("Folders", "Bios", "bios"),
            ("Filenames", "BIOS", settings.Ps2BiosFile),
        }) ini = SetSetting(ini, section, key, value);
        if (!Regex.IsMatch(ini, @"^\[GameList\][\t ]*\r?$", RegexOptions.Multiline)) ini += "\r\n[GameList]\r\n";
        return new Regex(GameListSection, RegexOptions.Multiline).Replace(ini, match =>
        {
            var retained = Regex.Replace(match.Groups[1].Value, @"^[\t ]*(?:Paths|RecursivePaths)[\t ]*=.*(?:\n|\z)", "", RegexOptions.Multiline);
            var paths = ConsoleCatalog.GameDirectories(settings, Platforms.Ps2).Select(path => "RecursivePaths = " + path + "\r\n");
            return "[GameList]\r\n" + string.Concat(paths) + retained;
        }, 1);
    }

    public static Installation Prepare(string data, Settings settings, IReadOnlyList<BiosOption> options)
    {
        var profile = Path.Combine(data, "pcsx2");
        var source = Paths.Directory(settings.Ps2Executable);
        var executable = Path.Combine(profile, Path.GetFileName(settings.Ps2Executable));
        var biosFolder = Path.Combine(profile, "bios");
        var iniFolder = Path.Combine(profile, "inis");
        Directory.CreateDirectory(biosFolder);
        Directory.CreateDirectory(iniFolder);

        // PCSX2 2.3.455 selects its portable data directory from the executable location.
        foreach (var entry in Files.Read(source).Where(entry => entry.IsFile && Regex.IsMatch(entry.Name, @"\.dll\z|^qt\.conf\z", Names)))
            CopyNewer(entry.Path, Path.Combine(profile, entry.Name));
        CopyNewer(settings.Ps2Executable, executable);
        foreach (var resource in new[] { "QtPlugins", "resources", "translations", "docs", "utils" })
            SyncFolder(Path.Combine(source, resource), Path.Combine(profile, resource));
        File.WriteAllText(Path.Combine(profile, "portable.ini"), "");

        var images = new HashSet<string>(options.Select(option => option.File), StringComparer.OrdinalIgnoreCase);
        var stems = new HashSet<string>(options.Select(option => Paths.Stem(option.File)), StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Files.Read(settings.Ps2BiosDirectory).Where(entry => entry.IsFile))
        {
            var target = Path.Combine(biosFolder, entry.Name);
            if (images.Contains(entry.Name) || Regex.IsMatch(entry.Name, @"^rom[12]\.bin\z", Names)) CopyNewer(entry.Path, target);
            // The console changes these files, so an existing copy keeps what belongs to this profile.
            else if (Regex.IsMatch(entry.Name, @".\.(?:nvm|mec|erom|rom[12])\z", Names) && stems.Contains(Paths.Stem(entry.Name)))
                Files.CopyNew(entry.Path, target);
        }

        var iniPath = Path.Combine(iniFolder, "PCSX2.ini");
        Files.WriteAtomic(iniPath, Configure(Files.ReadOptional(iniPath, Files.Utf8) ?? "", settings));
        return new(executable, profile);
    }
}
