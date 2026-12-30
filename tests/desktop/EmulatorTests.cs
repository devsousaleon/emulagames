using System.Text;
using EmulaGames.Domain;
using EmulaGames.Infrastructure;
using EmulaGames.Infrastructure.Consoles;

namespace EmulaGames.Tests;

public sealed class EmulatorTests : IDisposable
{
    private readonly TemporaryDirectory folder = new();

    public void Dispose() => folder.Dispose();

    private Settings Ps2Settings()
    {
        folder.Write(@"emu\pcsx2-qt.exe", "exe");
        folder.Write(@"emu\Qt6Core.dll", "dll");
        folder.Write(@"emu\updater.exe", "exe");
        folder.Write(@"emu\resources\shaders\a.fx", "fx");
        folder.Write(@"bios\console.nvm", "original");
        folder.Write(@"bios\outra.nvm", "alheia");
        var bios = new byte[0x200000];
        WriteRomEntry(bios, 0, "RESET", 0x100);
        WriteRomEntry(bios, 1, "ROMDIR", 0x40);
        WriteRomEntry(bios, 2, "ROMVER", 14);
        // The table follows the 0x100 bytes of RESET, and the version follows the table.
        var image = new byte[0x200000];
        Array.Copy(bios, 0, image, 0x100, 0x40);
        Encoding.ASCII.GetBytes("0160AC20010730").CopyTo(image, 0x140);
        File.WriteAllBytes(folder["bios", "console.bin"], image);
        return new Settings
        {
            Ps2Executable = folder["emu", "pcsx2-qt.exe"], Ps2BiosDirectory = folder["bios"], Ps2BiosFile = "console.bin",
        }.WithDirectories(Platforms.Ps2, [@"D:\Jogos $1"]);
    }

    private static void WriteRomEntry(byte[] target, int index, string name, int size)
    {
        Encoding.ASCII.GetBytes(name).CopyTo(target, index * 16);
        BitConverter.GetBytes(size).CopyTo(target, index * 16 + 12);
    }

    [Fact]
    public void Prepara_o_perfil_do_PCSX2_e_preserva_o_que_o_usuario_mudou()
    {
        var settings = Ps2Settings();
        var data = folder["dados"];
        folder.Write(@"dados\pcsx2\inis\PCSX2.ini",
            "[UI]\nStartFullscreen = true\nTheme = dark\n[GameList]\nRecursivePaths = C:\\Antiga\nOutro = 1\n[Pad1]\nCross = SDL-0/FaceSouth\n");
        var game = folder.Write(@"jogo.iso");
        var plan = ConsoleLaunch.Plan(settings, data, Platforms.Ps2, LaunchModes.Game, game);

        Assert.Equal(["-nofullscreen", "--", game], plan.Arguments);
        Assert.Equal(folder["dados", "pcsx2", "pcsx2-qt.exe"], plan.Installation.Executable);
        Assert.True(File.Exists(folder["dados", "pcsx2", "Qt6Core.dll"]));
        Assert.True(File.Exists(folder["dados", "pcsx2", "resources", "shaders", "a.fx"]));
        Assert.True(File.Exists(folder["dados", "pcsx2", "bios", "console.bin"]));
        Assert.False(File.Exists(folder["dados", "pcsx2", "updater.exe"]));
        Assert.False(File.Exists(folder["dados", "pcsx2", "bios", "outra.nvm"]));
        var ini = File.ReadAllText(folder["dados", "pcsx2", "inis", "PCSX2.ini"]);
        foreach (var line in new[] { "StartFullscreen = false", "Theme = dark", "BIOS = console.bin", "Outro = 1", "Cross = SDL-0/FaceSouth" })
            Assert.Contains(line + "\r\n", ini.Replace("\r\n", "\n").Replace("\n", "\r\n"));
        Assert.Contains("[GameList]\r\nRecursivePaths = D:\\Jogos $1\r\n", ini);
        Assert.DoesNotContain("Antiga", ini);

        File.WriteAllText(folder["dados", "pcsx2", "bios", "console.nvm"], "do perfil");
        ConsoleLaunch.Plan(settings, data, Platforms.Ps2, LaunchModes.Bios);
        Assert.Equal("do perfil", File.ReadAllText(folder["dados", "pcsx2", "bios", "console.nvm"]));
        Assert.Equal(ini, File.ReadAllText(folder["dados", "pcsx2", "inis", "PCSX2.ini"]));
    }

    [Fact]
    public void Identifica_a_versao_da_BIOS()
    {
        var option = Assert.Single(Ps2Bios.Discover(Ps2Settings().Ps2BiosDirectory));
        Assert.Equal(new BiosOption("console.bin", "América do Norte · v1.60"), option);
    }

    private static ConsoleGame Ps3Game(string serial, string path) => new()
    {
        Id = "", Console = Platforms.Ps3, Name = "", Path = path, Format = "ISO", NativeEntry = new(serial, path),
    };

    [Fact]
    public void Registra_jogos_no_RPCS3_e_devolve_a_lista_original_ao_remover()
    {
        const string original = "BLES00001: C:/meu/jogo/\nBLES00002: \"D:/outro #1/\"\n";
        var config = folder.Write(@"rpcs3\config\games.yml", original);
        var executable = folder["rpcs3", "rpcs3.exe"];
        Directory.CreateDirectory(folder["dados"]);
        void Sync(params ConsoleGame[] games) => Rpcs3.SyncGames(folder["dados"], executable, games);

        Sync(Ps3Game("BLES00001", @"E:\novo\a: b #2.iso"), Ps3Game("BLES00003", @"E:\c.iso"));
        var changed = File.ReadAllText(config);
        Assert.Contains("BLES00003: E:/c.iso", changed);
        Assert.Contains("D:/outro #1/", changed);
        Sync(Ps3Game("BLES00001", @"E:\novo\a: b #2.iso"), Ps3Game("BLES00003", @"E:\c.iso"));
        Assert.Equal(changed, File.ReadAllText(config));
        Sync();
        var restored = File.ReadAllText(config);
        Assert.Contains("BLES00001: C:/meu/jogo/", restored);
        Assert.DoesNotContain("BLES00003", restored);
    }

    [Theory]
    [InlineData("- lista")]
    [InlineData("BLES00001: [1]")]
    [InlineData("a: b: c")]
    public void Lista_invalida_do_RPCS3_nao_e_sobrescrita(string contents)
    {
        var config = folder.Write(@"rpcs3\config\games.yml", contents);
        Assert.Throws<InvalidDataException>(() => Rpcs3.SyncGames(folder.Path, folder["rpcs3", "rpcs3.exe"], [Ps3Game("BLES00003", @"E:\c.iso")]));
        Assert.Equal(contents, File.ReadAllText(config));
    }

    [Fact]
    public void Prepara_o_perfil_do_ZSNES_sem_perder_configuracoes()
    {
        folder.Write(@"emu\zsnesw.exe", "exe");
        folder.Write(@"emu\zsnesw.cfg", "cvidmode=3\r\nROMPath=\"C:\\\\X\\\\\"\r\nOutro=1\r\n");
        var settings = new Settings { SnesExecutable = folder["emu", "zsnesw.exe"] }.WithDirectories(Platforms.Snes, [@"D:\Ação"]);
        var plan = ConsoleLaunch.Plan(settings, folder["dados"], Platforms.Snes, LaunchModes.Menu);
        Assert.Equal("Interface do ZSNES", plan.Label);
        var config = Files.ReadOptional(folder["dados", "zsnes", "zsnesw.cfg"], Files.Latin1)!;
        Assert.StartsWith("cvidmode=5\r\nROMPath=\"D:\\\\Ação\\\\\"\r\nOutro=1\r\n", config);
        var invalid = settings.WithDirectories(Platforms.Snes, [@"D:\日本"]);
        Assert.Throws<InvalidOperationException>(() => ConsoleLaunch.Plan(invalid, folder["dados"], Platforms.Snes, LaunchModes.Menu));
    }

    [Fact]
    public void Emulador_ausente_e_modo_invalido_explicam_o_problema()
    {
        Assert.Contains("PCSX2 indisponível", Assert.Throws<InvalidOperationException>(
            () => ConsoleLaunch.Plan(new(), folder.Path, Platforms.Ps2, LaunchModes.Menu)).Message);
        Assert.Throws<InvalidOperationException>(() => ConsoleLaunch.Plan(new(), folder.Path, Platforms.Snes, LaunchModes.Bios));
    }
}
