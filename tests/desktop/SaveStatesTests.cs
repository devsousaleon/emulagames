using System.Drawing;
using EmulaGames.Application;
using EmulaGames.Domain;
using EmulaGames.Infrastructure.Consoles;

namespace EmulaGames.Tests;

public sealed class SaveStatesTests : IDisposable
{
    private static readonly string Game = new('a', 24);
    private readonly TemporaryDirectory data = new();
    private readonly SemaphoreSlim ticks = new(0), waiting = new(0), captured = new(0);
    private readonly SaveStates states;

    public SaveStatesTests() => states = new(data.Path, () => { captured.Release(); return new(800, 600); }, token => { waiting.Release(); return ticks.WaitAsync(token); });

    public void Dispose() => data.Dispose();

    // Ends when the files were already read and the next look only depends on the test.
    private async Task Looked() => Assert.True(await waiting.WaitAsync(5000));

    private async Task Look()
    {
        ticks.Release();
        await Looked();
    }

    private void Begin(string console, string gamePath = @"C:\Jogos\Mario.sfc") => states.Begin(new()
    {
        Platform = console, Mode = LaunchModes.Game, Label = "", Application = "", Installation = new("", ""), GameId = Game,
        States = SaveStates.Source(console, data.Path, data["rpcs3"], gamePath),
    });

    private void Write(string name, string contents, int minute)
    {
        data.Write(name, contents);
        File.SetLastWriteTimeUtc(data[name], new DateTime(2026, 12, 30, 12, minute, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Cada_estado_salvo_no_jogo_ganha_uma_copia_com_imagem()
    {
        const string slot = @"ares\saves\Super Famicom\Mario.bs1";
        Write(slot, "antes do jogo", 0);
        Write(@"ares\saves\Super Famicom\Mario.ram", "save do jogo", 0);
        Begin(Platforms.Snes);
        await Looked();
        Write(slot, "primeiro", 1);
        Write(@"ares\saves\Super Famicom\Outro.bs1", "outro jogo", 1);
        await Look();
        Assert.True(await captured.WaitAsync(0));
        await Look();
        Write(slot, "segundo", 2);
        states.End();

        var saved = await states.List(Game);
        Assert.Equal(["segundo", "primeiro"], saved.Select(state => File.ReadAllText(states.StateFile(Game, state.Id))));
        // The last one was saved right before the end, so nobody saw its image.
        Assert.Null(saved[0].Image);
        Assert.StartsWith("data:image/jpeg;base64,", saved[1].Image);

        Assert.Equal(["--save-state", "9"], SaveStates.Arguments(Platforms.Snes, data.Path, @"C:\Jogos\Mario.sfc", states.StateFile(Game, saved[1].Id)));
        Assert.Equal("primeiro", File.ReadAllText(data[@"ares\saves\Super Famicom\Mario.bs9"]));
        Assert.Equal("segundo", File.ReadAllText(data[slot]));

        await states.Delete(Game, saved[0].Id);
        Assert.Single(await states.List(Game));
        Assert.Throws<InvalidOperationException>(() => states.StateFile(Game, saved[0].Id));
        Assert.Throws<InvalidOperationException>(() => states.StateFile(Game, ".."));
    }

    [Fact]
    public async Task So_os_dez_mais_recentes_ficam_guardados()
    {
        for (var minute = 0; minute < 12; minute++)
        {
            Begin(Platforms.Ps3);
            await Looked();
            Write(@"rpcs3\savestates\BLES00001\BLES00001_" + minute + ".SAVESTAT.zst", "estado " + minute, minute);
            states.End();
        }
        var saved = await states.List(Game);
        Assert.Equal(10, saved.Count);
        Assert.Equal("estado 11", File.ReadAllText(states.StateFile(Game, saved[0].Id)));
        Assert.Equal("estado 2", File.ReadAllText(states.StateFile(Game, saved[9].Id)));
    }
}
