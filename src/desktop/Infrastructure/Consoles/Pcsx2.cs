using System.Text.RegularExpressions;
using EmulaGames.Application;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

internal static class Pcsx2
{
    private const RegexOptions Names = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const string GameListSection = @"^\[GameList\][\t ]*\r?\n([\s\S]*?)(?=^\[|\z)";

    private static readonly string[] ProgramFolders = ["QtPlugins", "resources", "translations", "docs", "utils"];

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

    // PCSX2 repeats the option for each of its values, which are separated by lines here.
    internal static string? GetSetting(string ini, string section, string key)
    {
        var lines = Regex.Split(ini, @"\r?\n");
        return lines.SkipWhile(line => line.Trim() != "[" + section + "]").Skip(1).TakeWhile(line => !Regex.IsMatch(line, @"^\[.*\]\s*\z"))
            .Where(line => line.Contains('=') && line.Split('=')[0].Trim() == key).Select(line => line.Substring(line.IndexOf('=') + 1).Trim())
            .Aggregate((string?)null, (all, value) => all is null ? value : all + "\n" + value);
    }

    internal static string SetSetting(string ini, string section, string key, string? value)
    {
        string[] rows = value is null ? [] : [.. value.Split('\n').Select(item => key + " = " + item)];
        var lines = Regex.Split(ini, @"\r?\n").ToList();
        var start = lines.FindIndex(line => line.Trim() == "[" + section + "]");
        if (start == -1)
        {
            if (rows.Length > 0) lines.AddRange(["[" + section + "]", .. rows, ""]);
        }
        else
        {
            var end = lines.FindIndex(start + 1, line => Regex.IsMatch(line, @"^\[.*\]\s*\z"));
            if (end == -1) end = lines.Count;
            var found = Enumerable.Range(start + 1, end - start - 1).Where(index => lines[index].Split('=')[0].Trim() == key).ToList();
            foreach (var index in Enumerable.Reverse(found)) lines.RemoveAt(index);
            lines.InsertRange(found.Count > 0 ? found[0] : start + 1, rows);
        }
        return string.Join("\r\n", lines);
    }

    private static string Configure(string ini, Settings settings, bool playing)
    {
        foreach (var (section, key, value) in new[]
        {
            ("UI", "SettingsVersion", "1"),
            ("UI", "SetupWizardIncomplete", "false"),
            ("UI", "StartFullscreen", "false"),
            ("UI", "DoubleClickTogglesFullscreen", "false"),
            // EmulaGames closes the session with its own button.
            ("UI", "ConfirmShutdown", playing ? "false" : "true"),
            ("UI", "RenderToSeparateWindow", "false"),
            ("UI", "HideMainWindowWhenRunning", "false"),
            ("AutoUpdater", "CheckAtStartup", "false"),
            ("Folders", "Bios", "bios"),
            ("Filenames", "BIOS", settings.Ps2BiosFile),
        }) ini = SetSetting(ini, section, key, value);
        ini = Pcsx2Controls.AddDefaults(ini);
        if (!Regex.IsMatch(ini, @"^\[GameList\][\t ]*\r?$", RegexOptions.Multiline)) ini += "\r\n[GameList]\r\n";
        return new Regex(GameListSection, RegexOptions.Multiline).Replace(ini, match =>
        {
            var retained = Regex.Replace(match.Groups[1].Value, @"^[\t ]*(?:Paths|RecursivePaths)[\t ]*=.*(?:\n|\z)", "", RegexOptions.Multiline);
            var paths = ConsoleCatalog.GameDirectories(settings, Platforms.Ps2).Select(path => "RecursivePaths = " + path + "\r\n");
            return "[GameList]\r\n" + string.Concat(paths) + retained;
        }, 1);
    }

    // The bundled program has its own folder and finds the profile through an argument.
    private static Installation InstallBundled(string data, string profile, BundledEmulator bundled)
    {
        const string executable = "pcsx2-qt.exe";
        // Another version of PCSX2 may have created these files, and an older one may not read them after this.
        if (!bundled.IsInstalled(data, executable))
            foreach (var folder in new[] { "memcards", "inis" })
                Files.SyncFolder(Path.Combine(profile, folder), Path.Combine(data, "pcsx2-backup-" + bundled.Version, folder));
        var program = bundled.Install(data, executable);
        RemoveCopy(profile);
        return new(program, Paths.Directory(program));
    }

    // Deletes only the program that CopyExternal placed in the profile.
    private static void RemoveCopy(string profile)
    {
        var marker = Path.Combine(profile, "portable.ini");
        if (!File.Exists(marker)) return;
        try
        {
            foreach (var folder in ProgramFolders.Select(name => Path.Combine(profile, name)).Where(Directory.Exists)) Directory.Delete(folder, true);
            foreach (var entry in Files.Read(profile).Where(entry => entry.IsFile && Regex.IsMatch(entry.Name, @"\.(?:dll|exe)\z|^qt\.conf\z", Names)))
                File.Delete(entry.Path);
            File.Delete(marker);
        }
        catch (Exception error) when (Files.IsAccessError(error)) { /* These files are only unused, and the next session tries again. */ }
    }

    private static Installation CopyExternal(string profile, Settings settings)
    {
        var source = Paths.Directory(settings.Ps2Executable);
        var executable = Path.Combine(profile, Path.GetFileName(settings.Ps2Executable));
        Directory.CreateDirectory(profile);
        // PCSX2 2.3.455 selects its portable data directory from the executable location.
        foreach (var entry in Files.Read(source).Where(entry => entry.IsFile && Regex.IsMatch(entry.Name, @"\.dll\z|^qt\.conf\z", Names)))
            Files.CopyNewer(entry.Path, Path.Combine(profile, entry.Name));
        Files.CopyNewer(settings.Ps2Executable, executable);
        foreach (var resource in ProgramFolders)
            Files.SyncFolder(Path.Combine(source, resource), Path.Combine(profile, resource));
        File.WriteAllText(Path.Combine(profile, "portable.ini"), "");
        return new(executable, profile);
    }

    public static Installation Prepare(string data, Settings settings, GeneralChoices choices, IReadOnlyList<BiosOption> options, bool playing, BundledEmulator? bundled)
    {
        var profile = Path.Combine(data, "pcsx2");
        var biosFolder = Path.Combine(profile, "bios");
        var iniFolder = Path.Combine(profile, "inis");
        var installation = bundled is null ? CopyExternal(profile, settings) : InstallBundled(data, profile, bundled);
        Directory.CreateDirectory(biosFolder);
        Directory.CreateDirectory(iniFolder);

        var images = new HashSet<string>(options.Select(option => option.File), StringComparer.OrdinalIgnoreCase);
        var stems = new HashSet<string>(options.Select(option => Paths.Stem(option.File)), StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Files.Read(settings.Ps2BiosDirectory).Where(entry => entry.IsFile))
        {
            var target = Path.Combine(biosFolder, entry.Name);
            if (images.Contains(entry.Name) || Regex.IsMatch(entry.Name, @"^rom[12]\.bin\z", Names)) Files.CopyNewer(entry.Path, target);
            // The console changes these files, so an existing copy keeps what belongs to this profile.
            else if (Regex.IsMatch(entry.Name, @".\.(?:nvm|mec|erom|rom[12])\z", Names) && stems.Contains(Paths.Stem(entry.Name)))
                Files.CopyNew(entry.Path, target);
        }

        var iniPath = Path.Combine(iniFolder, "PCSX2.ini");
        var ini = Configure(Files.ReadOptional(iniPath, Files.Utf8) ?? "", settings, playing);
        GeneralOptions.Apply(data, Platforms.Ps2, "", choices, option =>
        {
            var (section, name) = GeneralOptions.Split(option);
            return GetSetting(ini, section, name);
        }, changes =>
        {
            foreach (var change in changes)
            {
                var (section, name) = GeneralOptions.Split(change.Key);
                ini = SetSetting(ini, section, name, change.Value);
            }
        });
        ini = HotkeyOptions.ApplyIni(data, Platforms.Ps2, "", settings, ini);
        Files.WriteAtomic(iniPath, ini);
        return installation;
    }
}
