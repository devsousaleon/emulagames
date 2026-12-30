namespace EmulaGames.Domain;

// Each button accepts several inputs, written the way PCSX2 names them, such as "SDL-0/FaceSouth" or "Keyboard/K".
// The device is only present in emulators where each player uses a single one: "SDL-0", "Keyboard" or a name known by the emulator.
internal sealed record ControllerPort(bool Connected, bool Vibration, IReadOnlyDictionary<string, IReadOnlyList<string>> Bindings, string? Device = null);

// The defaults are one per player, or one per kind of device (controller and keyboard) when each player uses a single one.
internal sealed record Controls(IReadOnlyList<ControllerPort> Ports, IReadOnlyList<ControllerPort> Defaults);
