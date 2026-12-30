using System.Text.RegularExpressions;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

// Writes the shortcuts that are common to the consoles with the names of each emulator.
internal static class HotkeyOptions
{
    private const string Ps3Recording = "game_window_toggle_recording";

    // In the order of Hotkeys.Values.
    private static readonly Dictionary<string, string[]> Names = new()
    {
        [Platforms.Ps2] = ["SaveStateToSlot", "LoadStateFromSlot", "TogglePause", "ResetVM", "Screenshot", "Mute", "DecreaseVolume", "IncreaseVolume"],
        // The first saved state of RPCS3 is the most recent one.
        [Platforms.Ps3] = ["game_window_savestate", "game_window_savestate_1", "game_window_pause_play", "game_window_restart", "game_window_screenshot",
            "gw_mute_unmute", "gw_volume_down", "gw_volume_up"],
        [Platforms.Snes] = ["SaveState", "LoadState", "PauseEmulation", "ResetSystem", "CaptureScreenshot", "MuteAudio", "DecreaseAudio", "IncreaseAudio"],
    };

    // ares numbers the function keys from one, after Escape.
    private static string Format(string console, string key) =>
        console == Platforms.Ps2 ? "Keyboard/" + key : console == Platforms.Ps3 ? key : "0x1/0/" + key.Substring(1);

    // The entries are the shortcuts that the emulator has now. The ones that use a chosen key lose it.
    internal static Dictionary<string, string?> Wanted(string console, Hotkeys hotkeys, IReadOnlyDictionary<string, string> entries, IReadOnlyDictionary<string, string?> originals)
    {
        var chosen = hotkeys.Enabled ? hotkeys.Values().ToList() : [];
        // The controller only saves and loads, so the other shortcuts stay as they are.
        if (hotkeys.StateKeys() is var (save, load)) chosen = [save, load, .. chosen.Skip(2)];
        if (chosen.Count == 0) return [];
        var keys = chosen.Select(key => key is null ? "" : Format(console, key)).ToList();
        var wanted = Names[console].Take(keys.Count).Select((name, index) => (name, index)).ToDictionary(item => item.name, item => (string?)keys[item.index]);
        foreach (var name in entries.Keys.Union(originals.Keys).Where(name => !wanted.ContainsKey(name)).ToList())
        {
            var value = originals.TryGetValue(name, out var original) ? original : entries[name];
            if (value is not null && value.Split('\n', ';').Any(input => input.Length > 0 && keys.Contains(input))) wanted[name] = "";
        }
        // RPCS3 records the game with F11, which EmulaGames uses for the fullscreen.
        if (console == Platforms.Ps3)
        {
            var recording = originals.TryGetValue(Ps3Recording, out var original) ? original : entries.TryGetValue(Ps3Recording, out var current) ? current : null;
            if (recording is null or "F11") wanted[Ps3Recording] = "";
        }
        return wanted;
    }

    public static string ApplyIni(string data, string console, string installation, Settings settings, string ini)
    {
        var section = console == Platforms.Ps2 ? "Hotkeys" : "Shortcuts";
        OriginalValues.Apply(Path.Combine(data, "hotkey-originals.json"), console + "|" + installation.ToLowerInvariant(),
            originals => Wanted(console, settings.Hotkeys, Entries(ini), originals), name => Pcsx2.GetSetting(ini, section, name),
            changes => ini = changes.Aggregate(ini, (text, change) => Pcsx2.SetSetting(text, section, change.Key, change.Value)));
        return ini;

        Dictionary<string, string> Entries(string text) => Regex.Split(text, @"\r?\n").SkipWhile(line => line.Trim() != "[" + section + "]").Skip(1)
            .TakeWhile(line => !line.StartsWith("[")).Where(line => line.Contains('=')).Select(line => line.Split('=')[0].Trim()).Distinct()
            .ToDictionary(name => name, name => Pcsx2.GetSetting(text, section, name)!);
    }

    // ares returns to the values of its own file when it closes.
    public static IEnumerable<KeyValuePair<string, string>> ForAres(Settings settings, string bml)
    {
        var entries = Regex.Split(bml, @"\r?\n").SkipWhile(line => line.TrimEnd() != "Hotkey").Skip(1).TakeWhile(line => line.StartsWith("  "))
            .Select(line => line.Split([':'], 2)).Where(parts => parts.Length == 2).GroupBy(parts => parts[0].Trim())
            .ToDictionary(group => group.Key, group => group.First()[1].Trim());
        return Wanted(Platforms.Snes, settings.Hotkeys, entries, new Dictionary<string, string?>()).Select(item => new KeyValuePair<string, string>("Hotkey/" + item.Key, item.Value ?? ""));
    }
}
