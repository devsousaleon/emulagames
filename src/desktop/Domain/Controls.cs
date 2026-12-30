namespace EmulaGames.Domain;

// Each button accepts several inputs, written the way the emulator names them, such as "SDL-0/FaceSouth" or "Keyboard/K".
internal sealed record ControllerPort(bool Connected, bool Vibration, IReadOnlyDictionary<string, IReadOnlyList<string>> Bindings);

internal sealed record Ps2Controls(IReadOnlyList<ControllerPort> Ports, IReadOnlyList<ControllerPort> Defaults);
