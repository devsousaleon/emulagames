using System.Text.RegularExpressions;
using EmulaGames.Domain;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace EmulaGames.Infrastructure.Consoles;

// Reads and changes the global controller profile of RPCS3, which the emulator itself also edits.
internal static class Rpcs3Controls
{
    private const string Keyboard = "Keyboard", XInput = "XInput", Disconnected = "Null", Unknown = "Other/";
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

    private static readonly Dictionary<string, string> PadNames = new()
    {
        ["FaceSouth"] = "A", ["FaceEast"] = "B", ["FaceWest"] = "X", ["FaceNorth"] = "Y", ["LeftShoulder"] = "LB", ["RightShoulder"] = "RB",
        ["+LeftTrigger"] = "LT", ["+RightTrigger"] = "RT", ["Back"] = "Back", ["Start"] = "Start", ["LeftStick"] = "LS", ["RightStick"] = "RS", ["Guide"] = "Guide",
        ["DPadUp"] = "Up", ["DPadDown"] = "Down", ["DPadLeft"] = "Left", ["DPadRight"] = "Right",
        ["-LeftX"] = "LS X-", ["+LeftX"] = "LS X+", ["-LeftY"] = "LS Y+", ["+LeftY"] = "LS Y-",
        ["-RightX"] = "RS X-", ["+RightX"] = "RS X+", ["-RightY"] = "RS Y+", ["+RightY"] = "RS Y-",
    };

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

    private static readonly Dictionary<string, string> PadInputs = PadNames.ToDictionary(item => item.Value, item => item.Key);
    private static readonly Dictionary<string, string> KeyInputs = KeyNames.GroupBy(item => item.Value).ToDictionary(group => group.Key, group => group.First().Key);

    private static readonly ControllerPort DefaultPad = new(true, true, Layout.ToDictionary(item => item.Button, item => (IReadOnlyList<string>)
        (item.Button == "PS" ? ["SDL-0/Back & SDL-0/Start", "SDL-0/Guide"] : ["SDL-0/" + item.Pad])), "SDL-0");
    private static readonly ControllerPort DefaultKeyboard = new(true, true,
        Layout.ToDictionary(item => item.Button, item => (IReadOnlyList<string>)["Keyboard/" + item.Key]), Keyboard);

    private static string ConfigFile(string executable)
    {
        if (!File.Exists(executable)) throw new InvalidOperationException("Selecione o executável do RPCS3 em Configurações.");
        var folder = Path.Combine(Paths.Directory(executable), "config", "input_configs");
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
        if (device != Keyboard) return PadInputs.TryGetValue(name, out var input) ? device + "/" + input : Unknown + name;
        if (KeyInputs.TryGetValue(name, out var key)) return "Keyboard/" + key;
        return Regex.IsMatch(name, @"^Num\+\d\z") ? "Keyboard/Numpad" + name[4] : "Keyboard/" + name;
    }

    private static string? ToName(string device, string input)
    {
        if (input.StartsWith(Unknown)) return input.Substring(Unknown.Length);
        if (!input.StartsWith(device + "/")) return null;
        var name = input.Substring(device.Length + 1);
        if (device != Keyboard) return PadNames.TryGetValue(name, out var button) ? button : null;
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
        var device = handler == Keyboard ? Keyboard : handler == XInput && number.Success ? "SDL-" + (int.Parse(number.Groups[1].Value) - 1) : handler;
        var config = Map(player, "Config") ?? new YamlMappingNode();
        return new(true, Text(config, LargeMotor) != "0" || Text(config, SmallMotor) != "0", Layout.ToDictionary(item => item.Button,
            item => (IReadOnlyList<string>)[.. Split(Text(config, item.Setting), ',').Select(combo => string.Join(" & ", Split(combo, '&').Select(name => FromName(device, name))))]), device);
    }

    private static ControllerPort On(ControllerPort port, int pad) => port with
    {
        Device = "SDL-" + pad,
        Bindings = port.Bindings.ToDictionary(entry => entry.Key, entry => (IReadOnlyList<string>)[.. entry.Value.Select(input => input.Replace("SDL-0/", "SDL-" + pad + "/"))]),
    };

    public static Controls Load(string executable)
    {
        var root = Root(Files.ReadOptional(ConfigFile(executable), Files.Utf8));
        return new([.. Enumerable.Range(0, PortCount).Select(port => Read(root, port))], [DefaultPad, DefaultKeyboard]);
    }

    public static void Save(string executable, IReadOnlyList<ControllerPort> ports)
    {
        if (ports.Count != PortCount || !ports.All(ControlsInput.IsValid) || ports.Any(port => port.Bindings.Keys.Any(button => !Layout.Any(item => item.Button == button))))
            throw new ArgumentException("Configuração de controles inválida.");
        var file = ConfigFile(executable);
        var original = Files.ReadOptional(file, Files.Utf8);
        var root = Root(original);
        for (var port = 0; port < PortCount; port++) Write(root, port, ports[port]);

        Directory.CreateDirectory(Path.GetDirectoryName(file));
        // This installation belongs to the user, so its first version is kept.
        if (original is not null) Files.CopyNew(file, file + ".emulagames-backup");
        using var output = new StringWriter { NewLine = "\n" };
        new YamlStream(new YamlDocument(root)).Save(output, false);
        Files.WriteAtomic(file, Regex.Replace(output.ToString(), @"\r?\n\.\.\.\s*\z", "\n"));
    }

    // Other settings of the player, such as the dead zones, keep the values chosen in RPCS3.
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

        var pad = Regex.Match(controls.Device ?? "", @"^SDL-([0-3])\z");
        if (!pad.Success && controls.Device != Keyboard)
        {
            // Other kinds of controller are only configured in RPCS3.
            if (controls.Device != current.Device) throw new ArgumentException("Configuração de controles inválida.");
            return;
        }

        var handler = pad.Success ? XInput : Keyboard;
        var settings = Layout.Where(item => controls.Bindings.ContainsKey(item.Button)).Select(item => (item.Setting, Value: ToSetting(controls.Device!, controls.Bindings[item.Button]))).ToList();
        var player = Ensure(root, Player(port));
        var config = Ensure(player, "Config");
        if (Text(player, "Handler") != handler)
        {
            // Each kind of device has its own scale, with the values that RPCS3 uses when it is chosen.
            foreach (var (name, value) in new[]
            {
                ("Left Stick Deadzone", 7849), ("Right Stick Deadzone", 8689), ("Left Stick Anti-Deadzone", 4259), ("Right Stick Anti-Deadzone", 4259),
                ("Left Trigger Threshold", 30), ("Right Trigger Threshold", 30),
            }) Set(config, name, new YamlScalarNode(pad.Success ? value.ToString() : "0"));
        }
        Set(player, "Handler", handler);
        Set(player, "Device", pad.Success ? "XInput Pad #" + (int.Parse(pad.Groups[1].Value) + 1) : Keyboard);
        foreach (var (name, value) in settings) Set(config, name, value);
        if (controls.Vibration == current.Vibration && Child(config, LargeMotor) is not null) return;
        foreach (var name in new[] { LargeMotor, SmallMotor }) Set(config, name, new YamlScalarNode(controls.Vibration ? "100" : "0"));
    }
}
