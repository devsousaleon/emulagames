using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

// Writes the choices that are common to the consoles with the names and the values of each emulator.
internal static class GeneralOptions
{
    // The section and the name of each option, with the value that the emulator uses when its file does not have it.
    private static readonly Dictionary<string, (string Volume, string? Muted, string Stretch, string Vsync, Dictionary<string, string> Defaults)> Names = new()
    {
        [Platforms.Ps2] = ("SPU2/Output/StandardVolume", "SPU2/Output/OutputMuted", "EmuCore/GS/AspectRatio", "EmuCore/GS/VsyncEnable", new()
        {
            ["SPU2/Output/StandardVolume"] = "100", ["SPU2/Output/OutputMuted"] = "false", ["EmuCore/GS/AspectRatio"] = "Auto 4:3/3:2", ["EmuCore/GS/VsyncEnable"] = "false",
        }),
        // RPCS3 has no option to start without sound, so the volume does it.
        [Platforms.Ps3] = ("Audio/Master Volume", null, "Video/Stretch To Display Area", "Video/VSync Mode", new()
        {
            ["Audio/Master Volume"] = "100", ["Video/Stretch To Display Area"] = "false", ["Video/VSync Mode"] = "Disabled",
        }),
        [Platforms.Snes] = ("Audio/Volume", "Audio/Mute", "Video/Output", "Video/Blocking", []),
    };

    internal static Dictionary<string, string> Wanted(string console, GeneralChoices choices)
    {
        var names = Names[console];
        var wanted = new Dictionary<string, string>();
        if (choices.Volume is { } volume)
            wanted[names.Volume] = console == Platforms.Snes ? (volume / 100.0).ToString("0.0#", CultureInfo.InvariantCulture) : volume.ToString(CultureInfo.InvariantCulture);
        if (choices.Muted is { } muted)
        {
            if (names.Muted is not null) wanted[names.Muted] = muted ? "true" : "false";
            else if (muted) wanted[names.Volume] = "0";
        }
        if (choices.Stretch is { } stretch)
            wanted[names.Stretch] = console switch
            {
                Platforms.Ps2 => stretch ? "Stretch" : "Auto 4:3/3:2",
                Platforms.Ps3 => stretch ? "true" : "false",
                _ => stretch ? "Stretch" : "Scale",
            };
        if (choices.Vsync is { } vsync) wanted[names.Vsync] = console == Platforms.Ps3 ? vsync ? "Full" : "Disabled" : vsync ? "true" : "false";
        return wanted;
    }

    // Remembers the values that the emulator had, which return when the user gives up a choice.
    public static void Apply(string data, string console, string installation, Settings settings, Func<string, string?> read, Action<IReadOnlyDictionary<string, string>> write)
    {
        var file = Path.Combine(data, "general-originals.json");
        var saved = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(Files.ReadOptional(file, Files.Utf8) ?? "{}")!;
        var key = console + "|" + installation.ToLowerInvariant();
        var originals = saved.TryGetValue(key, out var known) ? known : [];
        var changes = Wanted(console, settings.Choices(console));
        var added = changes.Keys.Where(name => !originals.ContainsKey(name)).ToList();
        var restored = originals.Keys.Where(name => !changes.ContainsKey(name)).ToList();
        foreach (var name in added) originals[name] = read(name) ?? Names[console].Defaults[name];
        foreach (var name in restored) changes[name] = originals[name];
        if (changes.Count == 0) return;

        // An interruption before the write leaves the original values known.
        if (added.Count > 0) Save();
        write(changes);
        foreach (var name in restored) originals.Remove(name);
        if (restored.Count > 0) Save();

        void Save()
        {
            saved[key] = originals;
            Directory.CreateDirectory(data);
            Files.WriteAtomic(file, JsonSerializer.Serialize(saved));
        }
    }

    public static (string Section, string Name) Split(string option)
    {
        var separator = option.LastIndexOf('/');
        return (option.Substring(0, separator), option.Substring(separator + 1));
    }

    // RPCS3 writes each option two spaces inside its section. Other lines stay as they are.
    private static (List<string> Lines, int Section, int Index) Find(string contents, string option)
    {
        var (section, name) = Split(option);
        var lines = Regex.Split(contents, @"\r?\n").ToList();
        var start = lines.FindIndex(line => line.TrimEnd() == section + ":");
        if (start < 0) return (lines, -1, -1);
        var end = lines.FindIndex(start + 1, line => line.Length > 0 && !char.IsWhiteSpace(line[0]));
        if (end < 0) end = lines.Count;
        return (lines, start, lines.FindIndex(start + 1, end - start - 1, line => line.StartsWith("  " + name + ":", StringComparison.Ordinal)));
    }

    public static string? GetYaml(string contents, string option)
    {
        var (lines, _, index) = Find(contents, option);
        return index < 0 ? null : lines[index].Substring(lines[index].IndexOf(':') + 1).Trim();
    }

    public static string SetYaml(string contents, string option, string value)
    {
        var (section, name) = Split(option);
        var (lines, start, index) = Find(contents, option);
        var row = "  " + name + ": " + value;
        if (index >= 0) lines[index] = row;
        else if (start >= 0) lines.Insert(start + 1, row);
        else lines.InsertRange(0, [section + ":", row]);
        return string.Join("\n", lines);
    }
}
