using EmulaGames.Domain;
using EmulaGames.Infrastructure.Consoles;

namespace EmulaGames.Tests;

public sealed class Rpcs3ControlsTests : IDisposable
{
    private readonly TemporaryDirectory folder = new();

    public void Dispose() => folder.Dispose();

    private const string Profile = """
        Player 1 Input:
          Handler: XInput
          Device: "XInput Pad #1"
          Config:
            Left Stick Left: LS X-
            PS Button: "Back&Start,Guide"
            Cross: A
            Circle: Paddle
            Left Stick Deadzone: 1234
            Blink LED when battery is below 20%: true
            Large Vibration Motor Multiplier: 80
            Small Vibration Motor Multiplier: 80
          Buddy Device: ""
        Player 2 Input:
          Handler: "Null"
          Device: "Null"
        Player 3 Input:
          Handler: DualSense
          Device: "DualSense Pad #1"
        """;

    private string Saved => File.ReadAllText(folder["config", "input_configs", "global", "Meu.yml"]).Replace("\r\n", "\n");

    private void WriteProfile()
    {
        folder.Write(@"config\input_configs\active_input_configurations.yml", "Active Configurations:\n  global: Meu");
        folder.Write(@"config\input_configs\global\Meu.yml", Profile);
    }

    private static ControllerPort With(ControllerPort port, string button, params string[] inputs)
    {
        var bindings = port.Bindings.ToDictionary(entry => entry.Key, entry => entry.Value);
        bindings[button] = inputs;
        return port with { Bindings = bindings };
    }

    [Fact]
    public void Le_o_perfil_ativo_com_os_nomes_do_aplicativo()
    {
        WriteProfile();
        var ports = Rpcs3Controls.Load(folder.Path).Ports;
        Assert.Equal("SDL-0", ports[0].Device);
        Assert.Equal(["SDL-0/FaceSouth"], ports[0].Bindings["Cross"]);
        Assert.Equal(["SDL-0/-LeftX"], ports[0].Bindings["LLeft"]);
        Assert.Equal(["SDL-0/Back & SDL-0/Start", "SDL-0/Guide"], ports[0].Bindings["PS"]);
        Assert.Equal(["Other/Paddle"], ports[0].Bindings["Circle"]);
        Assert.False(ports[1].Connected);
        Assert.Equal("SDL-1", ports[1].Device);
    }

    [Fact]
    public void Salvar_altera_os_botoes_e_preserva_o_resto()
    {
        WriteProfile();
        var ports = Rpcs3Controls.Load(folder.Path).Ports;
        Rpcs3Controls.Save(folder.Path, [With(ports[0], "Cross", "SDL-0/FaceEast"), ports[1]]);
        Assert.Contains("Cross: \"B\"\n", Saved);
        Assert.Contains("PS Button: \"Back&Start,Guide\"\n", Saved);
        Assert.Contains("Circle: \"Paddle\"\n", Saved);
        Assert.Contains("Left Stick Deadzone: 1234\n", Saved);
        Assert.Contains("Large Vibration Motor Multiplier: 80\n", Saved);
        Assert.Contains("Blink LED when battery is below 20%: true\n", Saved);
        Assert.Contains("Player 2 Input:\n  Handler: \"Null\"\n  Device: \"Null\"\n", Saved);
        Assert.Contains("Player 3 Input:\n  Handler: DualSense\n  Device: \"DualSense Pad #1\"\n", Saved);
        Assert.DoesNotContain("...", Saved);
        Assert.Equal(Profile, File.ReadAllText(folder["config", "input_configs", "global", "Meu.yml.emulagames-backup"]));
    }

    [Fact]
    public void Teclado_no_segundo_jogador_e_vibracao_desligada()
    {
        WriteProfile();
        var controls = Rpcs3Controls.Load(folder.Path);
        var keyboard = With(controls.Defaults[1], "Cross", "Keyboard/Numpad4", "Keyboard/PageDown", "Keyboard/Comma");
        Rpcs3Controls.Save(folder.Path, [controls.Ports[0] with { Vibration = false }, keyboard]);
        Assert.Contains("Large Vibration Motor Multiplier: 0\n", Saved);
        Assert.Contains("Player 2 Input:\n  Handler: \"Keyboard\"\n  Device: \"Keyboard\"\n", Saved);
        Assert.Contains("Left Stick Deadzone: 0\n", Saved);
        Assert.Contains("Right Stick Left: \"Del\"\n", Saved);
        Assert.Contains("Cross: \"Num+4,PgDown,,\"\n", Saved);

        var port = Rpcs3Controls.Load(folder.Path).Ports[1];
        Assert.Equal("Keyboard", port.Device);
        Assert.Equal(["Keyboard/Delete"], port.Bindings["RLeft"]);
        Assert.Equal(["Keyboard/Numpad4", "Keyboard/PageDown", "Keyboard/Comma"], port.Bindings["Cross"]);
        Rpcs3Controls.Save(folder.Path, [port, port with { Connected = false }]);
        Assert.Contains("Player 2 Input:\n  Handler: \"Null\"\n  Device: \"Null\"\n", Saved);
    }

    [Theory]
    [InlineData("DualSense-0", "DualSense", "DualSense Pad #1")]
    [InlineData("DualShock4-1", "DualShock 4", "DS4 Pad #2")]
    public void Controles_de_PlayStation_usam_o_suporte_do_RPCS3(string device, string handler, string name)
    {
        WriteProfile();
        var controls = Rpcs3Controls.Load(folder.Path);
        var port = controls.Defaults[0] with
        {
            Device = device, Bindings = controls.Defaults[0].Bindings.ToDictionary(entry => entry.Key, entry => (IReadOnlyList<string>)[.. entry.Value.Select(input => input.Replace("SDL-0", device))]),
        };
        Rpcs3Controls.Save(folder.Path, [port, controls.Ports[1]]);
        Assert.Contains("Player 1 Input:\n  Handler: \"" + handler + "\"\n  Device: \"" + name + "\"\n", Saved);
        Assert.Contains("Cross: \"Cross\"\n", Saved);
        Assert.Contains("Select: \"Share\"\n", Saved);
        Assert.Contains("PS Button: \"Share&Options,PS Button\"\n", Saved);
        Assert.Contains("Left Stick Up: \"LS Y+\"\n", Saved);
        // 24% on a scale up to 255.
        Assert.Contains("Left Stick Deadzone: 61\n", Saved);
        Assert.Contains("Right Stick Anti-Deadzone: 33\n", Saved);
        var saved = Rpcs3Controls.Load(folder.Path).Ports[0];
        Assert.Equal((device, 24), (saved.Device, saved.DeadZone));
        Assert.Equal(port.Bindings["PS"], saved.Bindings["PS"]);
    }

    [Fact]
    public void Zona_morta_e_forca_da_vibracao()
    {
        WriteProfile();
        var ports = Rpcs3Controls.Load(folder.Path).Ports;
        Assert.Equal((4, 80, true), (ports[0].DeadZone, ports[0].VibrationStrength, ports[0].Vibration));
        Rpcs3Controls.Save(folder.Path, [ports[0] with { DeadZone = 10, VibrationStrength = 150 }, ports[1]]);
        Assert.Contains("Left Stick Deadzone: 3277\n", Saved);
        Assert.Contains("Right Stick Deadzone: 3277\n", Saved);
        Assert.Contains("Small Vibration Motor Multiplier: 150\n", Saved);
        Assert.Throws<ArgumentException>(() => Rpcs3Controls.Save(folder.Path, [ports[0] with { DeadZone = 91 }, ports[1]]));
        Assert.Throws<ArgumentException>(() => Rpcs3Controls.Save(folder.Path, [ports[0] with { VibrationStrength = 0 }, ports[1]]));
    }

    [Fact]
    public void Dispositivo_do_emulador_nao_e_alterado()
    {
        folder.Write(@"config\input_configs\global\Default.yml", "Player 1 Input:\n  Handler: MMJoystick\n  Device: \"Joystick #1\"\n  Config:\n    Cross: Button 1\n");
        var ports = Rpcs3Controls.Load(folder.Path).Ports;
        Assert.Equal("MMJoystick", ports[0].Device);
        Rpcs3Controls.Save(folder.Path, ports);
        var saved = File.ReadAllText(folder["config", "input_configs", "global", "Default.yml"]);
        Assert.Contains("Handler: MMJoystick", saved);
        Assert.Contains("Cross: Button 1", saved);
        Assert.Throws<ArgumentException>(() => Rpcs3Controls.Save(folder.Path, [ports[0] with { Device = "Inventado" }, ports[1]]));
    }

    [Fact]
    public void Instalacao_nova_comeca_com_o_teclado_e_recusa_entradas_invalidas()
    {
        var ports = Rpcs3Controls.Load(folder.Path).Ports;
        Assert.Equal("Keyboard", ports[0].Device);
        Assert.Throws<ArgumentException>(() => Rpcs3Controls.Save(folder.Path, [With(ports[0], "Cross", "SDL-0/FaceSouth"), ports[1]]));
        Assert.Throws<ArgumentException>(() => Rpcs3Controls.Save(folder.Path, [With(ports[0], "Cross", "Keyboard/X\nA: 1"), ports[1]]));
        Assert.Throws<ArgumentException>(() => Rpcs3Controls.Save(folder.Path, [With(ports[0], "Analog", "Keyboard/X"), ports[1]]));
        Assert.False(Directory.Exists(folder["config"]));
        Rpcs3Controls.Save(folder.Path, ports);
        Assert.Equal(["Keyboard/X"], Rpcs3Controls.Load(folder.Path).Ports[0].Bindings["Cross"]);
    }
}
