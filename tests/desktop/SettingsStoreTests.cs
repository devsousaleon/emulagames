using EmulaGames.Domain;
using EmulaGames.Infrastructure;

namespace EmulaGames.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private static readonly string A = new('a', 24);
    private readonly TemporaryDirectory home = new();
    private string SettingsFile => home["settings.json"];
    private SettingsStore Store => new(SettingsFile, home.Path, home.Path);

    public void Dispose() => home.Dispose();

    private string Damaged() => Directory.GetFiles(home.Path, "*.corrompido-*").Single();

    [Fact]
    public void Primeira_abertura_usa_os_padroes_sem_aviso()
    {
        var (settings, notice) = Store.Load();
        Assert.Empty(settings.Favorites);
        Assert.Equal("", notice);
    }

    [Fact]
    public void Preferencias_gravadas_sao_lidas_de_volta()
    {
        var changed = Store.Load().Settings with
        {
            StartMode = StartModes.Tv, Ps3External = true, Hotkeys = new() { Enabled = true, SaveState = null, Restart = "F1" }, General = new() { Volume = 70, Muted = true, PauseUnfocused = true, Resolution = 200, TextureFilter = 16, ShowFps = true, Sharpen = true },
            ConsoleGeneral = new Dictionary<string, GeneralChoices> { [Platforms.Snes] = new() { Stretch = false } }, Favorites = [A], PlayStats = new Dictionary<string, PlayRecord> { [A] = new(5, 60) },
            PcExecutables = new Dictionary<string, string> { [A] = @"C:\Ação\jogo.exe" },
            GameDisplayModes = new Dictionary<string, string> { [A] = "fit" },
        };
        Store.Save(changed);
        Assert.Equivalent(changed, Store.Load().Settings, true);
    }

    [Fact]
    public void Le_o_arquivo_da_versao_anterior_e_descarta_so_os_valores_invalidos()
    {
        home.Write("settings.json", """
            {"ps2Executable":"D:\\Emu\\pcsx2-qt.exe","ps3Executable":"relativo.exe","ps2BiosFile":"..\\fora.bin",
             "gameDirectories":{"ps2":["D:\\Jogos","relativa",7],"snes":["D:\\A","D:\\B"],"pc":"texto"},
             "pcExecutables":{"ID":"D:\\j.exe","curto":"D:\\j.exe"},"gameDisplayModes":{"ID":"outro"},
             "general":{"volume":900,"muted":"sim","vsync":true,"resolution":123,"textureFilter":8,"showFps":1},"hotkeys":{"enabled":true,"saveState":"F11"},"gameGeneral":{"ID":{"resolution":300,"volume":-1},"curto":{"volume":10}},"consoleGeneral":{"ps3":{"volume":20},"pc":{"volume":10},"snes":4},
             "favorites":["ID","ID","x",null],"startMode":"outro","playStats":{"ID":{"lastPlayed":1767000000000,"seconds":59.5}}}
            """.Replace("ID", A));
        var (settings, notice) = Store.Load();
        Assert.Equal("", notice);
        Assert.Equal(@"D:\Emu\pcsx2-qt.exe", settings.Ps2Executable);
        Assert.EndsWith("rpcs3.exe", settings.Ps3Executable);
        Assert.Equal("scph39001.bin", settings.Ps2BiosFile);
        Assert.Equal(StartModes.Desktop, settings.StartMode);
        Assert.Equal([@"D:\Jogos"], settings.GameDirectories[Platforms.Ps2]);
        Assert.Equal([@"D:\A", @"D:\B"], settings.GameDirectories[Platforms.Snes]);
        Assert.Empty(settings.GameDirectories[Platforms.Pc]);
        Assert.Equal([A], settings.PcExecutables.Keys);
        Assert.Empty(settings.GameDisplayModes);
        Assert.Equal(new GeneralChoices { Vsync = true, TextureFilter = 8 }, settings.General);
        Assert.Equal(new Hotkeys(), settings.Hotkeys);
        Assert.Equal(new GeneralChoices { Volume = 20 }, settings.ConsoleGeneral[Platforms.Ps3]);
        Assert.False(settings.ConsoleGeneral.ContainsKey(Platforms.Pc));
        Assert.Equal(new GeneralChoices { Resolution = 300 }, Assert.Single(settings.GameGeneral, entry => entry.Key == A).Value);
        Assert.Single(settings.GameGeneral);
        Assert.Equal([A], settings.Favorites);
        Assert.Equal(new PlayRecord(1767000000000, 60), settings.PlayStats[A]);
    }

    [Theory]
    [InlineData("{\"favorites\": [")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    public void Arquivo_danificado_e_guardado_e_a_copia_e_restaurada(string damaged)
    {
        var kept = Store.Load().Settings with { Favorites = [A] };
        Store.Save(kept);
        Store.Save(kept);
        File.WriteAllText(SettingsFile, damaged);

        var (settings, notice) = Store.Load();
        Assert.Equal([A], settings.Favorites);
        Assert.Contains("restaurada", notice);
        Assert.Equal(damaged, File.ReadAllText(Damaged()));

        Store.Save(settings);
        var next = Store.Load();
        Assert.Equal([A], next.Settings.Favorites);
        Assert.Equal("", next.Notice);
    }

    [Fact]
    public void Sem_copia_valida_o_arquivo_danificado_sobrevive_a_proxima_gravacao()
    {
        File.WriteAllText(SettingsFile, "{quebrado");
        var (settings, notice) = Store.Load();
        Assert.Contains("padrão", notice);
        Store.Save(settings);
        Assert.Equal("{quebrado", File.ReadAllText(Damaged()));
    }

    [Fact]
    public void Erro_de_leitura_nao_e_tratado_como_configuracao_vazia()
    {
        Directory.CreateDirectory(SettingsFile);
        Assert.ThrowsAny<Exception>(() => Store.Load());
    }
}
