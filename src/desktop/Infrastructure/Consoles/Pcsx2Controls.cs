using System.Text.RegularExpressions;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

// Reads and changes the [Pad1] and [Pad2] sections of PCSX2.ini, which the emulator itself also edits.
internal static class Pcsx2Controls
{
    private const string Disconnected = "None", LargeMotor = "LargeMotor", SmallMotor = "SmallMotor";
    private const int PortCount = 2;

    // Name in PCSX2, input of the controller and key of the default layout.
    private static readonly (string Button, string Pad, string Key)[] Layout =
    [
        ("Up", "DPadUp", "Up"), ("Right", "DPadRight", "Right"), ("Down", "DPadDown", "Down"), ("Left", "DPadLeft", "Left"),
        ("Triangle", "FaceNorth", "I"), ("Circle", "FaceEast", "L"), ("Cross", "FaceSouth", "K"), ("Square", "FaceWest", "J"),
        ("Select", "Back", "Backspace"), ("Start", "Start", "Return"),
        ("L1", "LeftShoulder", "Q"), ("L2", "+LeftTrigger", "1"), ("R1", "RightShoulder", "E"), ("R2", "+RightTrigger", "3"),
        ("L3", "LeftStick", "2"), ("R3", "RightStick", "4"), ("Analog", "Guide", ""),
        ("LUp", "-LeftY", "W"), ("LRight", "+LeftX", "D"), ("LDown", "+LeftY", "S"), ("LLeft", "-LeftX", "A"),
        ("RUp", "-RightY", "T"), ("RRight", "+RightX", "H"), ("RDown", "+RightY", "G"), ("RLeft", "-RightX", "F"),
    ];

    private static readonly IReadOnlyList<ControllerPort> Defaults = [.. Enumerable.Range(0, PortCount).Select(port =>
        new ControllerPort(port == 0, true, Layout.ToDictionary(item => item.Button, item => (IReadOnlyList<string>)
            // Only the first player uses the keyboard, so both can play at once.
            (port == 0 && item.Key.Length > 0 ? ["SDL-0/" + item.Pad, "Keyboard/" + item.Key] : [$"SDL-{port}/{item.Pad}"]))))];

    private static string IniFile(string data) => Path.Combine(data, "pcsx2", "inis", "PCSX2.ini");

    private static string Section(int port) => "[Pad" + (port + 1) + "]";

    private static (int Start, int End) Find(List<string> lines, string section)
    {
        var start = lines.FindIndex(line => line.Trim() == section);
        if (start < 0) return (-1, -1);
        var end = lines.FindIndex(start + 1, line => Regex.IsMatch(line, @"^\s*\[.*\]\s*\z"));
        return (start, end < 0 ? lines.Count : end);
    }

    private static (string Key, string Value) Split(string line)
    {
        var separator = line.IndexOf('=');
        return separator < 0 ? ("", "") : (line.Substring(0, separator).Trim(), line.Substring(separator + 1).Trim());
    }

    private static List<string> Lines(string ini) => [.. Regex.Split(ini, @"\r?\n")];

    public static Ps2Controls Load(string data)
    {
        var lines = Lines(Files.ReadOptional(IniFile(data), Files.Utf8) ?? "");
        return new([.. Enumerable.Range(0, PortCount).Select(port =>
        {
            var (start, end) = Find(lines, Section(port));
            if (start < 0) return Defaults[port];
            var values = lines.Skip(start + 1).Take(end - start - 1).Select(Split).Where(item => item.Value.Length > 0)
                .ToLookup(item => item.Key, item => item.Value);
            // Without a type, PCSX2 only connects the first controller.
            var type = values["Type"].LastOrDefault() ?? (port == 0 ? "" : Disconnected);
            return new ControllerPort(type != Disconnected, values[LargeMotor].Any() || values[SmallMotor].Any(),
                Layout.ToDictionary(item => item.Button, item => (IReadOnlyList<string>)[.. values[item.Button].Distinct()]));
        })], Defaults);
    }

    public static void Save(string data, IReadOnlyList<ControllerPort> ports)
    {
        if (ports.Count != PortCount || !ports.All(IsValid)) throw new ArgumentException("Configuração de controles inválida.");
        var file = IniFile(data);
        var ini = Files.ReadOptional(file, Files.Utf8) ?? "";
        for (var port = 0; port < PortCount; port++) ini = Write(ini, port, ports[port]);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        Files.WriteAtomic(file, ini);
    }

    // A new profile would otherwise start with a controller that has no buttons.
    public static string AddDefaults(string ini)
    {
        var lines = Lines(ini);
        return Find(lines, Section(0)).Start < 0 ? Write(ini, 0, Defaults[0]) : ini;
    }

    private static bool IsValid(ControllerPort port) =>
        port?.Bindings is { } bindings && bindings.All(entry => Layout.Any(item => item.Button == entry.Key) && entry.Value is { Count: <= 8 } inputs
            && inputs.All(input => input is not null && Regex.IsMatch(input, @"^[\x21-\x7e][\x20-\x7e]{0,198}[\x21-\x7e]\z")));

    // Other settings of the section, such as the dead zone, keep the values chosen in PCSX2.
    private static string Write(string ini, int port, ControllerPort controls)
    {
        var lines = Lines(ini);
        var (start, end) = Find(lines, Section(port));
        if (start < 0)
        {
            if (lines[lines.Count - 1].Trim().Length > 0) lines.Add("");
            start = lines.Count;
            lines.Add(Section(port));
            lines.Add("");
            end = lines.Count;
        }

        var current = lines.GetRange(start + 1, end - start - 1);
        var type = current.Select(Split).LastOrDefault(item => item.Key == "Type").Value;
        if (!controls.Connected) type = Disconnected;
        else if (type is null or "" or Disconnected) type = "DualShock2";

        var rows = new List<string> { "Type = " + type };
        foreach (var (button, _, _) in Layout)
            if (controls.Bindings.TryGetValue(button, out var inputs)) rows.AddRange(inputs.Distinct().Select(input => button + " = " + input));
        // The motors belong to the controller that commands this player.
        var device = controls.Bindings.Values.SelectMany(inputs => inputs).Select(input => Regex.Match(input, @"^(?:SDL|XInput)-\d+(?=/)"))
            .FirstOrDefault(match => match.Success)?.Value;
        if (controls.Vibration && device is not null)
        {
            // Some controllers use other motor names, which PCSX2 has already found.
            var motors = current.Where(line => Split(line) is (LargeMotor or SmallMotor, var value) && value.StartsWith(device + "/")).ToList();
            rows.AddRange(motors.Count > 0 ? motors : [LargeMotor + " = " + device + "/LargeMotor", SmallMotor + " = " + device + "/SmallMotor"]);
        }

        var managed = new HashSet<string>(Layout.Select(item => item.Button)) { "Type", LargeMotor, SmallMotor };
        rows.AddRange(current.Where(line => !managed.Contains(Split(line).Key)));
        lines.RemoveRange(start + 1, end - start - 1);
        lines.InsertRange(start + 1, rows);
        return string.Join("\r\n", lines);
    }
}
