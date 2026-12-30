using EmulaGames.Domain;
using EmulaGames.Infrastructure.Consoles;

namespace EmulaGames.Tests;

public sealed class Pcsx2ControlsTests : IDisposable
{
    private readonly TemporaryDirectory folder = new();

    public void Dispose() => folder.Dispose();

    private string Ini => File.ReadAllText(folder["pcsx2", "inis", "PCSX2.ini"]);

    private static ControllerPort With(ControllerPort port, string button, params string[] inputs)
    {
        var bindings = port.Bindings.ToDictionary(entry => entry.Key, entry => entry.Value);
        bindings[button] = inputs;
        return port with { Bindings = bindings };
    }

    [Fact]
    public void Um_perfil_novo_comeca_com_controle_e_teclado()
    {
        var controls = Pcsx2Controls.Load(folder.Path);
        Assert.Equal(["SDL-0/FaceSouth", "Keyboard/K"], controls.Ports[0].Bindings["Cross"]);
        Assert.Equal(["SDL-1/FaceSouth"], controls.Ports[1].Bindings["Cross"]);
        Assert.Equal([true, false], controls.Ports.Select(port => port.Connected));

        var ini = Pcsx2Controls.AddDefaults("[UI]\r\nA = 1\r\n");
        Assert.StartsWith("[UI]\r\nA = 1\r\n", ini);
        Assert.Contains("[Pad1]\r\nType = DualShock2\r\n", ini);
        Assert.Contains("Cross = SDL-0/FaceSouth\r\nCross = Keyboard/K\r\n", ini);
        Assert.Contains("LargeMotor = SDL-0/LargeMotor\r\n", ini);
        Assert.Equal(ini, Pcsx2Controls.AddDefaults(ini));
    }

    [Fact]
    public void Salvar_troca_os_botoes_e_preserva_o_resto_do_arquivo()
    {
        folder.Write(@"pcsx2\inis\PCSX2.ini",
            "[UI]\nTheme = dark\n\n[Pad1]\nType = Guitar\nDeadzone = 0.2\nCross = SDL-0/FaceSouth\nCross = Keyboard/K\nLargeMotor = SDL-0/LargeMotor\nMacro1 = Keyboard/M\n\n[Hotkeys]\nCross = Keyboard/P\n");
        var controls = Pcsx2Controls.Load(folder.Path);
        Assert.Equal(["SDL-0/FaceSouth", "Keyboard/K"], controls.Ports[0].Bindings["Cross"]);
        Assert.Empty(controls.Ports[0].Bindings["Circle"]);

        Pcsx2Controls.Save(folder.Path, [With(controls.Ports[0], "Cross", "SDL-1/FaceEast") with { Vibration = true }, controls.Ports[1] with { Connected = true }]);
        Assert.Contains("[Pad1]\r\nType = Guitar\r\nCross = SDL-1/FaceEast\r\nLargeMotor = SDL-1/LargeMotor\r\nSmallMotor = SDL-1/SmallMotor\r\nDeadzone = 0.2\r\nMacro1 = Keyboard/M\r\n", Ini);
        Assert.Contains("[UI]\r\nTheme = dark\r\n", Ini);
        Assert.Contains("[Hotkeys]\r\nCross = Keyboard/P\r\n", Ini);
        Assert.Contains("[Pad2]\r\nType = DualShock2\r\n", Ini);

        var saved = Pcsx2Controls.Load(folder.Path);
        Assert.Equal(["SDL-1/FaceEast"], saved.Ports[0].Bindings["Cross"]);
        Assert.True(saved.Ports[1].Connected);
        Pcsx2Controls.Save(folder.Path, [saved.Ports[0] with { Vibration = false }, saved.Ports[1] with { Connected = false }]);
        Assert.DoesNotContain("SDL-1/LargeMotor\r\nSmallMotor = SDL-1/SmallMotor\r\nDeadzone", Ini);
        Assert.Contains("[Pad2]\r\nType = None\r\n", Ini);
    }

    [Fact]
    public void Salvar_preserva_os_motores_do_mesmo_controle()
    {
        folder.Write(@"pcsx2\inis\PCSX2.ini", "[Pad1]\nCross = SDL-0/FaceSouth\nLargeMotor = SDL-0/Haptic\n");
        var ports = Pcsx2Controls.Load(folder.Path).Ports;
        Pcsx2Controls.Save(folder.Path, [With(ports[0], "Circle", "Keyboard/L"), ports[1]]);
        Assert.Contains("LargeMotor = SDL-0/Haptic\r\n", Ini);
        Assert.DoesNotContain("SDL-0/SmallMotor", Ini);
    }

    [Fact]
    public void Zona_morta_e_forca_da_vibracao()
    {
        folder.Write(@"pcsx2\inis\PCSX2.ini", "[Pad1]\nCross = SDL-0/FaceSouth\nLargeMotor = SDL-0/LargeMotor\nDeadzone = 0.153\nLargeMotorScale = 0.8\nAxisScale = 1.33\n");
        var ports = Pcsx2Controls.Load(folder.Path).Ports;
        Assert.Equal((15, 100), (ports[0].DeadZone, ports[0].VibrationStrength));
        Pcsx2Controls.Save(folder.Path, ports);
        Assert.Contains("Deadzone = 0.153\r\n", Ini);
        Assert.Contains("LargeMotorScale = 0.8\r\n", Ini);
        Pcsx2Controls.Save(folder.Path, [ports[0] with { DeadZone = 25, VibrationStrength = 50 }, ports[1]]);
        Assert.Contains("Deadzone = 0.25\r\nLargeMotorScale = 0.50\r\nSmallMotorScale = 0.50\r\nAxisScale = 1.33\r\n", Ini);
        Assert.DoesNotContain("0.153", Ini);
        Assert.Equal((25, 50), (Pcsx2Controls.Load(folder.Path).Ports[0].DeadZone, Pcsx2Controls.Load(folder.Path).Ports[0].VibrationStrength));
    }

    [Theory]
    [InlineData("Cross", "Keyboard/K\r\n[UI]")]
    [InlineData("Cross", "")]
    [InlineData("Type", "None")]
    public void Entrada_invalida_nao_altera_o_arquivo(string button, string input)
    {
        folder.Write(@"pcsx2\inis\PCSX2.ini", "[Pad1]\n");
        var ports = Pcsx2Controls.Load(folder.Path).Defaults;
        Assert.Throws<ArgumentException>(() => Pcsx2Controls.Save(folder.Path, [With(ports[0], button, input), ports[1]]));
        Assert.Throws<ArgumentException>(() => Pcsx2Controls.Save(folder.Path, []));
        Assert.Equal("[Pad1]\n", Ini);
    }
}
