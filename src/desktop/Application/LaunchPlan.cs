namespace EmulaGames.Application;

internal sealed record Installation(string Executable, string WorkingDirectory)
{
    // Added to the variables that the emulator receives from EmulaGames.
    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();
}

internal sealed record LaunchPlan
{
    public required string Platform { get; init; }
    public required string Mode { get; init; }
    public required string Label { get; init; }
    public required string Application { get; init; }
    public required Installation Installation { get; init; }
    public IReadOnlyList<string> Arguments { get; init; } = [];
    public string? GameId { get; init; }
    // The window bridge tells the emulator when another program is in use.
    public bool PauseUnfocused { get; init; }
    public bool DirectWindow { get; init; }
    // The keys that the controller presses to save and to load.
    public (string Save, string Load)? StateKeys { get; init; }
    // Something the user needs to know while the game opens.
    public string? Notice { get; init; }
}
