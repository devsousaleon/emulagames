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
    private static readonly string[] ScreenFilters = ["none", "curved", "flat", "smooth"];

    public int? Volume { get; init; }
    public bool? Muted { get; init; }
    public bool? Stretch { get; init; }
    public bool? Vsync { get; init; }
    public bool? PauseUnfocused { get; init; }

    // Only PS2 and PS3 have these.
    public int? Resolution { get; init; }
    public int? TextureFilter { get; init; }
    public bool? Sharpen { get; init; }
    public bool? ShowFps { get; init; }

    // Only the Super Nintendo has these: a television with a curved or a flat screen, or smooth outlines.
    public string? ScreenFilter { get; init; }

    // The choices of another level replace the empty ones.
    public GeneralChoices Or(GeneralChoices other) => new()
    {
        Volume = Volume ?? other.Volume, Muted = Muted ?? other.Muted, Stretch = Stretch ?? other.Stretch, Vsync = Vsync ?? other.Vsync,
        PauseUnfocused = PauseUnfocused ?? other.PauseUnfocused, Resolution = Resolution ?? other.Resolution, TextureFilter = TextureFilter ?? other.TextureFilter,
        Sharpen = Sharpen ?? other.Sharpen, ShowFps = ShowFps ?? other.ShowFps, ScreenFilter = ScreenFilter ?? other.ScreenFilter,
    };

    // Discards only the values that no emulator accepts.
    public GeneralChoices Valid() => this with
    {
        Volume = Volume is >= 0 and <= MaximumVolume ? Volume : null,
        Resolution = Resolution is { } resolution && Resolutions.Contains(resolution) ? Resolution : null,
        TextureFilter = TextureFilter is { } filter && Filters.Contains(filter) ? TextureFilter : null,
        ScreenFilter = ScreenFilters.Contains(ScreenFilter) ? ScreenFilter : null,
    };
}

// The same keyboard shortcuts for all the consoles. Without a key, the shortcut does not exist.
internal sealed record Hotkeys
{
    // EmulaGames uses F11 for the fullscreen.
    private static readonly string[] Keys = [.. Enumerable.Range(1, 10).Select(number => "F" + number), "F12"];

    // While it is off, each emulator keeps its own shortcuts.
    public bool Enabled { get; init; }
    public string? SaveState { get; init; } = "F2";
    public string? LoadState { get; init; } = "F4";
    public string? Pause { get; init; } = "F6";
    public string? Restart { get; init; }
    public string? Screenshot { get; init; } = "F12";
    public string? Mute { get; init; } = "F8";
    public string? VolumeDown { get; init; } = "F9";
    public string? VolumeUp { get; init; } = "F10";

    // Saves, loads and closes with buttons of the controller, which press the keys of the emulator.
    public bool Gamepad { get; init; }

    // Without the shortcuts for all the consoles, the controller still needs its own two keys.
    public (string Save, string Load)? StateKeys()
    {
        if (!Gamepad) return null;
        var used = Enabled ? Values() : [];
        var save = SaveState ?? Free(LoadState);
        return (save, LoadState ?? Free(save));

        string Free(string? other) => Keys.First(key => key != other && !used.Contains(key));
    }

    public IReadOnlyList<string?> Values() => [SaveState, LoadState, Pause, Restart, Screenshot, Mute, VolumeDown, VolumeUp];

    public bool IsValid()
    {
        var used = Values().Where(key => key is not null).ToList();
        return used.All(key => Keys.Contains(key)) && used.Distinct().Count() == used.Count;
    }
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
    public IReadOnlyDictionary<string, GeneralChoices> GameGeneral { get; init; } = new Dictionary<string, GeneralChoices>();
    public Hotkeys Hotkeys { get; init; } = new();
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

    // Without a game, the choices are the ones of the console.
    public GeneralChoices Choices(string console, string? gameId = null)
    {
        var game = gameId is not null && GameGeneral.TryGetValue(gameId, out var saved) ? saved : new();
        var own = ConsoleGeneral.TryGetValue(console, out saved) ? saved : new();
        // RPCS3 forces the filter on textures that do not accept it, and some games get wrong colors. It needs its own choice.
        return game.Or(own).Or(console == Platforms.Ps3 ? General with { TextureFilter = null } : General);
    }

    // Without a console, the choices are for all of them.
    public Settings WithGeneral(string? console, GeneralChoices choices, string? gameId = null)
    {
        if (gameId is not null)
        {
            var games = GameGeneral.Where(entry => entry.Key != gameId).ToDictionary(entry => entry.Key, entry => entry.Value);
            if (choices != new GeneralChoices()) games[gameId] = choices;
            return this with { GameGeneral = games };
        }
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
