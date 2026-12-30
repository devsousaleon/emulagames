using System.Globalization;
using System.Text.RegularExpressions;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

// Writes the choices that are common to the consoles with the names and the values of each emulator.
internal static class GeneralOptions
{
    // The section and the name of each option.
    private static readonly Dictionary<string, (string Volume, string? Muted, string Stretch, string Vsync, string Pause)> Names = new()
    {
        [Platforms.Ps2] = ("SPU2/Output/StandardVolume", "SPU2/Output/OutputMuted", "EmuCore/GS/AspectRatio", "EmuCore/GS/VsyncEnable", "UI/PauseOnFocusLoss"),
        // RPCS3 has no option to start without sound, so the volume does it.
        [Platforms.Ps3] = ("Audio/Master Volume", null, "Video/Stretch To Display Area", "Video/VSync Mode", "Miscellaneous/Pause emulation on RPCS3 focus loss"),
        [Platforms.Snes] = ("Audio/Volume", "Audio/Mute", "Video/Output", "Video/Blocking", "Input/Defocus"),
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
        // ares ignores the commands instead, while another program is in use.
        if (choices.PauseUnfocused is { } pause) wanted[names.Pause] = console == Platforms.Snes ? pause ? "Pause" : "Block" : pause ? "true" : "false";
        if (console == Platforms.Ps2)
        {
            if (choices.Resolution is { } resolution) wanted["EmuCore/GS/upscale_multiplier"] = (resolution / 100.0).ToString(CultureInfo.InvariantCulture);
            if (choices.TextureFilter is { } filter) wanted["EmuCore/GS/MaxAnisotropy"] = filter.ToString(CultureInfo.InvariantCulture);
            if (choices.ShowFps is { } fps) wanted["EmuCore/GS/OsdShowFPS"] = fps ? "true" : "false";
            if (choices.Sharpen is { } sharpen)
            {
                // 1 only sharpens, without changing the size chosen for the image.
                wanted["EmuCore/GS/CASMode"] = sharpen ? "1" : "0";
                if (sharpen) wanted["EmuCore/GS/CASSharpness"] = "50";
            }
        }
        else if (console == Platforms.Ps3)
        {
            if (choices.Resolution is { } resolution) wanted["Video/Resolution Scale"] = resolution.ToString(CultureInfo.InvariantCulture);
            if (choices.TextureFilter is { } filter) wanted["Video/Anisotropic Filter Override"] = filter.ToString(CultureInfo.InvariantCulture);
            if (choices.ShowFps is { } fps) wanted["Video/Performance Overlay/Enabled"] = fps ? "true" : "false";
            // The other levels also show the use of the processor and of the video card.
            if (choices.ShowFps == true) wanted["Video/Performance Overlay/Detail level"] = "Minimal";
            if (choices.Sharpen is { } sharpen)
            {
                // RPCS3 only sharpens while it enlarges the image to the size of the window.
                wanted["Video/Output Scaling Mode"] = sharpen ? "FidelityFX Super Resolution" : "Bilinear";
                if (sharpen) wanted["Video/FidelityFX CAS Sharpening Intensity"] = "50";
            }
        }
        return wanted;
    }

    public static void Apply(string data, string console, string installation, Settings settings, Func<string, string?> read, Action<IReadOnlyDictionary<string, string?>> write) =>
        OriginalValues.Apply(Path.Combine(data, "general-originals.json"), console + "|" + installation.ToLowerInvariant(),
            _ => Wanted(console, settings.Choices(console)).ToDictionary(item => item.Key, item => (string?)item.Value), read, write);

    public static (string Section, string Name) Split(string option)
    {
        var separator = option.LastIndexOf('/');
        return (option.Substring(0, separator), option.Substring(separator + 1));
    }

    // RPCS3 writes each level of the path with two more spaces. Other lines stay as they are.
    // Without the option, the index is where the missing levels go.
    private static (List<string> Lines, int Index, int Found) Find(string contents, string[] path)
    {
        var lines = Regex.Split(contents, @"\r?\n").ToList();
        int start = 0, end = lines.Count;
        for (var level = 0; ; level++)
        {
            var indent = new string(' ', level * 2);
            var index = lines.FindIndex(start, end - start, line => line.StartsWith(indent + path[level] + ":", StringComparison.Ordinal));
            if (index < 0) return (lines, start, level);
            if (level == path.Length - 1) return (lines, index, path.Length);
            start = index + 1;
            var next = lines.FindIndex(start, end - start, line => line.Trim().Length > 0 && !line.StartsWith(indent + "  ", StringComparison.Ordinal));
            if (next >= 0) end = next;
        }
    }

    public static string? GetYaml(string contents, string option)
    {
        var path = option.Split('/');
        var (lines, index, found) = Find(contents, path);
        return found < path.Length ? null : lines[index].Substring(lines[index].IndexOf(':') + 1).Trim();
    }

    public static string SetYaml(string contents, string option, string? value)
    {
        var path = option.Split('/');
        var (lines, index, found) = Find(contents, path);
        if (found == path.Length)
        {
            found--;
            lines.RemoveAt(index);
        }
        if (value is null)
        {
            // A level that became empty goes too.
            for (; found > 0 && index > 0 && lines[index - 1] == new string(' ', (found - 1) * 2) + path[found - 1] + ":"
                && (index == lines.Count || !lines[index].StartsWith(new string(' ', found * 2), StringComparison.Ordinal)); found--) lines.RemoveAt(--index);
            return string.Join("\n", lines);
        }
        lines.InsertRange(index, path.Skip(found).Select((name, offset) =>
            new string(' ', (found + offset) * 2) + name + ":" + (found + offset == path.Length - 1 ? " " + value : "")));
        return string.Join("\n", lines);
    }
}
