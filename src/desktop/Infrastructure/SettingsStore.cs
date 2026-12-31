using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using EmulaGames.Domain;
using EmulaGames.Infrastructure.Consoles;
using EmulaGames.Infrastructure.Pc;

namespace EmulaGames.Infrastructure;

internal sealed class SettingsStore(string settingsFile, string home, string documents)
{
    private static readonly JsonSerializerOptions Format = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
    };

    private readonly string backupFile = settingsFile + ".bak";

    private static JsonElement? Parse(string? contents)
    {
        if (contents is null) return null;
        try
        {
            using var document = JsonDocument.Parse(contents);
            return document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.Clone() : null;
        }
        catch (JsonException) { return null; }
    }

    // Unreadable files raise an error: starting with defaults would overwrite preferences that may still be intact.
    private (JsonElement? Saved, string Notice) ReadPreferences()
    {
        var contents = Files.ReadOptional(settingsFile, Files.Utf8);
        if (contents is null) return (null, "");
        if (Parse(contents) is { } saved) return (saved, "");

        var damagedFile = settingsFile + ".corrompido-" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        File.Move(settingsFile, damagedFile);
        JsonElement? backup = null;
        try { backup = Parse(Files.ReadOptional(backupFile, Files.Utf8)); }
        catch (Exception error) when (Files.IsAccessError(error)) { }
        if (backup is not null) File.Copy(backupFile, settingsFile);
        return (backup, "O arquivo de configurações estava danificado. " + (backup is not null
            ? "A última cópia de segurança foi restaurada." : "O EmulaGames voltou às configurações padrão.")
            + " O arquivo danificado foi guardado em " + damagedFile + ".");
    }

    public (Settings Settings, string Notice) Load()
    {
        var files = Path.Combine(home, "Desktop", "Arquivos");
        var defaults = new Settings
        {
            Ps2Executable = Path.Combine(files, "emulador ps2", "PlayStation 2", "pcsx2-qt.exe"),
            Ps2BiosDirectory = Path.Combine(files, "emulador ps2", "BIOS"),
            Ps2BiosFile = "scph39001.bin",
            Ps3Executable = Path.Combine(files, "emulador ps3", "rpcs3.exe"),
        }.WithDirectories(Platforms.Ps2, Pcsx2.LegacyDirectories(documents));
        var (preferences, notice) = ReadPreferences();
        return (preferences is { } saved ? Restore(defaults, saved) : defaults, notice);
    }

    // Each value is checked on its own, so an invalid one does not discard the others.
    private static Settings Restore(Settings defaults, JsonElement saved)
    {
        string AbsolutePath(string key, string fallback) => Text(saved, key) is { } path && Paths.IsAbsolute(path) ? path : fallback;
        bool Flag(string key) => saved.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.True;

        var settings = defaults with
        {
            StartMode = Text(saved, "startMode") is { } mode && StartModes.All.Contains(mode) ? mode : defaults.StartMode,
            Ps2Executable = AbsolutePath("ps2Executable", defaults.Ps2Executable),
            Ps2External = Flag("ps2External"),
            Ps2BiosDirectory = AbsolutePath("ps2BiosDirectory", defaults.Ps2BiosDirectory),
            Ps2BiosFile = Text(saved, "ps2BiosFile") is { } bios && bios.IndexOfAny(['\\', '/', ':']) < 0 ? bios : defaults.Ps2BiosFile,
            Ps3Executable = AbsolutePath("ps3Executable", defaults.Ps3Executable),
            Ps3External = Flag("ps3External"),
            PcExecutables = Members(saved, "pcExecutables")
                .Where(entry => entry.Value.ValueKind == JsonValueKind.String && Paths.IsAbsolute(entry.Value.GetString()!)
                    && PcCatalog.IsWindowsExecutable(entry.Value.GetString()!))
                .ToDictionary(entry => entry.Key, entry => entry.Value.GetString()!),
            GameDisplayModes = Members(saved, "gameDisplayModes")
                .Where(entry => entry.Value.ValueKind == JsonValueKind.String && DisplayModes.All.Contains(entry.Value.GetString()))
                .ToDictionary(entry => entry.Key, entry => entry.Value.GetString()!),
            General = Choices(saved, "general"),
            ConsoleGeneral = saved.TryGetProperty("consoleGeneral", out var own) && own.ValueKind == JsonValueKind.Object
                ? Platforms.Consoles.Where(id => own.TryGetProperty(id, out _)).ToDictionary(id => id, id => Choices(own, id)) : defaults.ConsoleGeneral,
            GameGeneral = Members(saved, "gameGeneral").Keys.ToDictionary(id => id, id => Choices(saved.GetProperty("gameGeneral"), id)),
            Hotkeys = Hotkeys(saved),
            Favorites = [.. Strings(saved, "favorites").Where(IsGameId).Distinct()],
            PlayStats = Members(saved, "playStats")
                .Select(entry => (entry.Key, Record: Record(entry.Value)))
                .Where(entry => entry.Record is not null)
                .ToDictionary(entry => entry.Key, entry => entry.Record!),
        };
        if (saved.TryGetProperty("gameDirectories", out var directories) && directories.ValueKind == JsonValueKind.Object)
        {
            foreach (var id in Platforms.All)
            {
                if (!directories.TryGetProperty(id, out var list) || list.ValueKind != JsonValueKind.Array) continue;
                settings = settings.WithDirectories(id, [.. Strings(directories, id).Where(Paths.IsAbsolute)]);
            }
        }
        return settings;
    }

    private static Hotkeys Hotkeys(JsonElement saved)
    {
        try
        {
            if (saved.TryGetProperty("hotkeys", out var value) && value.Deserialize<Hotkeys>(Format) is { } hotkeys && hotkeys.IsValid()) return hotkeys;
        }
        catch (JsonException) { }
        return new();
    }

    private static GeneralChoices Choices(JsonElement parent, string key)
    {
        if (!parent.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.Object) return new();
        return new GeneralChoices
        {
            Volume = Number("volume"), Muted = Flag("muted"), Stretch = Flag("stretch"), Vsync = Flag("vsync"), PauseUnfocused = Flag("pauseUnfocused"),
            Resolution = Number("resolution"), TextureFilter = Number("textureFilter"), ShowFps = Flag("showFps"), Sharpen = Flag("sharpen"),
            ScreenFilter = Text(value, "screenFilter"),
        }.Valid();

        int? Number(string name) =>
            value.TryGetProperty(name, out var item) && item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out var number) ? number : null;

        bool? Flag(string name) =>
            value.TryGetProperty(name, out var item) && item.ValueKind is JsonValueKind.True or JsonValueKind.False ? item.GetBoolean() : null;
    }

    private static bool IsGameId(string id) => Regex.IsMatch(id, @"^[0-9a-f]{24}\z");

    private static string? Text(JsonElement parent, string key) =>
        parent.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static IEnumerable<string> Strings(JsonElement parent, string key) =>
        parent.TryGetProperty(key, out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!) : [];

    private static Dictionary<string, JsonElement> Members(JsonElement parent, string key)
    {
        var members = new Dictionary<string, JsonElement>();
        if (!parent.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.Object) return members;
        foreach (var member in value.EnumerateObject().Where(member => IsGameId(member.Name))) members[member.Name] = member.Value;
        return members;
    }

    private static PlayRecord? Record(JsonElement value)
    {
        return Number("lastPlayed") is { } lastPlayed && Number("seconds") is >= 0 and var seconds
            ? new((long)lastPlayed, (long)Math.Round(seconds, MidpointRounding.AwayFromZero)) : null;

        double? Number(string key) =>
            value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out var item) && item.ValueKind == JsonValueKind.Number
                && item.TryGetDouble(out var number) && Math.Abs(number) < 1e15 ? number : null;
    }

    public void Save(Settings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(settingsFile));
        var temporary = settingsFile + ".tmp";
        using (var output = File.Create(temporary))
        {
            JsonSerializer.Serialize(output, settings, Format);
            output.Flush(true);
        }
        try { if (File.Exists(settingsFile)) File.Copy(settingsFile, backupFile, true); }
        catch (Exception error) when (Files.IsAccessError(error)) { /* The previous copy stays valid. */ }
        Files.Replace(temporary, settingsFile);
    }
}
