using System.Globalization;
using System.Text.RegularExpressions;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

// Reads and changes the [Pad1] and [Pad2] sections of PCSX2.ini, which the emulator itself also edits.
internal static class Pcsx2Controls
{
    private const string Disconnected = "None", LargeMotor = "LargeMotor", SmallMotor = "SmallMotor", DeadZone = "Deadzone";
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
            (port == 0 && item.Key.Length > 0 ? ["SDL-0/" + item.Pad, "Keyboard/" + item.Key] : [$"SDL-{port}/{item.Pad}"])), null, 0))];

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

    // The fractions of PCSX2 are percentages in EmulaGames.
    private static int Percent(string? value, int fallback) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && number is >= 0 and <= 10 ? (int)Math.Round(number * 100) : fallback;

    private static (int DeadZone, int Strength) Levels(ILookup<string, string> values)
    {
        var strength = new[] { LargeMotor, SmallMotor }.Max(motor => Percent(values[motor + "Scale"].LastOrDefault(), 100));
        return (Math.Min(Percent(values[DeadZone].LastOrDefault(), 0), ControllerPort.MaximumDeadZone), Math.Min(strength, ControllerPort.MaximumStrength));
    }

    // Only the part of the file that belongs to the controllers.
    public static string? ReadSections(string data)
    {
        if (Files.ReadOptional(IniFile(data), Files.Utf8) is not { } ini) return null;
        var lines = Lines(ini);
        return string.Join("\r\n", Enumerable.Range(0, PortCount).Select(port => Find(lines, Section(port))).Where(item => item.Start >= 0)
            .SelectMany(item => lines.GetRange(item.Start, item.End - item.Start)));
    }

    public static void WriteSections(string data, string sections)
    {
        var file = IniFile(data);
        var original = Files.ReadOptional(file, Files.Utf8) ?? "";
        var lines = Lines(original);
        var source = Lines(sections);
        for (var port = 0; port < PortCount; port++)
        {
            var (start, end) = Find(lines, Section(port));
            var (from, to) = Find(source, Section(port));
            if (start >= 0) lines.RemoveRange(start, end - start);
            if (from < 0) continue;
            if (start < 0)
            {
                if (lines[lines.Count - 1].Trim().Length > 0) lines.Add("");
                start = lines.Count;
            }
            lines.InsertRange(start, source.GetRange(from, to - from));
        }
        var ini = string.Join("\r\n", lines);
        if (ini == original) return;
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        Files.WriteAtomic(file, ini);
    }

    public static Controls Load(string data) => Read(Files.ReadOptional(IniFile(data), Files.Utf8) ?? "");

    public static Controls Read(string ini)
    {
        var lines = Lines(ini);
        return new([.. Enumerable.Range(0, PortCount).Select(port =>
        {
            var (start, end) = Find(lines, Section(port));
            if (start < 0) return Defaults[port];
            var values = lines.Skip(start + 1).Take(end - start - 1).Select(Split).Where(item => item.Value.Length > 0)
                .ToLookup(item => item.Key, item => item.Value);
            // Without a type, PCSX2 only connects the first controller.
            var type = values["Type"].LastOrDefault() ?? (port == 0 ? "" : Disconnected);
            var (deadZone, strength) = Levels(values);
            return new ControllerPort(type != Disconnected, strength > 0 && (values[LargeMotor].Any() || values[SmallMotor].Any()),
                Layout.ToDictionary(item => item.Button, item => (IReadOnlyList<string>)[.. values[item.Button].Distinct()]), null, deadZone, strength > 0 ? strength : 100);
        })], Defaults);
    }

    public static void Save(string data, IReadOnlyList<ControllerPort> ports)
    {
        var file = IniFile(data);
        var ini = Change(Files.ReadOptional(file, Files.Utf8) ?? "", ports);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        Files.WriteAtomic(file, ini);
    }

    public static string Change(string ini, IReadOnlyList<ControllerPort> ports)
    {
        if (ports.Count != PortCount || !ports.All(ControlsInput.IsValid) || ports.Any(port => port.Bindings.Keys.Any(button => !Layout.Any(item => item.Button == button))))
            throw new ArgumentException("Configuração de controles inválida.");
        for (var port = 0; port < PortCount; port++) ini = Write(ini, port, ports[port]);
        return ini;
    }

    // A new profile would otherwise start with a controller that has no buttons.
    public static string AddDefaults(string ini)
    {
        var lines = Lines(ini);
        return Find(lines, Section(0)).Start < 0 ? Write(ini, 0, Defaults[0]) : ini;
    }

    // Other settings of the section, such as the sensitivity, keep the values chosen in PCSX2.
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
        // These only change with the choice, because PCSX2 accepts more values than EmulaGames shows.
        var (deadZone, strength) = Levels(current.Select(Split).ToLookup(item => item.Key, item => item.Value));
        if (controls.DeadZone is { } zone && zone != deadZone) Level(DeadZone, zone);
        if (controls.Vibration && controls.VibrationStrength != strength)
            foreach (var motor in new[] { LargeMotor, SmallMotor }) Level(motor + "Scale", controls.VibrationStrength);
        rows.AddRange(current.Where(line => !managed.Contains(Split(line).Key)));
        lines.RemoveRange(start + 1, end - start - 1);
        lines.InsertRange(start + 1, rows);
        return string.Join("\r\n", lines);

        void Level(string name, int percent)
        {
            managed.Add(name);
            rows.Add(name + " = " + (percent / 100.0).ToString("0.00", CultureInfo.InvariantCulture));
        }
    }
}
