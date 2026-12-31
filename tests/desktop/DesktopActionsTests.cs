using System.Text.Json;
using EmulaGames.Application;
using EmulaGames.Domain;
using EmulaGames.Infrastructure.Updates;
using EmulaGames.Presentation;

namespace EmulaGames.Tests;

public sealed class DesktopActionsTests : IDisposable
{
    private static readonly string A = new('a', 24), B = new('b', 24);
    private static readonly IReadOnlyDictionary<string, PlayRecord> Played = new Dictionary<string, PlayRecord> { [B] = new(1, 60) };

    private sealed class Desktop : IDesktopWindow, ISystemShell, IGameRuntime, IWindowBridge
    {
        public string? Choice { get; set; }
        public List<string> Opened { get; } = [];
        public List<string> Sent { get; } = [];
        public LaunchPlan? Launched { get; private set; }
        public int Shutdowns { get; private set; }
        public bool IsVisible { get; set; } = true;
        public bool IsMinimized => false;
        public bool IsMaximized => false;
        public bool IsFullscreen { get; private set; }
        public (double Width, double Height) ContentSize => (800, 600);
        public void Minimize() { }
        public void Maximize() { }
        public void Unmaximize() { }
        public void SetFullscreen(bool fullscreen) => IsFullscreen = fullscreen;
        public void Focus() { }
        public string? PickFile(string title, string? initial, string description, IReadOnlyList<string> extensions) => Choice;
        public string? PickFolder(string title, string? initial) => Choice;
        public void OpenPage(string url) => Opened.Add(url);
        public void ShowInFolder(string path) => Opened.Add(path);
        public Task ShutdownComputer() { Shutdowns++; return Task.CompletedTask; }
        public int Start(LaunchPlan plan, Action<int> exited) { Launched = plan; return 1; }
        public IWindowBridge OpenBridge(int processId, LaunchPlan plan, string display, Action<string> line, Action unavailable) => this;
        public void Send(string line) => Sent.Add(line);
        public void Close() { }
    }

    private sealed class Sources(AppState state) : ILibrarySources
    {
        public Task<Installations> DetectInstallations(Settings settings) => Task.FromResult(new Installations(state.Installed, false, ""));
        public Task<IReadOnlyList<BiosOption>> DiscoverBios(string directory) => Task.FromResult(state.Bios);
        public Task<IReadOnlyList<ConsoleGame>> ScanConsoles(Settings settings) => Task.FromResult<IReadOnlyList<ConsoleGame>>([]);
        public Task<IReadOnlyList<PcGame>> ScanPc(Settings settings) => Task.FromResult<IReadOnlyList<PcGame>>([.. state.Games.OfType<PcGame>()]);
    }

    private readonly TemporaryDirectory home = new();
    private readonly AppState state = new() { Version = "1.0.0" };
    private readonly Desktop desktop = new();
    private readonly GameLibrary library;
    private readonly DesktopActions actions;

    public DesktopActionsTests()
    {
        library = new(state, async _ => await Task.Delay(5), new Sources(state), () => { });
        var sessions = new GameSessions(state, desktop, desktop, library.SaveSettings, () => { });
        actions = new(state, home.Path, library, sessions, new(state, null, () => false, () => { }, () => { }),
            new AccessToken(home["codigo.bin"]), desktop, desktop, () => new(100, "Pronto"), () => { }, new(home.Path, () => null));
    }

    public void Dispose() => home.Dispose();

    private Task<object?> Invoke(string method, params object?[] args) => actions.Invoke(method, JsonSerializer.SerializeToElement(args));

    // The action runs while a play time is still waiting to be saved.
    private async Task InvokeDuringWrite(string method, params object?[] args)
    {
        var pending = library.SaveSettings(settings => settings with { PlayStats = Played });
        await Invoke(method, args);
        await pending;
        Assert.Equal(Played, state.Settings.PlayStats);
    }

    private PcGame AddPcGame()
    {
        home.Write("Jogo/jogo.exe", "");
        var game = new PcGame { Id = A, Console = Platforms.Pc, Name = "Jogo", Path = home["Jogo"], Executable = home["Jogo/jogo.exe"].Replace('/', '\\') };
        state.Games = [game];
        return game;
    }

    [Fact]
    public async Task Cada_metodo_do_contrato_da_interface_tem_uma_resposta()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "package.json"))) root = Path.GetDirectoryName(root)!;
        var contract = File.ReadAllText(Path.Combine(root, "src", "shared", "desktop-api.ts"));
        var methods = System.Text.RegularExpressions.Regex.Matches(contract.Substring(contract.IndexOf("interface DesktopApi")), @"^  (\w+)\(", System.Text.RegularExpressions.RegexOptions.Multiline)
            .Cast<System.Text.RegularExpressions.Match>().Select(match => match.Groups[1].Value).Where(name => !name.StartsWith("on")).ToList();
        Assert.True(methods.Count > 25);
        foreach (var method in methods)
        {
            var failure = await Record.ExceptionAsync(() => Invoke(method));
            Assert.NotEqual("Solicitação inválida.", failure?.Message);
        }
        Assert.Equal("Solicitação inválida.", (await Assert.ThrowsAsync<ArgumentException>(() => Invoke("ausente"))).Message);
    }

    [Fact]
    public async Task O_estado_enviado_tem_o_formato_que_a_interface_espera()
    {
        state.Games = [
            new ConsoleGame { Id = B, Console = Platforms.Ps2, Name = "Okami", Path = "o.iso", Format = "ISO" },
            new PcGame { Id = A, Console = Platforms.Pc, Name = "PC", Path = "p" },
        ];
        var json = JsonSerializer.SerializeToElement(await Invoke("snapshot"), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        Assert.Equal(
            ["settings", "bios", "games", "installed", "bundled", "ps3Firmware", "ps3Folder", "session", "notice", "version", "portable", "update", "updateTokenSaved"],
            json.EnumerateObject().Select(member => member.Name));
        Assert.Equal(JsonValueKind.Null, json.GetProperty("session").ValueKind);
        Assert.Equal("ISO", json.GetProperty("games")[0].GetProperty("format").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("games")[1].GetProperty("executable").ValueKind);
        Assert.Equal("desktop", json.GetProperty("settings").GetProperty("startMode").GetString());
        Assert.False(json.GetProperty("installed").GetProperty("ps2").GetBoolean());
        Assert.Equal("idle", json.GetProperty("update").GetProperty("phase").GetString());
    }

    [Fact]
    public async Task A_ajuda_do_firmware_do_PS3_abre_o_site_oficial_da_PlayStation()
    {
        await Invoke("openPs3FirmwarePage");
        Assert.StartsWith("https://www.playstation.com/", Assert.Single(desktop.Opened));
    }

    [Fact]
    public async Task O_firmware_so_e_instalado_no_RPCS3_integrado()
    {
        desktop.Choice = home["PS3UPDAT.PUP"];
        Assert.Contains("File → Install Firmware", (await Assert.ThrowsAsync<InvalidOperationException>(() => Invoke("installPs3Firmware"))).Message);
    }

    [Fact]
    public async Task Os_controles_de_um_jogo_nao_mudam_os_gerais()
    {
        state.Games = [new ConsoleGame { Id = B, Console = Platforms.Snes, Name = "Jogo", Path = "j.sfc", Format = "SFC" }];
        var ports = Assert.IsType<Controls>(await Invoke("controls", "snes", B)).Ports;
        await Invoke("saveControls", "snes", ports.Select(port => new { port.Connected, port.Vibration, bindings = new { A = new[] { "Keyboard/KeyP" } } }
            is var item ? new { connected = item.Connected, vibration = item.Vibration, item.bindings } : null), B);
        Assert.Equal(["Keyboard/KeyP"], Assert.IsType<Controls>(await Invoke("controls", "snes", B)).Ports[0].Bindings["A"]);
        Assert.Equal(["SDL-0/FaceEast", "Keyboard/KeyX"], Assert.IsType<Controls>(await Invoke("controls", "snes")).Ports[0].Bindings["A"]);
        await Invoke("saveControls", "snes", null, B);
        Assert.False(Assert.IsType<Controls>(await Invoke("controls", "snes", B)).Own);
        await Assert.ThrowsAsync<ArgumentException>(() => Invoke("saveControls", "ps2", ports, B));
        await Assert.ThrowsAsync<ArgumentException>(() => Invoke("saveControls", "snes", null));
    }

    [Fact]
    public async Task O_codigo_fonte_e_o_da_versao_integrada()
    {
        await Invoke("openSourcePage", "ps3");
        Assert.Empty(desktop.Opened);
        state.Bundled = new Dictionary<string, string> { [Platforms.Ps2] = "2.8.2", [Platforms.Ps3] = "0.0.44-20806-43cc2751" };
        await Invoke("openSourcePage", "ps2");
        await Invoke("openSourcePage", "ps3");
        Assert.Equal(["https://github.com/PCSX2/pcsx2/tree/v2.8.2", "https://github.com/RPCS3/rpcs3/tree/43cc2751"], desktop.Opened);
    }

    [Fact]
    public async Task Som_e_imagem_valem_para_todos_ou_para_um_console()
    {
        await InvokeDuringWrite("setGeneral", null, new { volume = 70, muted = (bool?)null, stretch = true, vsync = (bool?)null });
        await InvokeDuringWrite("setGeneral", "ps3", new { volume = 20 });
        Assert.Equal(new GeneralChoices { Volume = 70, Stretch = true }, state.Settings.General);
        Assert.Equal(new GeneralChoices { Volume = 20, Stretch = true }, state.Settings.Choices(Platforms.Ps3));
        await Assert.ThrowsAsync<ArgumentException>(() => Invoke("setGeneral", "pc", new { volume = 70 }));
        await Assert.ThrowsAsync<ArgumentException>(() => Invoke("setGeneral", null, new { volume = 201 }));
        await Assert.ThrowsAsync<ArgumentException>(() => Invoke("setGeneral", null, new { resolution = 1000 }));
        await Assert.ThrowsAsync<ArgumentException>(() => Invoke("setGeneral", "ps2"));

        state.Games = [new ConsoleGame { Id = A, Console = Platforms.Ps3, Name = "Jogo", Path = @"C:\Jogo.iso", Format = "iso" }];
        await InvokeDuringWrite("setGeneral", "ps3", new { resolution = 150 }, A);
        Assert.Equal(new GeneralChoices { Resolution = 150 }, state.Settings.GameGeneral[A]);
        await Assert.ThrowsAsync<ArgumentException>(() => Invoke("setGeneral", "ps2", new { resolution = 150 }, A));
    }

    [Fact]
    public async Task Os_atalhos_sao_salvos_sem_teclas_repetidas()
    {
        await InvokeDuringWrite("setHotkeys", new { enabled = true, saveState = "F1", restart = (string?)null });
        Assert.Equal(new Hotkeys { Enabled = true, SaveState = "F1" }, state.Settings.Hotkeys);
        await Assert.ThrowsAsync<ArgumentException>(() => Invoke("setHotkeys", new { enabled = true, saveState = "F4" }));
        await Assert.ThrowsAsync<ArgumentException>(() => Invoke("setHotkeys", new { enabled = true, saveState = "F11" }));
    }

    [Fact]
    public async Task Trocar_a_BIOS_o_emulador_e_as_pastas_preserva_gravacoes_pendentes()
    {
        state.Bios = [new("x.bin", "X")];
        await InvokeDuringWrite("setBios", "x.bin");
        Assert.Equal("x.bin", state.Settings.Ps2BiosFile);
        desktop.Choice = home["pcsx2.exe"];
        await InvokeDuringWrite("pickSetting", "ps2Executable");
        Assert.Equal(desktop.Choice, state.Settings.Ps2Executable);
        Assert.True(state.Settings.Ps2External);
        await InvokeDuringWrite("useBundled", "ps2");
        Assert.False(state.Settings.Ps2External);
        await Invoke("pickSetting", "ps3Executable");
        Assert.True(state.Settings.Ps3External);
        await Invoke("useBundled", "ps3");
        Assert.False(state.Settings.Ps3External);
        await Assert.ThrowsAsync<ArgumentException>(() => Invoke("useBundled", "snes"));
        desktop.Choice = home["jogos"];
        await InvokeDuringWrite("addDirectory", "ps2");
        await Invoke("addDirectory", "ps2");
        Assert.Equal([desktop.Choice], state.Settings.GameDirectories[Platforms.Ps2]);
        await InvokeDuringWrite("removeDirectory", "ps2", desktop.Choice);
        Assert.Empty(state.Settings.GameDirectories[Platforms.Ps2]);
        await InvokeDuringWrite("setStartMode", "tv");
        Assert.Equal(StartModes.Tv, state.Settings.StartMode);
    }

    [Fact]
    public async Task O_executavel_de_PC_precisa_estar_na_pasta_do_jogo()
    {
        var game = AddPcGame();
        desktop.Choice = game.Executable;
        await InvokeDuringWrite("choosePcExecutable", A);
        Assert.Equal(game.Executable, state.Settings.PcExecutables[A]);
        home.Write("fora.exe", "");
        desktop.Choice = home["fora.exe"];
        await Assert.ThrowsAsync<InvalidOperationException>(() => Invoke("choosePcExecutable", A));
        Assert.Equal(game.Executable, state.Settings.PcExecutables[A]);
    }

    [Fact]
    public async Task Cancelar_a_escolha_nao_altera_nada()
    {
        var before = state.Settings;
        await Invoke("pickSetting", "ps2BiosDirectory");
        await Invoke("addDirectory", "pc");
        await Invoke("chooseGame", "ps2", false);
        Assert.Same(before, state.Settings);
        Assert.Null(desktop.Launched);
    }

    [Fact]
    public async Task Favoritar_duas_vezes_desfaz_e_um_jogo_ausente_e_recusado()
    {
        AddPcGame();
        await Invoke("toggleFavorite", A);
        Assert.Equal([A], state.Settings.Favorites);
        await Invoke("toggleFavorite", A);
        Assert.Empty(state.Settings.Favorites);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Invoke("toggleFavorite", B));
    }

    [Fact]
    public async Task Abrir_um_jogo_ocupa_a_sessao_e_impede_desligar_o_computador()
    {
        await Invoke("shutdownComputer");
        Assert.Equal(1, desktop.Shutdowns);
        var game = AddPcGame();
        await Invoke("launchPcGame", A, true);
        Assert.Equal(game.Executable, desktop.Launched!.Installation.Executable);
        Assert.True(state.Session!.Tv);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Invoke("shutdownComputer"));
        Assert.Equal(1, desktop.Shutdowns);
    }

    [Fact]
    public async Task So_valores_validos_mudam_a_area_do_jogo()
    {
        AddPcGame();
        await Invoke("launchPcGame", A);
        await Invoke("viewport", new { x = 10.4, y = 20, width = 300.9, height = 200 });
        Assert.Equal("viewport 10 20 300 200", desktop.Sent.Last());
        await Invoke("viewport", new { x = 0, y = 0, width = 900, height = 200 });
        await Invoke("viewport", new { x = -5, y = 0, width = 100, height = 200 });
        Assert.Equal("viewport 10 20 300 200", desktop.Sent.Last());
        await Invoke("viewport", new object?[] { null });
        Assert.Equal("viewport", desktop.Sent.Last());
    }

    [Fact]
    public async Task O_Modo_TV_so_muda_a_tela_de_uma_janela_visivel()
    {
        desktop.IsVisible = false;
        await Invoke("setTvFullscreen", true);
        Assert.False(desktop.IsFullscreen);
        desktop.IsVisible = true;
        await Invoke("setTvFullscreen", true);
        Assert.True(desktop.IsFullscreen);
        await Assert.ThrowsAsync<ArgumentException>(() => Invoke("setTvFullscreen", "sim"));
    }
}
