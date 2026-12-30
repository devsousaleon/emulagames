namespace EmulaGames.Domain;

internal static class Platforms
{
    public const string Ps2 = "ps2", Ps3 = "ps3", Snes = "snes", Pc = "pc";
    public static readonly IReadOnlyList<string> Consoles = [Ps2, Ps3, Snes];
    public static readonly IReadOnlyList<string> All = [Ps2, Ps3, Snes, Pc];

    public static string Emulator(string console) => console switch
    {
        Ps2 => "PCSX2",
        Ps3 => "RPCS3",
        Snes => "ZSNES",
        _ => throw new ArgumentOutOfRangeException(nameof(console)),
    };
}

internal abstract record LibraryGame
{
    public required string Id { get; init; }
    public required string Console { get; init; }
    public required string Name { get; init; }
    public required string Path { get; init; }
}

internal sealed record NativeEntry(string Serial, string Path);

internal sealed record ConsoleGame : LibraryGame
{
    public required string Format { get; init; }
    public NativeEntry? NativeEntry { get; init; }
}

internal sealed record PcGame : LibraryGame
{
    public string? Executable { get; init; }
}
