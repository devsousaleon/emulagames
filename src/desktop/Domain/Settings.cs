namespace EmulaGames.Domain;

internal sealed record BiosOption(string File, string Label);

internal sealed record PlayRecord(long LastPlayed, long Seconds);

internal static class StartModes
{
    public const string Desktop = "desktop", Tv = "tv", Auto = "auto";
    public static readonly IReadOnlyList<string> All = [Desktop, Tv, Auto];
}

internal sealed record Settings
{
    public string StartMode { get; init; } = StartModes.Desktop;
    public string Ps2Executable { get; init; } = "";
    // Uses the executable above even when EmulaGames has its own PCSX2.
    public bool Ps2External { get; init; }
    public string Ps2BiosDirectory { get; init; } = "";
    public string Ps2BiosFile { get; init; } = "";
    public string Ps3Executable { get; init; } = "";
    public bool Ps3External { get; init; }
    public IReadOnlyDictionary<string, IReadOnlyList<string>> GameDirectories { get; init; } =
        Platforms.All.ToDictionary(id => id, _ => (IReadOnlyList<string>)[]);
    public IReadOnlyDictionary<string, string> PcExecutables { get; init; } = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, string> GameDisplayModes { get; init; } = new Dictionary<string, string>();
    public IReadOnlyList<string> Favorites { get; init; } = [];
    public IReadOnlyDictionary<string, PlayRecord> PlayStats { get; init; } = new Dictionary<string, PlayRecord>();

    // ares only comes with EmulaGames, so the Super Nintendo has no path to choose.
    public string? Executable(string console) => console switch
    {
        Platforms.Ps2 => Ps2Executable,
        Platforms.Ps3 => Ps3Executable,
        Platforms.Snes => null,
        _ => throw new ArgumentOutOfRangeException(nameof(console)),
    };

    // The second argument has the version of each emulator that comes with EmulaGames.
    public bool UsesBundled(string console, IReadOnlyDictionary<string, string> bundled) => !IsExternal(console) && bundled.ContainsKey(console);

    public bool IsExternal(string console) => console == Platforms.Ps2 && Ps2External || console == Platforms.Ps3 && Ps3External;

    public Settings WithBundled(string console) => console switch
    {
        Platforms.Ps2 => this with { Ps2External = false },
        Platforms.Ps3 => this with { Ps3External = false },
        _ => throw new ArgumentException("Console inválido."),
    };

    public Settings WithDirectories(string platform, IReadOnlyList<string> directories)
    {
        var changed = GameDirectories.ToDictionary(entry => entry.Key, entry => entry.Value);
        changed[platform] = directories;
        return this with { GameDirectories = changed };
    }
}
