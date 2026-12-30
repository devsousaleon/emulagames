using System.Text.Json;
using System.Text.RegularExpressions;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

// ares identifies each controller by its model, so EmulaGames keeps the choices and translates them before each session.
internal static class AresControls
{
    private const int PortCount = 2, InputLimit = 3;

    // Name in EmulaGames, name in ares, input of the controller and key of the default layout, which is the one of ZSNES.
    private static readonly (string Button, string Setting, string Pad, string Key)[] Layout =
    [
        ("Up", "Pad.Up", "DPadUp", "ArrowUp"), ("Down", "Pad.Down", "DPadDown", "ArrowDown"),
        ("Left", "Pad.Left", "DPadLeft", "ArrowLeft"), ("Right", "Pad.Right", "DPadRight", "ArrowRight"),
        ("A", "B..East", "FaceEast", "KeyX"), ("B", "A..South", "FaceSouth", "KeyZ"), ("X", "Y..North", "FaceNorth", "KeyS"), ("Y", "X..West", "FaceWest", "KeyA"),
        ("L", "L-Bumper", "LeftShoulder", "KeyD"), ("R", "R-Bumper", "RightShoulder", "KeyC"), ("Select", "Select", "Back", "ShiftRight"), ("Start", "Start", "Start", "Enter"),
    ];

    // ares numbers the keys in this order, by physical position. The names are the ones of the browser.
    private static readonly string[] Keys = string.Join(" ",
        "Escape F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12 PrintScreen ScrollLock Backquote",
        "Digit1 Digit2 Digit3 Digit4 Digit5 Digit6 Digit7 Digit8 Digit9 Digit0 Minus Equal Backspace Insert Delete Home End PageUp PageDown",
        "KeyA KeyB KeyC KeyD KeyE KeyF KeyG KeyH KeyI KeyJ KeyK KeyL KeyM KeyN KeyO KeyP KeyQ KeyR KeyS KeyT KeyU KeyV KeyW KeyX KeyY KeyZ",
        "BracketLeft BracketRight Backslash Semicolon Quote Comma Period Slash",
        "Numpad1 Numpad2 Numpad3 Numpad4 Numpad5 Numpad6 Numpad7 Numpad8 Numpad9 Numpad0",
        "NumpadDecimal NumpadEnter NumpadAdd NumpadSubtract NumpadMultiply NumpadDivide CapsLock ArrowUp ArrowDown ArrowLeft ArrowRight Tab Enter Space",
        "ShiftLeft ShiftRight ControlLeft ControlRight AltLeft AltRight MetaLeft MetaRight ContextMenu").Split(' ');

    private static readonly IReadOnlyList<ControllerPort> Defaults = [.. Enumerable.Range(0, PortCount).Select(port =>
        new ControllerPort(true, false, Layout.ToDictionary(item => item.Button, item => (IReadOnlyList<string>)
            // Only the first player uses the keyboard, so both can play at once.
            (port == 0 ? ["SDL-0/" + item.Pad, "Keyboard/" + item.Key] : [$"SDL-{port}/{item.Pad}"]))))];

    private static string ControlsFile(string data) => Path.Combine(data, "ares", "controls.json");

    private static string ControllersFile(string data) => Path.Combine(data, "ares", "controllers.json");

    private static T? Read<T>(string file) where T : class
    {
        try { return Files.ReadOptional(file, Files.Utf8) is { } contents ? JsonSerializer.Deserialize<T>(contents) : null; }
        catch (JsonException) { return null; }
    }

    private static bool IsKnown(string input) =>
        input.StartsWith("Keyboard/") ? Keys.Contains(input.Substring(9))
            : Regex.Match(input, @"^SDL-\d/(.+)\z") is { Success: true } pad && SdlControllers.Names.Contains(pad.Groups[1].Value);

    public static bool IsValid(IReadOnlyList<ControllerPort>? ports) => HasLayout(ports) && ports!.All(port => port.Bindings.Values.All(inputs => inputs.All(IsKnown)));

    private static bool HasLayout(IReadOnlyList<ControllerPort>? ports) =>
        ports?.Count == PortCount && ports.All(port => ControlsInput.IsValid(port)
            && port.Bindings.All(entry => Layout.Any(item => item.Button == entry.Key) && entry.Value.Count <= InputLimit));

    public static Controls Load(string data)
    {
        var saved = Read<ControllerPort[]>(ControlsFile(data));
        if (!IsValid(saved)) return new(Defaults, Defaults);
        return new([.. saved!.Select(port => port with
        {
            Bindings = Layout.ToDictionary(item => item.Button, item => port.Bindings.TryGetValue(item.Button, out var inputs) ? inputs : []),
        })], Defaults);
    }

    public static void Check(IReadOnlyList<ControllerPort> ports)
    {
        if (!HasLayout(ports)) throw new ArgumentException("Configuração de controles inválida.");
        if (!ports.All(port => port.Bindings.Values.All(inputs => inputs.All(IsKnown))))
            throw new ArgumentException("Este botão não pode ser usado no ares. Escolha outro.");
    }

    public static void Save(string data, IReadOnlyList<ControllerPort> ports)
    {
        Check(ports);
        Directory.CreateDirectory(Path.GetDirectoryName(ControlsFile(data)));
        Files.WriteAtomic(ControlsFile(data), JsonSerializer.Serialize(ports));
    }

    // A controller that is turned off keeps its place, so it still works when it connects during the game.
    private static List<Controller> Remember(string data, IReadOnlyList<Controller> connected)
    {
        var known = Read<List<Controller>>(ControllersFile(data)) ?? [];
        List<Controller> controllers = [.. connected, .. known.Skip(connected.Count)
            .Where(item => item is { Id: not null, Inputs: not null } && !connected.Any(current => current.Id == item.Id))];
        if (connected.Count == 0) return controllers;
        Directory.CreateDirectory(Path.GetDirectoryName(ControllersFile(data)));
        Files.WriteAtomic(ControllersFile(data), JsonSerializer.Serialize(controllers));
        return controllers;
    }

    public static IReadOnlyDictionary<string, string> Settings(string data, IReadOnlyList<Controller> connected, IReadOnlyList<ControllerPort> ports)
    {
        var controllers = Remember(data, connected);
        string? Translate(string input)
        {
            if (input.StartsWith("Keyboard/")) return "0x1/0/" + Array.IndexOf(Keys, input.Substring(9));
            var controller = controllers.ElementAtOrDefault(input["SDL-".Length] - '0');
            return controller is not null && controller.Inputs.TryGetValue(input.Substring("SDL-0/".Length), out var value) ? controller.Id + "/" + value : null;
        }

        return Enumerable.Range(0, PortCount).SelectMany(port => Layout.Select(item => (Key: $"VirtualPad{port + 1}/{item.Setting}",
            Value: ports[port].Connected ? string.Join(";", (ports[port].Bindings.TryGetValue(item.Button, out var inputs) ? inputs : []).Select(Translate).Where(value => value is not null)) : "")))
            .ToDictionary(item => item.Key, item => item.Value);
    }
}
