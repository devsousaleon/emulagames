namespace EmulaGames.Domain;

internal static class DisplayModes
{
    public static readonly IReadOnlyList<string> All = ["native", "fit", "stretch"];
}

internal static class LaunchModes
{
    public const string Menu = "menu", Bios = "bios", Game = "game";
}
