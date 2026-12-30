using EmulaGames.Domain;
using EmulaGames.Infrastructure.Consoles;

namespace EmulaGames.Tests;

public sealed class AresControlsTests : IDisposable
{
    private readonly TemporaryDirectory folder = new();

    public void Dispose() => folder.Dispose();

    private static Controller Pad(string id) => new(id, new Dictionary<string, string> { ["FaceEast"] = "3/1", ["-LeftY"] = "0/1/Lo", ["DPadUp"] = "1/1/Lo" });

    private string Value(string key, params Controller[] connected) => AresControls.Settings(folder.Path, connected, AresControls.Load(folder.Path).Ports)["VirtualPad" + key];

    private static ControllerPort With(ControllerPort port, string button, params string[] inputs) => port with
    {
        Bindings = port.Bindings.ToDictionary(item => item.Key, item => item.Key == button ? inputs : item.Value),
    };

    [Fact]
    public void Sem_configuracao_usa_o_controle_e_as_teclas_do_ZSNES()
    {
        var controls = AresControls.Load(folder.Path);
        Assert.Equal(["SDL-0/FaceEast", "Keyboard/KeyX"], controls.Ports[0].Bindings["A"]);
        Assert.Equal(["SDL-1/FaceEast"], controls.Ports[1].Bindings["A"]);
        Assert.Equal("0x1/0/86", Value("1/Pad.Up"));
        Assert.Equal("", Value("2/B..East"));
        // The A of the Super Nintendo is the button on the right.
        Assert.Equal("aa/0/3/1;0x1/0/58", Value("1/B..East", Pad("aa/0")));
    }

    [Fact]
    public void Grava_os_botoes_escolhidos_e_desliga_um_jogador()
    {
        var ports = AresControls.Load(folder.Path).Ports;
        AresControls.Save(folder.Path, [With(ports[0], "Up", "SDL-0/-LeftY", "SDL-0/DPadUp", "Keyboard/KeyW"), ports[1] with { Connected = false }]);
        var saved = AresControls.Load(folder.Path);
        Assert.Equal(["SDL-0/-LeftY", "SDL-0/DPadUp", "Keyboard/KeyW"], saved.Ports[0].Bindings["Up"]);
        Assert.False(saved.Ports[1].Connected);
        Assert.Equal("aa/0/0/1/Lo;aa/0/1/1/Lo;0x1/0/57", Value("1/Pad.Up", Pad("aa/0"), Pad("aa/1")));
        Assert.Equal("", Value("2/B..East", Pad("aa/0"), Pad("aa/1")));
    }

    [Fact]
    public void Lembra_um_controle_desligado_sem_repetir_o_que_mudou_de_lugar()
    {
        Assert.Equal("bb/0/3/1", Value("2/B..East", Pad("aa/0"), Pad("bb/0")));
        Assert.Equal("aa/0/3/1;0x1/0/58", Value("1/B..East"));
        Assert.Equal("bb/0/3/1", Value("2/B..East", Pad("aa/0")));
        Assert.Equal("", Value("2/B..East", Pad("bb/0")));
    }

    [Fact]
    public void Recusa_entradas_desconhecidas_e_ignora_um_arquivo_danificado()
    {
        var ports = AresControls.Load(folder.Path).Ports;
        foreach (var input in new[] { "SDL-0/Outro", "Keyboard/K", "SDL-0/FaceEast\r\nVideo", "Mouse/1" })
            Assert.Throws<ArgumentException>(() => AresControls.Save(folder.Path, [With(ports[0], "A", input), ports[1]]));
        Assert.Throws<ArgumentException>(() => AresControls.Save(folder.Path, [ports[0]]));
        foreach (var contents in new[] { "{", "[]", "[null,null]", """[{"Connected":true,"Bindings":{"A":["Outro/1"]}},{"Connected":true,"Bindings":{}}]""" })
        {
            folder.Write(@"ares\controls.json", contents);
            folder.Write(@"ares\controllers.json", contents);
            Assert.Equal(["SDL-0/FaceEast", "Keyboard/KeyX"], AresControls.Load(folder.Path).Ports[0].Bindings["A"]);
            Assert.Equal("0x1/0/58", Value("1/B..East"));
        }
    }

    [Fact]
    public void Traduz_o_mapa_de_um_controle_para_o_formato_do_ares()
    {
        static SdlControllers.Binding Map(int input, int number, int minimum, int maximum, int output, int target, int from = 0, int to = 0) => new()
        {
            InputType = input, Input = number, InputMinimum = minimum, InputMaximum = maximum, OutputType = output, Output = target, OutputMinimum = from, OutputMaximum = to,
        };
        var inputs = SdlControllers.Translate(
        [
            Map(1, 4, 0, 0, 1, 0), Map(3, 0, 1, 0, 1, 11), Map(3, 0, 2, 0, 1, 14), Map(3, 1, 8, 0, 1, 13),
            Map(2, 1, -32768, 32767, 2, 1, -32768, 32767), Map(2, 2, 32767, -32768, 2, 0, -32768, 32767),
            Map(2, 5, -32768, 32767, 2, 4, 0, 32767), Map(1, 9, 0, 0, 2, 5, 0, 32767), Map(1, 9, 0, 0, 1, 30),
        ]);
        Assert.Equal("""
            +LeftTrigger=0/5/Hi +LeftX=0/2/Lo +LeftY=0/1/Hi +RightTrigger=3/9 -LeftX=0/2/Hi -LeftY=0/1/Lo DPadLeft=1/2/Lo DPadRight=1/0/Hi DPadUp=1/1/Lo FaceSouth=3/4
            """, string.Join(" ", inputs.Select(item => item.Key + "=" + item.Value).OrderBy(item => item, StringComparer.Ordinal)));
    }
}
