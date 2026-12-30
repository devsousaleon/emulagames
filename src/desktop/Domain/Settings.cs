namespace EmulaGames.Domain;

internal sealed record BiosOption(string File, string Label);

internal sealed record PlayRecord(long LastPlayed, long Seconds);

internal static class StartModes
{
    public const string Desktop = "desktop", Tv = "tv", Auto = "auto";
    public static readonly IReadOnlyList<string> All = [Desktop, Tv, Auto];
}

// An empty choice keeps what comes from the level above: the choice for all the consoles, or the emulator itself.
internal sealed record GeneralChoices
{
    public const int MaximumVolume = 200;
    // Percentages of the original resolution and samples of the filter. Zero keeps the filter of the game.
    private static readonly int[] Resolutions = [100, 150, 200, 300, 400], Filters = [0, 2, 4, 8, 16];

    public int? Volume { get; init; }
    public bool? Muted { get; init; }
    public bool? Stretch { get; init; }
    public bool? Vsync { get; init; }

    // Only PS2 and PS3 have these.
    public int? Resolution { get; init; }
    public int? TextureFilter { get; init; }
    public bool? ShowFps { get; init; }

    // Discards only the values that no emulator accepts.
    public GeneralChoices Valid() => this with
    {
        Volume = Volume is >= 0 and <= MaximumVolume ? Volume : null,
        Resolution = Resolution is { } resolution && Resolutions.Contains(resolution) ? Resolution : null,
        TextureFilter = TextureFilter is { } filter && Filters.Contains(filter) ? TextureFilter : null,
    };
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
    public GeneralChoices General { get; init; } = new();
    public IReadOnlyDictionary<string, GeneralChoices> ConsoleGeneral { get; init; } = new Dictionary<string, GeneralChoices>();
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

    public GeneralChoices Choices(string console)
    {
        var own = ConsoleGeneral.TryGetValue(console, out var saved) ? saved : new();
        return new()
        {
            Volume = own.Volume ?? General.Volume, Muted = own.Muted ?? General.Muted, Stretch = own.Stretch ?? General.Stretch, Vsync = own.Vsync ?? General.Vsync,
            Resolution = own.Resolution ?? General.Resolution, ShowFps = own.ShowFps ?? General.ShowFps,
            // RPCS3 forces the filter on textures that do not accept it, and some games get wrong colors. It needs its own choice.
            TextureFilter = own.TextureFilter ?? (console == Platforms.Ps3 ? null : General.TextureFilter),
        };
    }

    // Without a console, the choices are for all of them.
    public Settings WithGeneral(string? console, GeneralChoices choices)
    {
        if (console is null) return this with { General = choices };
        var changed = ConsoleGeneral.ToDictionary(entry => entry.Key, entry => entry.Value);
        changed[console] = choices;
        return this with { ConsoleGeneral = changed };
    }

    public Settings WithDirectories(string platform, IReadOnlyList<string> directories)
    {
        var changed = GameDirectories.ToDictionary(entry => entry.Key, entry => entry.Value);
        changed[platform] = directories;
        return this with { GameDirectories = changed };
    }
}
