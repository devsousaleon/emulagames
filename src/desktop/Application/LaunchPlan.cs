namespace EmulaGames.Application;

internal sealed record Installation(string Executable, string WorkingDirectory);

internal sealed record LaunchPlan
{
    public required string Platform { get; init; }
    public required string Mode { get; init; }
    public required string Label { get; init; }
    public required string Application { get; init; }
    public required Installation Installation { get; init; }
    public IReadOnlyList<string> Arguments { get; init; } = [];
    public string? GameId { get; init; }
    public bool DirectWindow { get; init; }
}
