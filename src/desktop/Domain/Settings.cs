namespace EmulaGames.Domain;

internal sealed record BiosOption(string File, string Label);

internal sealed record PlayRecord(long LastPlayed, long Seconds);

internal sealed record Settings
{
    public string Ps2Executable { get; init; } = "";
    public string Ps2BiosDirectory { get; init; } = "";
    public string Ps2BiosFile { get; init; } = "";
    public string Ps3Executable { get; init; } = "";
    public string SnesExecutable { get; init; } = "";
    public IReadOnlyDictionary<string, IReadOnlyList<string>> GameDirectories { get; init; } =
        Platforms.All.ToDictionary(id => id, _ => (IReadOnlyList<string>)[]);
    public IReadOnlyDictionary<string, string> PcExecutables { get; init; } = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, string> GameDisplayModes { get; init; } = new Dictionary<string, string>();
    public IReadOnlyList<string> Favorites { get; init; } = [];
    public IReadOnlyDictionary<string, PlayRecord> PlayStats { get; init; } = new Dictionary<string, PlayRecord>();

    public string Executable(string console) => console switch
    {
        Platforms.Ps2 => Ps2Executable,
        Platforms.Ps3 => Ps3Executable,
        Platforms.Snes => SnesExecutable,
        _ => throw new ArgumentOutOfRangeException(nameof(console)),
    };

    public Settings WithDirectories(string platform, IReadOnlyList<string> directories)
    {
        var changed = GameDirectories.ToDictionary(entry => entry.Key, entry => entry.Value);
        changed[platform] = directories;
        return this with { GameDirectories = changed };
    }
}
