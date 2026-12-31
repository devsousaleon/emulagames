using EmulaGames.Domain;

namespace EmulaGames.Application;

internal sealed record Installations(IReadOnlyDictionary<string, bool> Installed, bool Ps3Firmware, string Ps3Folder);

// Only the interface thread reads and changes this state.
internal sealed class AppState
{
    public Settings Settings { get; set; } = new();
    public IReadOnlyList<BiosOption> Bios { get; set; } = [];
    public IReadOnlyList<LibraryGame> Games { get; set; } = [];
    public IReadOnlyDictionary<string, bool> Installed { get; set; } = Platforms.Consoles.ToDictionary(id => id, _ => false);
    public IReadOnlyDictionary<string, string> Bundled { get; set; } = new Dictionary<string, string>();
    public bool Ps3Firmware { get; set; }
    // Where RPCS3 keeps the firmware, the saves and the installed games.
    public string Ps3Folder { get; set; } = "";
    public Session? Session { get; set; }
    public string Notice { get; set; } = "";
    public string Version { get; set; } = "";
    // Runs from the portable executable, so it may still be installed.
    public bool Portable { get; set; }
    public UpdateStatus Update { get; set; } = new("idle");
}
