namespace EmulaGames.Domain;

internal static class DisplayModes
{
    public const string Native = "native", Fit = "fit", Stretch = "stretch";
    public static readonly IReadOnlyList<string> All = [Native, Fit, Stretch];
}

internal static class LaunchModes
{
    public const string Menu = "menu", Bios = "bios", Game = "game";
    public static readonly IReadOnlyList<string> All = [Menu, Bios, Game];
}

internal static class SessionPhases
{
    public const string Starting = "starting", Embedded = "embedded", Waiting = "waiting", External = "external", Closing = "closing";
}

internal sealed record Viewport(int X, int Y, int Width, int Height);

// The identifier is the moment in which it was saved, in milliseconds.
internal sealed record SavedState(string Id, string? Image);

internal sealed record WindowSize(int Width, int Height);

internal sealed record Session
{
    public required string Console { get; init; }
    public required string Label { get; init; }
    public required string Phase { get; init; }
    public required string DisplayMode { get; init; }
    public bool DirectWindow { get; init; }
    public WindowSize? WindowSize { get; init; }
    public bool Maximized { get; init; }
    public bool Fullscreen { get; init; }
    // Started from TV mode: the app stays fullscreen from the launch until the game ends.
    public bool Tv { get; init; }
    public string? Detail { get; init; }
    public string? Notice { get; init; }
}
