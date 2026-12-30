using System.Text;
using EmulaGames.Domain;
using EmulaGames.Infrastructure;
using EmulaGames.Infrastructure.Consoles;
using EmulaGames.Infrastructure.Pc;

namespace EmulaGames.Tests;

public sealed class CatalogTests : IDisposable
{
    private readonly TemporaryDirectory folder = new();

    public void Dispose() => folder.Dispose();

    private IEnumerable<string> ScanPs2() => ConsoleCatalog.Scan(new Settings().WithDirectories(Platforms.Ps2, [folder.Path]), Platforms.Ps2)
        .Select(game => game.Name + "." + game.Format).OrderBy(name => name, StringComparer.Ordinal);

    [Fact]
    public void Cue_e_bin_aparecem_como_um_jogo_que_o_PCSX2_abre()
    {
        folder.Write("Jogo.cue", "FILE \"Jogo.bin\" BINARY\r\n  TRACK 01 MODE2/2352\r\n    INDEX 01 00:00:00\r\n");
        folder.Write("Jogo.bin");
        Assert.Equal(["Jogo.BIN"], ScanPs2());
    }

    [Fact]
    public void Faixas_de_audio_separadas_nao_viram_jogos()
    {
        folder.Write("Jogo.cue", "FILE \"Jogo (Track 1).bin\" BINARY\n  TRACK 01 MODE2/2352\nFILE \"Jogo (Track 2).bin\" BINARY\n  TRACK 02 AUDIO\n");
        folder.Write("Jogo (Track 1).bin");
        folder.Write("Jogo (Track 2).bin");
        Assert.Equal(["Jogo (Track 1).BIN"], ScanPs2());
    }

    [Fact]
    public void Cue_sem_imagem_ou_ilegivel_nao_cria_nem_esconde_jogos()
    {
        folder.Write("Sozinho.cue");
        folder.Write("Outro.cue", "texto");
        folder.Write("Outro.bin");
        folder.Write("Disco.iso");
        Assert.Equal(["Disco.ISO", "Outro.BIN"], ScanPs2());
    }

    // Values calculated by the TypeScript version. Changing them would lose favorites and play time.
    [Theory]
    [InlineData("ps2", @"C:\Jogos\God of War.iso", "89581429f1cf8d5c081595f1")]
    [InlineData("snes", @"D:\ROMs\Ação & Ünico\Straße.SMC", "7197092c8198e0f51c273541")]
    [InlineData("pc", @"C:\İstanbul", "23d3d8d8f24d83a62eda0923")]
    public void Identificadores_sao_os_mesmos_da_versao_anterior(string platform, string path, string expected) =>
        Assert.Equal(expected, Paths.GameId(platform, path));

    [Fact]
    public void Pasta_de_disco_do_PS3_usa_titulo_e_serial_do_PARAM_SFO()
    {
        folder.Write(@"disco\PS3_GAME\USRDIR\EBOOT.BIN");
        File.WriteAllBytes(folder["disco", "PS3_GAME", "PARAM.SFO"], Sfo("Jogo™", "BLES01234"));
        var game = Assert.Single(ConsoleCatalog.Scan(new Settings { Ps3Executable = folder["rpcs3", "rpcs3.exe"] }
            .WithDirectories(Platforms.Ps3, [folder.Path]), Platforms.Ps3));
        Assert.Equal("Jogo™", game.Name);
        Assert.Equal(new NativeEntry("BLES01234", folder["disco"]), game.NativeEntry);
    }

    [Fact]
    public void Metadados_adulterados_do_PS3_sao_ignorados()
    {
        var data = Sfo("Jogo", "BLES01234");
        for (var index = 0; index < data.Length; index++)
        {
            var changed = (byte[])data.Clone();
            changed[index] = 0xff;
            Ps3Metadata.ParseSfo(changed);
            Ps3Metadata.ParseSfo([.. data.Take(index)]);
        }
    }

    internal static byte[] Sfo(string title, string serial)
    {
        byte[] first = Encoding.UTF8.GetBytes(title + "\0"), second = Encoding.UTF8.GetBytes(serial + "\0"), keys = Encoding.ASCII.GetBytes("TITLE\0TITLE_ID\0");
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        const int table = 20 + 2 * 16;
        foreach (var value in new[] { 0x46535000, 0x101, table, table + keys.Length, 2 }) writer.Write(value);
        foreach (var (key, offset, length) in new[] { (0, 0, first.Length), (6, first.Length, second.Length) })
        {
            writer.Write((ushort)key);
            writer.Write((ushort)0x204);
            writer.Write(length);
            writer.Write(length);
            writer.Write(offset);
        }
        writer.Write(keys);
        writer.Write(first);
        writer.Write(second);
        return stream.ToArray();
    }

    [Fact]
    public void Jogos_de_PC_ignoram_utilitarios_e_respeitam_a_escolha()
    {
        var single = folder.Write(@"Um\jogo.exe");
        folder.Write(@"Um\unins000.exe");
        folder.Write(@"Dois\a.exe");
        var chosen = folder.Write(@"Dois\b.exe");
        folder.Write(@"redist\vc.exe");
        var settings = new Settings().WithDirectories(Platforms.Pc, [folder.Path]);
        var games = PcCatalog.Scan(settings).ToDictionary(game => game.Name);
        Assert.Equal(["Dois", "Um"], games.Keys.OrderBy(name => name));
        Assert.Equal(single, games["Um"].Executable);
        Assert.Null(games["Dois"].Executable);
        Assert.Throws<InvalidOperationException>(() => PcCatalog.PlanLaunch(games["Dois"]));

        PcGame Choose(string file) => PcCatalog.Scan(settings with { PcExecutables = new Dictionary<string, string> { [games["Dois"].Id] = file } })
            .Single(game => game.Name == "Dois");
        Assert.Equal(chosen, Choose(chosen).Executable);
        Assert.Null(Choose(single).Executable);
        Assert.Equal(folder["Dois"], PcCatalog.PlanLaunch(Choose(chosen)).Installation.WorkingDirectory);
    }
}
