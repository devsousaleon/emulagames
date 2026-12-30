using System.Text.RegularExpressions;

namespace EmulaGames.Infrastructure.Consoles;

internal static class CueSheet
{
    private const int Limit = 1024 * 1024;

    // Returns the files that hold only audio tracks. They belong to a disc image but cannot boot on their own.
    public static IEnumerable<string> AudioTrackFiles(string path)
    {
        string sheet;
        try
        {
            if (new FileInfo(path).Length > Limit) return [];
            sheet = File.ReadAllText(path);
        }
        // Without a readable sheet, every image in the folder stays visible.
        catch (Exception error) when (Files.IsAccessError(error)) { return []; }

        var files = new List<(string Name, List<string> Tracks)>();
        foreach (var line in sheet.Split('\n'))
        {
            var file = Regex.Match(line, @"^\s*FILE\s+(?:""([^""]+)""|(\S+))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (file.Success) files.Add((file.Groups[1].Success ? file.Groups[1].Value : file.Groups[2].Value, []));
            var track = Regex.Match(line, @"^\s*TRACK\s+[0-9]+\s+(\S+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (track.Success && files.Count > 0) files[files.Count - 1].Tracks.Add(track.Groups[1].Value.ToUpperInvariant());
        }
        return files.Where(file => file.Tracks.Count > 0 && file.Tracks.All(track => track == "AUDIO")).Select(file => file.Name);
    }
}
