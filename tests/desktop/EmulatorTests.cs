using System.IO.Compression;
using System.Text;
using EmulaGames.Application;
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

        Assert.Equal(["-nogui", "-nofullscreen", "--", game], plan.Arguments);
        Assert.Equal(folder["dados", "pcsx2", "pcsx2-qt.exe"], plan.Installation.Executable);
        Assert.True(File.Exists(folder["dados", "pcsx2", "Qt6Core.dll"]));
        Assert.True(File.Exists(folder["dados", "pcsx2", "resources", "shaders", "a.fx"]));
        Assert.True(File.Exists(folder["dados", "pcsx2", "bios", "console.bin"]));
        Assert.False(File.Exists(folder["dados", "pcsx2", "updater.exe"]));
        Assert.False(File.Exists(folder["dados", "pcsx2", "bios", "outra.nvm"]));
        var ini = File.ReadAllText(folder["dados", "pcsx2", "inis", "PCSX2.ini"]);
        foreach (var line in new[] { "StartFullscreen = false", "ConfirmShutdown = false", "Theme = dark", "BIOS = console.bin", "Outro = 1", "Cross = SDL-0/FaceSouth" })
            Assert.Contains(line + "\r\n", ini.Replace("\r\n", "\n").Replace("\n", "\r\n"));
        Assert.Contains("[GameList]\r\nRecursivePaths = D:\\Jogos $1\r\n", ini);
        Assert.DoesNotContain("Antiga", ini);

        File.WriteAllText(folder["dados", "pcsx2", "bios", "console.nvm"], "do perfil");
        ConsoleLaunch.Plan(settings, data, Platforms.Ps2, LaunchModes.Bios);
        Assert.Equal("do perfil", File.ReadAllText(folder["dados", "pcsx2", "bios", "console.nvm"]));
        Assert.Equal(ini, File.ReadAllText(folder["dados", "pcsx2", "inis", "PCSX2.ini"]));

        // The interface of the emulator keeps its confirmation.
        Assert.Empty(ConsoleLaunch.Plan(settings, data, Platforms.Ps2, LaunchModes.Menu).Arguments);
        Assert.Contains("ConfirmShutdown = true\r\n", File.ReadAllText(folder["dados", "pcsx2", "inis", "PCSX2.ini"]));
    }

    private BundledEmulator Bundled(string version, params string[] files)
    {
        foreach (var file in files) folder.Write(Path.Combine("pacote-" + version, file), version);
        EmulatorPack.Create(folder["pacote-" + version], folder[version + ".pack"]);
        var pack = File.ReadAllBytes(folder[version + ".pack"]);
        return new("pcsx2", version, () => new MemoryStream(pack));
    }

    [Fact]
    public void O_PCSX2_integrado_usa_o_perfil_existente_sem_apagar_saves()
    {
        var settings = Ps2Settings();
        var data = folder["dados"];
        ConsoleLaunch.Plan(settings, data, Platforms.Ps2, LaunchModes.Menu);
        folder.Write(@"dados\pcsx2\memcards\Mcd001.ps2", "save");
        folder.Write(@"dados\pcsx2\textures\t.png", "textura");
        // The bundled program does not depend on the external one.
        File.Delete(settings.Ps2Executable);

        var plan = ConsoleLaunch.Plan(settings, data, Platforms.Ps2, LaunchModes.Bios, emulators: new Dictionary<string, BundledEmulator> { [Platforms.Ps2] = Bundled("1.0", "pcsx2-qt.exe", @"resources\a.txt") });
        Assert.Equal(["-datapath", data, "-nogui", "-nofullscreen", "-bios"], plan.Arguments);
        Assert.Equal(folder["dados", "emulators", "pcsx2-1.0", "pcsx2-qt.exe"], plan.Installation.Executable);
        Assert.Equal("1.0", File.ReadAllText(folder["dados", "emulators", "pcsx2-1.0", "resources", "a.txt"]));
        Assert.Equal("save", File.ReadAllText(folder["dados", "pcsx2", "memcards", "Mcd001.ps2"]));
        Assert.Equal("save", File.ReadAllText(folder["dados", "pcsx2-backup-1.0", "memcards", "Mcd001.ps2"]));
        Assert.True(File.Exists(folder["dados", "pcsx2", "textures", "t.png"]));
        Assert.True(File.Exists(folder["dados", "pcsx2", "bios", "console.bin"]));
        foreach (var name in new[] { "pcsx2-qt.exe", "Qt6Core.dll", "portable.ini" }) Assert.False(File.Exists(folder["dados", "pcsx2", name]));
        Assert.False(Directory.Exists(folder["dados", "pcsx2", "resources"]));
    }

    [Fact]
    public void O_emulador_integrado_e_extraido_uma_vez_por_versao()
    {
        var first = Bundled("1.0", "pcsx2-qt.exe");
        var installed = first.Install(folder["dados"], "pcsx2-qt.exe");
        folder.Write(@"dados\emulators\pcsx2-1.0\marca");
        folder.Write(@"dados\emulators\outro-1.0\marca");
        first.Install(folder["dados"], "pcsx2-qt.exe");
        Assert.True(File.Exists(folder["dados", "emulators", "pcsx2-1.0", "marca"]));

        // An interrupted extraction does not count as an installation.
        folder.Write(@"dados\emulators\pcsx2-2.0.tmp\resto");
        Assert.True(File.Exists(Bundled("2.0", "pcsx2-qt.exe").Install(folder["dados"], "pcsx2-qt.exe")));
        Assert.False(File.Exists(installed));
        Assert.Equal(["outro-1.0", "pcsx2-2.0"], Directory.GetDirectories(folder["dados", "emulators"]).Select(Path.GetFileName).OrderBy(name => name));
        Assert.Throws<InvalidDataException>(() => new BundledEmulator("pcsx2", "3.0", () => new MemoryStream([1, 2, 3])).Install(folder["dados"], "pcsx2-qt.exe"));
    }

    [Fact]
    public void O_pacote_devolve_os_mesmos_arquivos_e_o_Windows_os_guarda_compactados()
    {
        var random = new Random(7);
        var program = new byte[700_000];
        // Calls, repetitions and noise pass through every part of the format.
        for (var index = 0; index < program.Length; index++) program[index] = (byte)(index % 9 == 0 ? 0xE8 : index / 50_000 % 2 == 0 ? random.Next(256) : random.Next(2) * 255);
        Directory.CreateDirectory(folder["pacote-4.0", "sub"]);
        File.WriteAllBytes(folder["pacote-4.0", "sub", "a.dll"], program);
        File.WriteAllBytes(folder["pacote-4.0", "vazio.txt"], []);
        File.WriteAllBytes(folder["pacote-4.0", "a.exe"], new byte[500_000]);
        Bundled("4.0").Install(folder["dados"], "a.exe");
        var installed = folder["dados", "emulators", "pcsx2-4.0"];
        Assert.Equal(program, File.ReadAllBytes(Path.Combine(installed, "sub", "a.dll")));
        Assert.Equal(new byte[500_000], File.ReadAllBytes(Path.Combine(installed, "a.exe")));
        Assert.Empty(File.ReadAllBytes(Path.Combine(installed, "vazio.txt")));
    }

    [Fact]
    public void Um_PCSX2_externo_escolhido_tem_prioridade_sobre_o_integrado()
    {
        var plan = ConsoleLaunch.Plan(Ps2Settings() with { Ps2External = true }, folder["dados"], Platforms.Ps2, LaunchModes.Menu, emulators: new Dictionary<string, BundledEmulator> { [Platforms.Ps2] = Bundled("1.0", "pcsx2-qt.exe") });
        Assert.Equal(folder["dados", "pcsx2", "pcsx2-qt.exe"], plan.Installation.Executable);
        Assert.Empty(plan.Arguments);
    }

    [Fact]
    public void Um_pacote_sem_emulador_e_ignorado()
    {
        Assert.Null(BundledEmulator.Find(null, "pcsx2"));
        Assert.Null(BundledEmulator.Find(folder.Write("falso.exe", "x"), "pcsx2"));
        Assert.Null(BundledEmulator.Find(typeof(EmulatorTests).Assembly.Location, "pcsx2"));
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
        Directory.CreateDirectory(folder["dados"]);
        void Sync(params ConsoleGame[] games) => Rpcs3.SyncGames(folder["dados"], folder["rpcs3"], games);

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
        Assert.Throws<InvalidDataException>(() => Rpcs3.SyncGames(folder.Path, folder["rpcs3"], [Ps3Game("BLES00003", @"E:\c.iso")]));
        Assert.Equal(contents, File.ReadAllText(config));
    }

    [Fact]
    public void O_RPCS3_integrado_continua_com_os_dados_da_instalacao_existente()
    {
        var game = folder.Write("jogo.iso");
        folder.Write(@"antigo\dev_hdd0\home\00000001\savedata\S\DATA", "save");
        folder.Write(@"antigo\config\config.yml", "original");
        folder.Write(@"antigo\GuiConfigs\CurrentSettings.ini", "[Meta]\r\ncurrentStylesheet=Escuro\r\n");
        folder.Write(@"antigo\GuiConfigs\config_database.dat", "do usuário");
        var settings = new Settings { Ps3Executable = folder["antigo", "rpcs3.exe"] };
        var emulators = new Dictionary<string, BundledEmulator>
        {
            [Platforms.Ps3] = Bundled("0.0.44-1-abc", "rpcs3.exe", @"GuiConfigs\config_database.dat", @"config\input_configs\gamecontrollerdb.txt"),
        };
        LaunchPlan Plan(Settings chosen) => ConsoleLaunch.Plan(chosen, folder["dados"], Platforms.Ps3, LaunchModes.Game, game, emulators: emulators);

        var plan = Plan(settings);
        Assert.Equal(folder["dados", "emulators", "pcsx2-0.0.44-1-abc", "rpcs3.exe"], plan.Installation.Executable);
        Assert.Equal(folder["antigo"] + "\\", plan.Installation.Environment["RPCS3_CONFIG_DIR"]);
        Assert.Equal(["--no-gui", game], plan.Arguments);
        foreach (var file in new[] { @"dev_hdd0\home\00000001\savedata\S\DATA", @"config\config.yml", @"GuiConfigs\CurrentSettings.ini" })
            Assert.True(File.Exists(Path.Combine(folder["dados", "rpcs3-backup-0.0.44-1-abc"], file)));
        var preferences = File.ReadAllText(folder["antigo", "GuiConfigs", "CurrentSettings.ini"]);
        Assert.Contains("currentStylesheet=Escuro", preferences);
        Assert.Contains("checkUpdateStart = false", preferences);
        Assert.Contains("confirmationBoxExitGame = false", preferences);
        Assert.Contains("infoBoxEnabledWelcome = false", preferences);
        Assert.Equal("do usuário", File.ReadAllText(folder["antigo", "GuiConfigs", "config_database.dat"]));
        Assert.True(File.Exists(folder["antigo", "config", "input_configs", "gamecontrollerdb.txt"]));
        Assert.False(Directory.Exists(folder["dados", "rpcs3"]));

        // Without an earlier installation, the data stays in the profile of EmulaGames.
        Assert.Equal(folder["dados", "rpcs3"] + "\\", Plan(new Settings { Ps3Executable = folder["nada", "rpcs3.exe"] }).Installation.Environment["RPCS3_CONFIG_DIR"]);
        // That folder is never abandoned for another one that appears later.
        Assert.Equal(folder["dados", "rpcs3"], Rpcs3.Folder(settings, folder["dados"], true));

        var external = settings with { Ps3External = true, Ps3Executable = folder.Write(@"antigo\rpcs3.exe") };
        plan = Plan(external);
        Assert.Equal(external.Ps3Executable, plan.Installation.Executable);
        Assert.Empty(plan.Installation.Environment);
    }

    [Fact]
    public async Task O_firmware_precisa_ser_um_arquivo_da_PlayStation()
    {
        var file = folder.Write("PS3UPDAT.PUP", "outro arquivo");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Rpcs3.InstallFirmware(new("ausente.exe", folder.Path), folder.Path, file));
        Assert.Contains("não é um firmware", error.Message);
    }

    [Fact]
    public void Um_jogo_de_PS3_sem_cache_ainda_precisa_ser_preparado()
    {
        var game = folder.Write(@"jogo\PS3_GAME\USRDIR\EBOOT.BIN");
        Assert.True(Rpcs3.IsPrepared(folder["rpcs3"], game));
        File.WriteAllBytes(folder["jogo", "PS3_GAME", "PARAM.SFO"], CatalogTests.Sfo("Jogo", "BLUS12345"));
        Assert.False(Rpcs3.IsPrepared(folder["rpcs3"], game));
        // The preparation was interrupted.
        folder.Write(@"rpcs3\cache\BLUS12345\ppu-abc-EBOOT.BIN\a.obj");
        Assert.False(Rpcs3.IsPrepared(folder["rpcs3"], game));
        folder.Write(@"rpcs3\cache\BLUS12345\ppu-abc-EBOOT.BIN\spu-safe-v1-tane.dat");
        Assert.True(Rpcs3.IsPrepared(folder["rpcs3"], game));
    }

    [Fact]
    public void O_ares_abre_so_a_imagem_e_aproveita_os_saves_do_ZSNES()
    {
        var game = folder.Write(@"roms\Jogo [!].smc", "rom");
        folder.Write(@"roms\Jogo [!].srm", "save");
        var emulators = new Dictionary<string, BundledEmulator> { [Platforms.Snes] = Bundled("148", "ares.exe") };
        LaunchPlan Plan(string mode, string? path = null) => ConsoleLaunch.Plan(new() { General = new() { Volume = 40, PauseUnfocused = true } }, folder["dados"], Platforms.Snes, mode, path, emulators: emulators);

        var plan = Plan(LaunchModes.Game, game);
        Assert.Equal(folder["dados", "emulators", "pcsx2-148", "ares.exe"], plan.Installation.Executable);
        Assert.Equal(["--settings-file", folder["dados", "ares", "settings.bml"]], plan.Arguments.Take(2));
        Assert.Contains("Paths/Saves=" + folder["dados", "ares", "saves"].Replace('\\', '/') + "/", plan.Arguments);
        Assert.Contains("VirtualPad1/Start=0x1/0/91", plan.Arguments);
        Assert.Contains("Audio/Volume=0.4", plan.Arguments);
        Assert.Contains("Input/Defocus=Pause", plan.Arguments);
        Assert.True(plan.PauseUnfocused);
        Assert.Equal(["--kiosk", "--system", "Super Famicom", game], plan.Arguments.Skip(plan.Arguments.Count - 4));
        var save = folder["dados", "ares", "saves", "Super Famicom", "Jogo [!].ram"];
        Assert.Equal("save", File.ReadAllText(save));

        // What the user has already played or chosen in ares stays.
        File.WriteAllText(save, "novo");
        folder.Write(@"dados\ares\settings.bml", "Video\n");
        Plan(LaunchModes.Game, game);
        Assert.Equal("novo", File.ReadAllText(save));
        Assert.Equal("Video\n", File.ReadAllText(folder["dados", "ares", "settings.bml"]));
        Assert.DoesNotContain("--kiosk", Plan(LaunchModes.Menu).Arguments);
        Assert.Contains("executável portátil", Assert.Throws<InvalidOperationException>(
            () => ConsoleLaunch.Plan(new(), folder["dados"], Platforms.Snes, LaunchModes.Menu)).Message);
    }

    [Fact]
    public void Emulador_ausente_e_modo_invalido_explicam_o_problema()
    {
        Assert.Contains("PCSX2 indisponível", Assert.Throws<InvalidOperationException>(
            () => ConsoleLaunch.Plan(new(), folder.Path, Platforms.Ps2, LaunchModes.Menu)).Message);
        Assert.Throws<InvalidOperationException>(() => ConsoleLaunch.Plan(new(), folder.Path, Platforms.Snes, LaunchModes.Bios));
    }
}
