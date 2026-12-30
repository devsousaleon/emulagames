namespace EmulaGames.Domain;

// Each button accepts several inputs, written the way PCSX2 names them, such as "SDL-0/FaceSouth" or "Keyboard/K".
// The device is only present in emulators where each player uses a single one: "SDL-0", "Keyboard" or a name known by the emulator.
internal sealed record ControllerPort(bool Connected, bool Vibration, IReadOnlyDictionary<string, IReadOnlyList<string>> Bindings, string? Device = null,
    // Percentages of the movement that is ignored and of the force that the game asks for. ares has neither.
    int? DeadZone = null, int VibrationStrength = 100)
{
    public const int MaximumDeadZone = 90, MaximumStrength = 200;
}

// Own tells that the game does not use the general configuration.
// The defaults are one per player, or one per kind of device (controller and keyboard) when each player uses a single one.
internal sealed record Controls(IReadOnlyList<ControllerPort> Ports, IReadOnlyList<ControllerPort> Defaults, bool Own = false);
