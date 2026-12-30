using EmulaGames.Application;
using EmulaGames.Domain;

namespace EmulaGames.Tests;

public class GameLibraryTests
{
    private static readonly string A = new('a', 24), B = new('b', 24);

    private sealed class Sources : ILibrarySources
    {
        public List<(Settings Settings, TaskCompletionSource<bool> Finish)> Scans { get; } = [];

        public Task<Installations> DetectInstallations(Settings settings) =>
            Task.FromResult(new Installations(Platforms.Consoles.ToDictionary(id => id, _ => true), true, ""));
        public Task<IReadOnlyList<BiosOption>> DiscoverBios(string directory) =>
            Task.FromResult<IReadOnlyList<BiosOption>>([new("bios.bin", "BIOS")]);
        public Task<IReadOnlyList<PcGame>> ScanPc(Settings settings) => Task.FromResult<IReadOnlyList<PcGame>>([]);

        public async Task<IReadOnlyList<ConsoleGame>> ScanConsoles(Settings settings)
        {
            var finish = new TaskCompletionSource<bool>();
            Scans.Add((settings, finish));
            await finish.Task;
            return [.. settings.GameDirectories[Platforms.Ps2].Select(path =>
                new ConsoleGame { Id = A, Console = Platforms.Ps2, Name = path, Format = "ISO", Path = path })];
        }
    }

    [Fact]
    public async Task Favoritar_durante_a_varredura_preserva_o_resultado_e_o_favorito()
    {
        var state = new AppState { Settings = new Settings().WithDirectories(Platforms.Ps2, ["jogo"]) };
        var sources = new Sources();
        var library = new GameLibrary(state, _ => Task.CompletedTask, sources, () => { });
        var refresh = library.Refresh();
        await library.SaveSettings(settings => settings with { Favorites = [A] });
        sources.Scans[0].Finish.SetResult(true);
        await refresh;
        Assert.Single(sources.Scans);
        Assert.Single(state.Games);
        Assert.Equal([A], state.Settings.Favorites);
        Assert.Equal("bios.bin", state.Settings.Ps2BiosFile);
    }

    [Fact]
    public async Task Mudar_as_pastas_durante_a_varredura_refaz_a_busca()
    {
        var state = new AppState();
        var sources = new Sources();
        var library = new GameLibrary(state, _ => Task.CompletedTask, sources, () => { });
        var refresh = library.Refresh();
        await library.SaveSettings(settings => settings.WithDirectories(Platforms.Ps2, ["novo"]));
        sources.Scans[0].Finish.SetResult(true);
        for (var attempt = 0; attempt < 200 && sources.Scans.Count < 2; attempt++) await Task.Delay(10);
        Assert.Equal(2, sources.Scans.Count);
        sources.Scans[1].Finish.SetResult(true);
        await refresh;
        Assert.Equal(["novo"], state.Games.Select(game => game.Name));
    }

    [Fact]
    public async Task Uma_falha_de_gravacao_nao_bloqueia_as_seguintes_nem_altera_o_estado()
    {
        var state = new AppState();
        var fail = true;
        var library = new GameLibrary(state, _ => fail ? Task.FromException(new IOException("disco cheio")) : Task.CompletedTask, new Sources(), () => { });
        await Assert.ThrowsAsync<IOException>(() => library.SaveSettings(settings => settings with { Favorites = [A] }));
        Assert.Empty(state.Settings.Favorites);
        fail = false;
        await library.SaveSettings(settings => settings with { Favorites = [B] });
        Assert.Equal([B], state.Settings.Favorites);
    }

    [Fact]
    public async Task Gravacoes_simultaneas_sao_acumuladas()
    {
        var state = new AppState();
        var library = new GameLibrary(state, async _ => await Task.Delay(5), new Sources(), () => { });
        await Task.WhenAll(
            library.SaveSettings(settings => settings with { Favorites = [.. settings.Favorites, A] }),
            library.SaveSettings(settings => settings with { Favorites = [.. settings.Favorites, B] }));
        Assert.Equal([A, B], state.Settings.Favorites);
    }

    [Fact]
    public void Nomes_com_hifen_vem_antes_dos_que_continuam_com_numeros() =>
        Assert.Equal(["Ps2", "SCPH-7", "scph1", "Última"], new[] { "Última", "scph1", "SCPH-7", "Ps2" }.OrderBy(name => name, NameOrder.Default));
}
