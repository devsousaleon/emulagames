using EmulaGames.Domain;
using EmulaGames.Infrastructure.Consoles;

namespace EmulaGames.Tests;

public sealed class GameControlsTests : IDisposable
{
    private static readonly string Game = new('a', 24), Other = new('b', 24);
    private readonly TemporaryDirectory folder = new();

    public void Dispose() => folder.Dispose();

    private string Ini => File.ReadAllText(folder["pcsx2", "inis", "PCSX2.ini"]);

    private string Rpcs3Profile(string installation = "ps3") => File.ReadAllText(folder[installation, "config", "input_configs", "global", "Default.yml"]);

    private static IReadOnlyList<ControllerPort> With(Controls controls, string button, params string[] inputs)
    {
        var bindings = controls.Ports[0].Bindings.ToDictionary(entry => entry.Key, entry => entry.Value);
        bindings[button] = inputs;
        return [controls.Ports[0] with { Bindings = bindings }, controls.Ports[1]];
    }

    private Controls Load(string console, string? game = null, string installation = "ps3") => GameControls.Load(folder.Path, console, folder[installation], game);

    private void Save(string console, string? game, IReadOnlyList<ControllerPort>? ports) => GameControls.Save(folder.Path, console, folder["ps3"], game, ports);

    private void Apply(string console, string? game, string installation = "ps3") => GameControls.Apply(folder.Path, console, folder[installation], game);

    [Fact]
    public void O_jogo_de_PS2_usa_os_proprios_controles_e_os_gerais_voltam_depois()
    {
        const string original = "[UI]\r\nTheme = dark\r\n\r\n[Pad1]\r\nType = DualShock2\r\nCross = SDL-0/FaceSouth\r\nMacro1 = Keyboard/M\r\n\r\n[Hotkeys]\r\nA = Keyboard/P\r\n";
        folder.Write(@"pcsx2\inis\PCSX2.ini", original);
        Assert.False(Load("ps2", Game).Own);
        Save("ps2", Game, With(Load("ps2", Game), "Cross", "SDL-0/FaceEast"));
        Assert.True(Load("ps2", Game).Own);
        Assert.Equal(original, Ini);

        Apply("ps2", Game);
        Assert.Contains("Cross = SDL-0/FaceEast\r\n", Ini);
        Assert.Contains("Macro1 = Keyboard/M\r\n", Ini);
        Assert.Contains("[UI]\r\nTheme = dark\r\n", Ini);
        Assert.Equal(["SDL-0/FaceSouth"], Load("ps2").Ports[0].Bindings["Cross"]);

        // Changing the general controls while the file has the ones of the game.
        Save("ps2", null, With(Load("ps2"), "Circle", "SDL-0/FaceWest"));
        Assert.DoesNotContain("Circle = SDL-0/FaceWest", Ini);
        File.WriteAllText(folder["pcsx2", "inis", "PCSX2.ini"], Ini.Replace("Theme = dark", "Theme = light"));
        Apply("ps2", Other);
        Assert.Contains("Cross = SDL-0/FaceSouth\r\n", Ini);
        Assert.Contains("Circle = SDL-0/FaceWest\r\n", Ini);
        Assert.Contains("Theme = light", Ini);
        Assert.DoesNotContain("Cross = SDL-0/FaceEast", Ini);
    }

    [Fact]
    public void Sem_alterar_os_gerais_o_arquivo_do_PS2_volta_igual()
    {
        const string original = "[UI]\r\nTheme = dark\r\n\r\n[Pad1]\r\nType = DualShock2\r\nCross = SDL-0/FaceSouth\r\n\r\n[Pad2]\r\nType = None\r\n\r\n[Hotkeys]\r\nA = Keyboard/P\r\n";
        folder.Write(@"pcsx2\inis\PCSX2.ini", original);
        Save("ps2", Game, With(Load("ps2"), "Cross", "SDL-0/FaceEast"));
        Apply("ps2", Game);
        Apply("ps2", Game);
        Assert.NotEqual(original, Ini);
        Apply("ps2", null);
        Assert.Equal(original, Ini);
    }

    [Fact]
    public void O_PS3_guarda_o_perfil_de_cada_instalacao()
    {
        const string profile = "Player 1 Input:\n  Handler: Keyboard\n  Device: Keyboard\n  Config:\n    Cross: X\n";
        folder.Write(@"ps3\config\input_configs\global\Default.yml", profile);
        folder.Write(@"outro\config\input_configs\global\Default.yml", profile);
        Save("ps3", Game, With(Load("ps3"), "Cross", "Keyboard/P"));
        Apply("ps3", Game);
        Assert.Contains("Cross: \"P\"", Rpcs3Profile());
        Assert.Equal(["Keyboard/X"], Load("ps3").Ports[0].Bindings["Cross"]);

        Apply("ps3", Game, "outro");
        Assert.Equal(profile, Rpcs3Profile());
        Assert.Contains("Cross: \"P\"", Rpcs3Profile("outro"));
        Save("ps3", Game, null);
        Assert.False(Load("ps3", Game).Own);
        Apply("ps3", Game, "outro");
        Assert.Equal(profile, Rpcs3Profile("outro"));
    }

    [Fact]
    public void Sem_perfil_anterior_o_arquivo_do_PS3_deixa_de_existir()
    {
        Save("ps3", Game, With(Load("ps3"), "Cross", "Keyboard/P"));
        Apply("ps3", Game);
        Assert.Contains("Cross: \"P\"", Rpcs3Profile());
        Apply("ps3", null);
        Assert.False(File.Exists(folder["ps3", "config", "input_configs", "global", "Default.yml"]));
    }

    [Fact]
    public void O_Super_Nintendo_escolhe_os_controles_ao_abrir()
    {
        Save("snes", Game, With(Load("snes"), "A", "Keyboard/KeyP"));
        Assert.Equal(["Keyboard/KeyP"], GameControls.ForAres(folder.Path, Game)[0].Bindings["A"]);
        Assert.Equal(["SDL-0/FaceEast", "Keyboard/KeyX"], GameControls.ForAres(folder.Path, Other)[0].Bindings["A"]);
        Assert.Throws<ArgumentException>(() => Save("snes", Game, With(Load("snes"), "A", "Keyboard/Inventada")));
    }

    [Fact]
    public void Arquivo_danificado_nao_impede_o_jogo_de_abrir()
    {
        folder.Write(@"pcsx2\inis\PCSX2.ini", "[Pad1]\r\nCross = SDL-0/FaceSouth\r\n");
        folder.Write(@"controls\" + Game + ".json", "{");
        Apply("ps2", Game);
        Assert.False(Load("ps2", Game).Own);
        Assert.Throws<ArgumentException>(() => Save("ps2", null, null));
        Assert.Equal("[Pad1]\r\nCross = SDL-0/FaceSouth\r\n", Ini);
    }
}
