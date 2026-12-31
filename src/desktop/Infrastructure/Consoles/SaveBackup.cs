using System.IO.Compression;
using System.Text.RegularExpressions;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

internal sealed record SaveBackupResult(string File, IReadOnlyList<string> Consoles);

// A single file with what the games of the three consoles saved. The states stay out, because another version of an emulator may not open them.
internal static class SaveBackup
{
    private const string Marker = "emulagames-saves.txt";

    // The parts of the name of a folder or file that belongs to a single save, and always replaces the previous one as a whole.
    private static readonly Dictionary<string, int> Parts = new() { [Platforms.Ps2] = 1, [Platforms.Snes] = 1, [Platforms.Ps3] = 3 };

    private static string Root(string console, string data, string ps3Folder) => console switch
    {
        Platforms.Ps2 => Path.Combine(data, "pcsx2", "memcards"),
        Platforms.Snes => Path.Combine(data, "ares", "saves", "Super Famicom"),
        _ => Path.Combine(ps3Folder, "dev_hdd0", "home"),
    };

    private static bool Includes(string console, string name) => console switch
    {
        Platforms.Snes => !Regex.IsMatch(name, @"\.(?:bs[1-9u]|blu)\z"),
        // The rest of this folder has the licenses of the installed games.
        Platforms.Ps3 => Regex.IsMatch(name, @"^[^/]+/(?:savedata|trophy)/[^/]+/"),
        _ => true,
    };

    private static IEnumerable<(string Name, string Path)> FilesOf(string folder, string prefix = "")
    {
        foreach (var entry in Files.Listing(folder))
        {
            if (entry.IsFile) yield return (prefix + entry.Name, entry.Path);
            if (!entry.IsDirectory) continue;
            foreach (var inside in FilesOf(entry.Path, prefix + entry.Name + "/")) yield return inside;
        }
    }

    public static SaveBackupResult? Create(string data, string ps3Folder, string target)
    {
        var files = Platforms.Consoles.SelectMany(console => FilesOf(Root(console, data, ps3Folder))
            .Where(file => Includes(console, file.Name)).Select(file => (Console: console, file.Name, file.Path))).ToList();
        if (files.Count == 0) return null;
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        var temporary = target + ".tmp";
        try
        {
            using (var archive = new ZipArchive(File.Create(temporary), ZipArchiveMode.Create))
            {
                using (var marker = new StreamWriter(archive.CreateEntry(Marker).Open())) marker.Write("1");
                foreach (var file in files) archive.CreateEntryFromFile(file.Path, file.Console + "/" + file.Name);
            }
            Files.Replace(temporary, target);
        }
        finally { File.Delete(temporary); }
        return new(target, [.. files.Select(file => file.Console).Distinct()]);
    }

    // The previous saves go to another backup, which may also be restored.
    public static SaveBackupResult Restore(string data, string ps3Folder, string source)
    {
        using var archive = Open(source);
        var entries = new List<(ZipArchiveEntry Entry, string Console, string Target)>();
        foreach (var entry in archive.Entries.Where(entry => entry.Name.Length > 0 && entry.FullName != Marker))
        {
            var parts = entry.FullName.Split('/');
            if (!Parts.TryGetValue(parts[0], out var length)) throw Invalid();
            var root = Path.GetFullPath(Root(parts[0], data, ps3Folder));
            // The file may come from anywhere, so nothing may leave the folder of the saves.
            if (parts.Length <= length || parts.Any(part => part.Trim('.', ' ').Length == 0 || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                || !Includes(parts[0], entry.FullName.Substring(parts[0].Length + 1))) throw Invalid();
            entries.Add((entry, parts[0], Path.Combine([root, .. parts.Skip(1)])));
        }
        if (entries.Count == 0) throw Invalid();

        var previous = Path.Combine(data, "backups", "saves-antes-de-restaurar.zip");
        if (string.Equals(Path.GetFullPath(source), previous, StringComparison.OrdinalIgnoreCase)) previous = Path.Combine(data, "backups", "saves-antes-de-desfazer.zip");
        Create(data, ps3Folder, previous);
        foreach (var (console, unit) in entries.Select(item => (item.Console, string.Join("\\", item.Entry.FullName.Split('/').Skip(1).Take(Parts[item.Console])))).Distinct())
        {
            var current = Path.Combine(Root(console, data, ps3Folder), unit);
            if (Directory.Exists(current)) Directory.Delete(current, true);
            else if (File.Exists(current)) File.Delete(current);
        }
        foreach (var (entry, _, target) in entries)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            entry.ExtractToFile(target, true);
        }
        return new(previous, [.. entries.Select(item => item.Console).Distinct()]);
    }

    private static InvalidOperationException Invalid() => new("Este arquivo não é um backup de saves do EmulaGames.");

    private static ZipArchive Open(string source)
    {
        ZipArchive archive;
        try { archive = ZipFile.OpenRead(source); }
        catch (InvalidDataException) { throw Invalid(); }
        if (archive.GetEntry(Marker) is not null) return archive;
        archive.Dispose();
        throw Invalid();
    }
}
