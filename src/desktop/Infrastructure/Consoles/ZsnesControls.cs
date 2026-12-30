using System.Text.RegularExpressions;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

// Reads and changes zinput.cfg, where ZSNES keeps a single number for each button.
internal static class ZsnesControls
{
    private const string Keyboard = "Keyboard", Unknown = "Other/";
    private const int PortCount = 2, FirstPad = 0x100, PadSize = 32, PadCount = 4;

    // Name in EmulaGames, name in ZSNES, input of the controller and key of the default layout of ZSNES.
    private static readonly (string Button, string Setting, string Pad, string Key)[] Layout =
    [
        ("Up", "up", "DPadUp", "ArrowUp"), ("Down", "down", "DPadDown", "ArrowDown"), ("Left", "left", "DPadLeft", "ArrowLeft"), ("Right", "right", "DPadRight", "ArrowRight"),
        ("A", "A", "FaceEast", "KeyX"), ("B", "B", "FaceSouth", "KeyZ"), ("X", "X", "FaceNorth", "KeyS"), ("Y", "Y", "FaceWest", "KeyA"),
        ("L", "L", "LeftShoulder", "KeyD"), ("R", "R", "RightShoulder", "KeyC"), ("Select", "sel", "Back", "ShiftRight"), ("Start", "start", "Start", "Enter"),
    ];

    // ZSNES reads the controller through DirectInput and treats the directional pad and the left stick as the same.
    private static readonly (string Name, int Code)[] PadCodes =
    [
        ("DPadRight", 0), ("DPadLeft", 1), ("DPadDown", 2), ("DPadUp", 3), ("+LeftX", 0), ("-LeftX", 1), ("+LeftY", 2), ("-LeftY", 3),
        ("+LeftTrigger", 4), ("+RightTrigger", 5), ("+RightY", 6), ("-RightY", 7),
        ("FaceSouth", 16), ("FaceEast", 17), ("FaceWest", 18), ("FaceNorth", 19), ("LeftShoulder", 20), ("RightShoulder", 21),
        ("Back", 22), ("Start", 23), ("LeftStick", 24), ("RightStick", 25),
    ];

    // Physical position of each key, named like in the browser, so the keyboard layout does not matter.
    private static readonly Dictionary<string, int> KeyCodes = Rows(
        (2, "Digit1 Digit2 Digit3 Digit4 Digit5 Digit6 Digit7 Digit8 Digit9 Digit0 Minus Equal Backspace Tab"),
        (16, "KeyQ KeyW KeyE KeyR KeyT KeyY KeyU KeyI KeyO KeyP BracketLeft BracketRight Enter ControlLeft"),
        (30, "KeyA KeyS KeyD KeyF KeyG KeyH KeyJ KeyK KeyL Semicolon Quote Backquote ShiftLeft Backslash"),
        (44, "KeyZ KeyX KeyC KeyV KeyB KeyN KeyM Comma Period Slash ShiftRight NumpadMultiply AltLeft Space"),
        (59, "F1 F2 F3 F4 F5 F6 F7 F8 F9 F10"), (71, "Numpad7 Numpad8 Numpad9 NumpadSubtract Numpad4 Numpad5 Numpad6 NumpadAdd Numpad1 Numpad2 Numpad3 Numpad0 NumpadDecimal"),
        (86, "IntlBackslash"), (88, "F12"), (115, "IntlRo"), (126, "NumpadComma"), (156, "NumpadEnter ControlRight"), (181, "NumpadDivide"), (184, "AltRight"),
        (199, "Home ArrowUp PageUp"), (203, "ArrowLeft"), (205, "ArrowRight"), (207, "End ArrowDown PageDown Insert Delete"));

    private static readonly Dictionary<int, string> Keys = KeyCodes.ToDictionary(item => item.Value, item => item.Key);

    private static readonly IReadOnlyList<ControllerPort> Defaults =
    [
        new(true, false, Layout.ToDictionary(item => item.Button, item => (IReadOnlyList<string>)["SDL-0/" + item.Pad]), "SDL-0"),
        new(true, false, Layout.ToDictionary(item => item.Button, item => (IReadOnlyList<string>)["Keyboard/" + item.Key]), Keyboard),
    ];

    private static Dictionary<string, int> Rows(params (int First, string Names)[] rows) =>
        rows.SelectMany(row => row.Names.Split(' ').Select((name, index) => (name, Code: row.First + index))).ToDictionary(item => item.name, item => item.Code);

    private static string ConfigFile(string data) => Path.Combine(data, "zsnes", "zinput.cfg");

    // Before the first game, the profile still does not have the file that comes with ZSNES.
    private static string Contents(string data, string executable) =>
        Files.ReadOptional(ConfigFile(data), Files.Latin1)
        ?? (File.Exists(executable) ? Files.ReadOptional(Path.Combine(Paths.Directory(executable), "zinput.cfg"), Files.Latin1) : null) ?? "";

    private static Regex Row(int port, string setting) => new($@"^pl{port + 1}{setting}=(\d+)[^\r\n]*", RegexOptions.Multiline);

    private static int? Value(string contents, int port, string setting) =>
        int.TryParse(Row(port, setting).Match(contents).Groups[1].Value, out var value) ? value : null;

    private static string Set(string contents, int port, string setting, int value)
    {
        var row = Row(port, setting);
        var text = $"pl{port + 1}{setting}={value}";
        if (row.IsMatch(contents)) return row.Replace(contents, text, 1);
        return contents + (contents.Length == 0 || contents.EndsWith("\n") ? "" : "\r\n") + text + "\r\n";
    }

    private static string ToInput(int code)
    {
        if (Keys.TryGetValue(code, out var key)) return "Keyboard/" + key;
        var pad = (code - FirstPad) / PadSize;
        var name = PadCodes.FirstOrDefault(item => item.Code == (code - FirstPad) % PadSize).Name;
        return code >= FirstPad && pad < PadCount && name is not null ? $"SDL-{pad}/{name}" : Unknown + code;
    }

    private static int ToCode(string input)
    {
        if (input.StartsWith("Keyboard/") && KeyCodes.TryGetValue(input.Substring(9), out var key)) return key;
        if (input.StartsWith(Unknown) && int.TryParse(input.Substring(Unknown.Length), out var code) && code is > 0 and < FirstPad + 5 * PadSize) return code;
        var pad = Regex.Match(input, @"^SDL-([0-3])/(.+)\z");
        var found = PadCodes.Where(item => item.Name == pad.Groups[2].Value).ToList();
        if (!pad.Success || found.Count == 0) throw new ArgumentException("Este botão não pode ser usado no ZSNES. Escolha outro.");
        return FirstPad + int.Parse(pad.Groups[1].Value) * PadSize + found[0].Code;
    }

    private static ControllerPort Read(string contents, int port)
    {
        var codes = Layout.ToDictionary(item => item.Button, item => Value(contents, port, item.Setting + "k") ?? 0);
        // Without any button, ZSNES still uses its default keys for the first player.
        if (codes.Values.All(code => code == 0)) return Defaults[1] with { Connected = port == 0 };
        var bindings = codes.ToDictionary(item => item.Key, item => (IReadOnlyList<string>)(item.Value == 0 ? [] : [ToInput(item.Value)]));
        // ZSNES accepts keys and controllers together, so the most used one represents the player.
        var device = bindings.Values.SelectMany(inputs => inputs).Select(input => input.Split('/')[0]).Where(name => name != "Other")
            .GroupBy(name => name).OrderByDescending(group => group.Count()).FirstOrDefault()?.Key ?? Keyboard;
        return new((Value(contents, port, "contrl") ?? 1) != 0, false, bindings, device);
    }

    public static Controls Load(string data, string executable)
    {
        var contents = Contents(data, executable);
        return new([.. Enumerable.Range(0, PortCount).Select(port => Read(contents, port))], Defaults);
    }

    public static void Save(string data, string executable, IReadOnlyList<ControllerPort> ports)
    {
        if (ports.Count != PortCount || !ports.All(ControlsInput.IsValid) || ports.Any(port => port.Bindings.Keys.Any(button => !Layout.Any(item => item.Button == button))))
            throw new ArgumentException("Configuração de controles inválida.");
        var contents = Contents(data, executable);
        for (var port = 0; port < PortCount; port++)
        {
            contents = Set(contents, port, "contrl", ports[port].Connected ? 1 : 0);
            foreach (var item in Layout)
                if (ports[port].Bindings.TryGetValue(item.Button, out var inputs)) contents = Set(contents, port, item.Setting + "k", inputs.Count == 0 ? 0 : ToCode(inputs[0]));
        }
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigFile(data)));
        Files.WriteAtomic(ConfigFile(data), contents, Files.Latin1);
    }
}
