using System.Text.RegularExpressions;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

internal static class ControlsInput
{
    // The inputs come from the interface and go to a configuration file, where a line break would add other settings.
    public static bool IsValid(ControllerPort? port) =>
        port?.DeadZone is null or >= 0 and <= ControllerPort.MaximumDeadZone && port?.VibrationStrength is > 0 and <= ControllerPort.MaximumStrength
            && port.Bindings is { } bindings && bindings.All(entry => entry.Value is { Count: <= 8 } inputs
            && inputs.All(input => input is not null && Regex.IsMatch(input, @"^[^\s\p{C}](?:[^\p{C}]{0,198}[^\s\p{C}])?\z")));
}
