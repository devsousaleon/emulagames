using EmulaGames.Domain;
using EmulaGames.Infrastructure.Consoles;

namespace EmulaGames.Tests;

public sealed class ZsnesControlsTests : IDisposable
{
    private readonly TemporaryDirectory folder = new();
    private readonly string executable;

    public ZsnesControlsTests() => executable = folder.Write(@"original\zsnesw.exe", "");

    public void Dispose() => folder.Dispose();

    private string Saved => File.ReadAllText(folder["zsnes", "zinput.cfg"]);

    [Fact]
    public void Le_as_teclas_da_instalacao_e_grava_somente_no_perfil()
    {
        const string original = "; Keys\r\npl1contrl=1\r\npl1selk=54\r\npl1startk=28\r\npl1upk=17\r\npl1Ak=272\r\npl1Atk=99\r\npl1Bk=45\r\npl2contrl=1\r\npl2upk=291\r\npl2Ak=305\r\npl3selk=54\r\n";
        folder.Write(@"original\zinput.cfg", original);
        var controls = ZsnesControls.Load(folder.Path, executable);
        var first = controls.Ports[0];
        Assert.Equal("Keyboard", first.Device);
        Assert.Equal(["Keyboard/ShiftRight"], first.Bindings["Select"]);
        Assert.Equal(["Keyboard/KeyW"], first.Bindings["Up"]);
        Assert.Equal(["SDL-0/FaceSouth"], first.Bindings["A"]);
        Assert.Empty(first.Bindings["Down"]);
        Assert.Equal("SDL-1", controls.Ports[1].Device);
        Assert.Equal(["SDL-1/DPadUp"], controls.Ports[1].Bindings["Up"]);

        ZsnesControls.Save(folder.Path, executable, [controls.Defaults[0], controls.Ports[1] with { Connected = false }]);
        Assert.Equal(original, File.ReadAllText(folder["original", "zinput.cfg"]));
        Assert.StartsWith("; Keys\r\npl1contrl=1\r\npl1selk=278\r\npl1startk=279\r\npl1upk=259\r\npl1Ak=273\r\npl1Atk=99\r\npl1Bk=272\r\npl2contrl=0\r\npl2upk=291\r\npl2Ak=305\r\npl3selk=54\r\n", Saved);
        Assert.Equal("SDL-0", ZsnesControls.Load(folder.Path, executable).Ports[0].Device);
    }

    [Fact]
    public void Sem_configuracao_usa_as_teclas_padrao_e_recusa_entradas_desconhecidas()
    {
        var ports = ZsnesControls.Load(folder.Path, executable).Ports;
        Assert.Equal(["Keyboard/ArrowUp"], ports[0].Bindings["Up"]);
        Assert.False(ports[1].Connected);
        foreach (var input in new[] { "SDL-0/Guide", "Keyboard/K", "Other/-1", "SDL-7/Start" })
            Assert.Throws<ArgumentException>(() => ZsnesControls.Save(folder.Path, executable,
                [ports[0] with { Bindings = new Dictionary<string, IReadOnlyList<string>> { ["A"] = [input] } }, ports[1]]));
        Assert.False(File.Exists(folder["zsnes", "zinput.cfg"]));
        ZsnesControls.Save(folder.Path, executable, ports);
        Assert.Contains("pl1upk=200\r\n", Saved);
        Assert.Contains("pl1selk=54\r\n", Saved);
        Assert.Contains("pl1Rk=46\r\n", Saved);
    }
}
