using System.Text.RegularExpressions;
using EmulaGames.Domain;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace EmulaGames.Infrastructure.Consoles;

// Reads and changes the global controller profile of RPCS3, which the emulator itself also edits.
internal static class Rpcs3Controls
{
    private const string Keyboard = "Keyboard", Disconnected = "Null", Unknown = "Other/";
    private const string LeftDeadZone = "Left Stick Deadzone", RightDeadZone = "Right Stick Deadzone";
    private const string LargeMotor = "Large Vibration Motor Multiplier", SmallMotor = "Small Vibration Motor Multiplier";
    private const int PortCount = 2;

    // Name in EmulaGames, name in RPCS3, input of the controller and key of the default layout of RPCS3.
    private static readonly (string Button, string Setting, string Pad, string Key)[] Layout =
    [
        ("Up", "Up", "DPadUp", "Up"), ("Right", "Right", "DPadRight", "Right"), ("Down", "Down", "DPadDown", "Down"), ("Left", "Left", "DPadLeft", "Left"),
        ("Triangle", "Triangle", "FaceNorth", "V"), ("Circle", "Circle", "FaceEast", "C"), ("Cross", "Cross", "FaceSouth", "X"), ("Square", "Square", "FaceWest", "Z"),
        ("Select", "Select", "Back", "Space"), ("Start", "Start", "Start", "Return"), ("PS", "PS Button", "Guide", "Backspace"),
        ("L1", "L1", "LeftShoulder", "Q"), ("L2", "L2", "+LeftTrigger", "R"), ("L3", "L3", "LeftStick", "F"),
        ("R1", "R1", "RightShoulder", "E"), ("R2", "R2", "+RightTrigger", "T"), ("R3", "R3", "RightStick", "G"),
        ("LUp", "Left Stick Up", "-LeftY", "W"), ("LRight", "Left Stick Right", "+LeftX", "D"), ("LDown", "Left Stick Down", "+LeftY", "S"), ("LLeft", "Left Stick Left", "-LeftX", "A"),
        ("RUp", "Right Stick Up", "-RightY", "Home"), ("RRight", "Right Stick Right", "+RightX", "PageDown"), ("RDown", "Right Stick Down", "+RightY", "End"), ("RLeft", "Right Stick Left", "-RightX", "Delete"),
    ];

    // Each kind of controller has its own support in RPCS3, with other names and another scale.
    private sealed record Kind(string Prefix, string Handler, string Device, int Range, Dictionary<string, string> Names, (string Name, int Value)[] Initial)
    {
        public Dictionary<string, string> Inputs { get; } = Names.ToDictionary(item => item.Value, item => item.Key);
    }

    private static readonly Dictionary<string, string> XInputNames = new()
    {
        ["FaceSouth"] = "A", ["FaceEast"] = "B", ["FaceWest"] = "X", ["FaceNorth"] = "Y", ["LeftShoulder"] = "LB", ["RightShoulder"] = "RB",
        ["+LeftTrigger"] = "LT", ["+RightTrigger"] = "RT", ["Back"] = "Back", ["Start"] = "Start", ["LeftStick"] = "LS", ["RightStick"] = "RS", ["Guide"] = "Guide",
        ["DPadUp"] = "Up", ["DPadDown"] = "Down", ["DPadLeft"] = "Left", ["DPadRight"] = "Right",
        ["-LeftX"] = "LS X-", ["+LeftX"] = "LS X+", ["-LeftY"] = "LS Y+", ["+LeftY"] = "LS Y-",
        ["-RightX"] = "RS X-", ["+RightX"] = "RS X+", ["-RightY"] = "RS Y+", ["+RightY"] = "RS Y-",
    };

    private static readonly Dictionary<string, string> PlayStationNames = XInputNames.ToDictionary(item => item.Key, item => item.Key switch
    {
        "FaceSouth" => "Cross", "FaceEast" => "Circle", "FaceWest" => "Square", "FaceNorth" => "Triangle", "LeftShoulder" => "L1", "RightShoulder" => "R1",
        "+LeftTrigger" => "L2", "+RightTrigger" => "R2", "Back" => "Share", "Start" => "Options", "LeftStick" => "L3", "RightStick" => "R3", "Guide" => "PS Button",
        _ => item.Value,
    });

    // The values that RPCS3 uses when each kind of device is chosen.
    private static (string, int)[] Initial(int left, int right, int anti, int trigger) =>
    [
        (LeftDeadZone, left), (RightDeadZone, right), ("Left Stick Anti-Deadzone", anti), ("Right Stick Anti-Deadzone", anti),
        ("Left Trigger Threshold", trigger), ("Right Trigger Threshold", trigger),
    ];

    private static readonly Kind[] Kinds =
    [
        new("SDL", "XInput", "XInput Pad #", 32767, XInputNames, Initial(7849, 8689, 4259, 30)),
        new("DualSense", "DualSense", "DualSense Pad #", 255, PlayStationNames, Initial(40, 40, 33, 0)),
        new("DualShock4", "DualShock 4", "DS4 Pad #", 255, PlayStationNames, Initial(40, 40, 33, 0)),
    ];

    // Keys that both emulators name differently. The others, such as letters and arrows, are the same.
    private static readonly Dictionary<string, string> KeyNames = new()
    {
        ["Insert"] = "Ins", ["Delete"] = "Del", ["PageUp"] = "PgUp", ["PageDown"] = "PgDown", ["Control"] = "Ctrl",
        ["Comma"] = ",", ["Period"] = ".", ["Semicolon"] = ";", ["Slash"] = "/", ["Backslash"] = "\\", ["Minus"] = "-", ["Equal"] = "=",
        ["BracketLeft"] = "[", ["BracketRight"] = "]", ["Apostrophe"] = "'", ["QuoteLeft"] = "`", ["Plus"] = "+", ["Asterisk"] = "*", ["Ccedilla"] = "Ç",
        // A comma separates inputs, so the decimal key uses the name it has with Num Lock off.
        ["NumpadComma"] = "Num+Del", ["NumpadPeriod"] = "Num+Del",
        ["NumpadPlus"] = "Num++", ["NumpadMinus"] = "Num+-", ["NumpadAsterisk"] = "Num+*", ["NumpadSlash"] = "Num+/", ["NumpadEnter"] = "Num+Enter",
    };

    private static readonly Dictionary<string, string> KeyInputs = KeyNames.GroupBy(item => item.Value).ToDictionary(group => group.Key, group => group.First().Key);

    private static readonly ControllerPort DefaultPad = new(true, true, Layout.ToDictionary(item => item.Button, item => (IReadOnlyList<string>)
        (item.Button == "PS" ? ["SDL-0/Back & SDL-0/Start", "SDL-0/Guide"] : ["SDL-0/" + item.Pad])), "SDL-0", 24);
    private static readonly ControllerPort DefaultKeyboard = new(true, true,
        Layout.ToDictionary(item => item.Button, item => (IReadOnlyList<string>)["Keyboard/" + item.Key]), Keyboard);

    private static string ConfigFile(string installation)
    {
        var folder = Path.Combine(installation, "config", "input_configs");
        var active = Root(Files.ReadOptional(Path.Combine(folder, "active_input_configurations.yml"), Files.Utf8));
        var name = Map(active, "Active Configurations") is { } map ? Text(map, "global") : "";
        var file = Path.Combine(folder, "global", (name.Length > 0 && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 ? name : "Default") + ".yml");
        // RPCS3 also uses the default profile when the active one does not exist.
        return File.Exists(file) ? file : Path.Combine(folder, "global", "Default.yml");
    }

    private static YamlMappingNode Root(string? contents)
    {
        var yaml = new YamlStream();
        try { yaml.Load(new StringReader(contents ?? "")); }
        catch (YamlException error) { throw new InvalidDataException("A configuração de controles do RPCS3 não pôde ser lida.", error); }
        return yaml.Documents.Count > 0 && yaml.Documents[0].RootNode is YamlMappingNode map ? map : new YamlMappingNode();
    }

    private static YamlNode? Child(YamlMappingNode map, string key) =>
        map.Children.FirstOrDefault(entry => entry.Key is YamlScalarNode scalar && scalar.Value == key).Value;

    private static YamlMappingNode? Map(YamlMappingNode map, string key) => Child(map, key) as YamlMappingNode;

    private static string Text(YamlMappingNode map, string key) => (Child(map, key) as YamlScalarNode)?.Value ?? "";

    private static void Set(YamlMappingNode map, string key, YamlNode value)
    {
        var existing = map.Children.Keys.FirstOrDefault(item => item is YamlScalarNode scalar && scalar.Value == key);
        map.Children[existing ?? new YamlScalarNode(key)] = value;
    }

    private static void Set(YamlMappingNode map, string key, string value) => Set(map, key, new YamlScalarNode(value) { Style = ScalarStyle.DoubleQuoted });

    private static YamlMappingNode Ensure(YamlMappingNode map, string key)
    {
        if (Map(map, key) is { } existing) return existing;
        var created = new YamlMappingNode();
        Set(map, key, created);
        return created;
    }

    // The device of EmulaGames has the kind and the position, such as "SDL-0" or "DualSense-1".
    private static (Kind Kind, int Number)? Find(string? device) =>
        Regex.Match(device ?? "", @"^(\w+)-([0-3])\z") is { Success: true } match && Kinds.FirstOrDefault(item => item.Prefix == match.Groups[1].Value) is { } kind
            ? (kind, int.Parse(match.Groups[2].Value)) : null;

    public static bool Knows(ControllerPort port) => port.Device == Keyboard || Find(port.Device) is not null;

    private static int Number(YamlMappingNode map, string key, int fallback) => int.TryParse(Text(map, key), out var number) && number >= 0 ? number : fallback;

    private static int? DeadZone(Kind? kind, YamlMappingNode config) =>
        kind is null ? null : (int)Math.Min(Math.Round(Number(config, LeftDeadZone, kind.Initial[0].Value) * 100.0 / kind.Range), ControllerPort.MaximumDeadZone);

    private static int Strength(YamlMappingNode config) => Math.Max(Number(config, LargeMotor, 100), Number(config, SmallMotor, 100));

    private static string Player(int port) => "Player " + (port + 1) + " Input";

    // As in RPCS3, a separator right after another one is the key itself.
    private static List<string> Split(string value, char separator)
    {
        List<string> items = [];
        var start = 0;
        while (start < value.Length)
        {
            var end = value.IndexOf(separator, start + 1);
            if (end < 0) end = value.Length;
            items.Add(value.Substring(start, end - start));
            start = end + 1;
        }
        return items;
    }

    // "Back&Start,Guide" means both buttons together, or the third one alone.
    private static string FromName(string device, string name)
    {
        if (device != Keyboard) return Find(device)?.Kind.Inputs.TryGetValue(name, out var input) == true ? device + "/" + input : Unknown + name;
        if (KeyInputs.TryGetValue(name, out var key)) return "Keyboard/" + key;
        return Regex.IsMatch(name, @"^Num\+\d\z") ? "Keyboard/Numpad" + name[4] : "Keyboard/" + name;
    }

    private static string? ToName(string device, string input)
    {
        if (input.StartsWith(Unknown)) return input.Substring(Unknown.Length);
        if (!input.StartsWith(device + "/")) return null;
        var name = input.Substring(device.Length + 1);
        if (device != Keyboard) return Find(device)?.Kind.Names.TryGetValue(name, out var button) == true ? button : null;
        if (KeyNames.TryGetValue(name, out var key)) return key;
        return Regex.IsMatch(name, @"^Numpad\d\z") ? "Num+" + name[6] : name;
    }

    private static string ToSetting(string device, IReadOnlyList<string> inputs) =>
        string.Join(",", inputs.Select(input => string.Join("&", Regex.Split(input, " & ").Select(part => ToName(device, part)
            ?? throw new ArgumentException("Configuração de controles inválida.")))).Distinct());

    private static ControllerPort Read(YamlMappingNode root, int port)
    {
        if (Map(root, Player(port)) is not { } player)
            // RPCS3 starts with the keyboard when it has no profile.
            return port == 0 ? DefaultKeyboard : On(DefaultPad, port) with { Connected = false };
        var handler = Text(player, "Handler");
        if (handler is "" or Disconnected) return On(DefaultPad, port) with { Connected = false };
        var number = Regex.Match(Text(player, "Device"), @"#([1-4])\z");
        var kind = number.Success ? Kinds.FirstOrDefault(item => item.Handler == handler) : null;
        var device = kind is null ? handler : kind.Prefix + "-" + (int.Parse(number.Groups[1].Value) - 1);
        var config = Map(player, "Config") ?? new YamlMappingNode();
        var strength = Math.Min(Strength(config), ControllerPort.MaximumStrength);
        return new(true, strength > 0, Layout.ToDictionary(item => item.Button,
            item => (IReadOnlyList<string>)[.. Split(Text(config, item.Setting), ',').Select(combo => string.Join(" & ", Split(combo, '&').Select(name => FromName(device, name))))]), device, DeadZone(kind, config), strength > 0 ? strength : 100);
    }

    private static ControllerPort On(ControllerPort port, int pad) => port with
    {
        Device = "SDL-" + pad,
        Bindings = port.Bindings.ToDictionary(entry => entry.Key, entry => (IReadOnlyList<string>)[.. entry.Value.Select(input => input.Replace("SDL-0/", "SDL-" + pad + "/"))]),
    };

    public static string? ReadFile(string installation) => Files.ReadOptional(ConfigFile(installation), Files.Utf8);

    // Without contents, RPCS3 returns to having no profile.
    public static void WriteFile(string installation, string? contents)
    {
        var file = ConfigFile(installation);
        var original = Files.ReadOptional(file, Files.Utf8);
        if (contents == original) return;
        if (contents is null)
        {
            File.Delete(file);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        // This installation belongs to the user, so its first version is kept.
        if (original is not null) Files.CopyNew(file, file + ".emulagames-backup");
        Files.WriteAtomic(file, contents);
    }

    public static Controls Load(string installation) => Read(ReadFile(installation));

    public static void Save(string installation, IReadOnlyList<ControllerPort> ports) => WriteFile(installation, Change(ReadFile(installation), ports));

    public static Controls Read(string? contents)
    {
        var root = Root(contents);
        return new([.. Enumerable.Range(0, PortCount).Select(port => Read(root, port))], [DefaultPad, DefaultKeyboard]);
    }

    public static string Change(string? contents, IReadOnlyList<ControllerPort> ports)
    {
        if (ports.Count != PortCount || !ports.All(ControlsInput.IsValid) || ports.Any(port => port.Bindings.Keys.Any(button => !Layout.Any(item => item.Button == button))))
            throw new ArgumentException("Configuração de controles inválida.");
        var root = Root(contents);
        for (var port = 0; port < PortCount; port++) Write(root, port, ports[port]);

        using var output = new StringWriter { NewLine = "\n" };
        new YamlStream(new YamlDocument(root)).Save(output, false);
        return Regex.Replace(output.ToString(), @"\r?\n\.\.\.\s*\z", "\n");
    }

    // Other settings of the player, such as the sensitivity, keep the values chosen in RPCS3.
    private static void Write(YamlMappingNode root, int port, ControllerPort controls)
    {
        var current = Read(root, port);
        if (!controls.Connected)
        {
            if (Map(root, Player(port)) is not { } existing) { if (port > 0) return; }
            else if (!current.Connected) return;
            var disconnected = Ensure(root, Player(port));
            Set(disconnected, "Handler", Disconnected);
            Set(disconnected, "Device", Disconnected);
            return;
        }

        var pad = Find(controls.Device);
        if (!Knows(controls))
        {
            // Other kinds of controller are only configured in RPCS3.
            if (controls.Device != current.Device) throw new ArgumentException("Configuração de controles inválida.");
            return;
        }

        var handler = pad?.Kind.Handler ?? Keyboard;
        var settings = Layout.Where(item => controls.Bindings.ContainsKey(item.Button)).Select(item => (item.Setting, Value: ToSetting(controls.Device!, controls.Bindings[item.Button]))).ToList();
        var player = Ensure(root, Player(port));
        var config = Ensure(player, "Config");
        if (Text(player, "Handler") != handler)
        {
            foreach (var (name, value) in pad?.Kind.Initial ?? Initial(0, 0, 0, 0)) Set(config, name, new YamlScalarNode(value.ToString()));
        }
        Set(player, "Handler", handler);
        Set(player, "Device", pad is { } chosen ? chosen.Kind.Device + (chosen.Number + 1) : Keyboard);
        foreach (var (name, value) in settings) Set(config, name, value);
        // These only change with the choice, because the two sides may be different in RPCS3.
        if (pad is { } used && controls.DeadZone is { } zone && zone != DeadZone(used.Kind, config))
            foreach (var name in new[] { LeftDeadZone, RightDeadZone }) Set(config, name, new YamlScalarNode(Math.Round(zone * used.Kind.Range / 100.0).ToString()));
        var strength = controls.Vibration ? controls.VibrationStrength : 0;
        if (strength == Math.Min(Strength(config), ControllerPort.MaximumStrength) && Child(config, LargeMotor) is not null) return;
        foreach (var name in new[] { LargeMotor, SmallMotor }) Set(config, name, new YamlScalarNode(strength.ToString()));
    }
}
