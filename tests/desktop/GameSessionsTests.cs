using System.ComponentModel;
using EmulaGames.Application;
using EmulaGames.Domain;

namespace EmulaGames.Tests;

public sealed class GameSessionsTests
{
    private static readonly string Game = new('c', 24);

    private sealed class Window : ISessionWindow
    {
        public bool IsMinimized { get; set; }
        public bool IsMaximized { get; private set; }
        public bool IsFullscreen { get; set; }
        public int Focused { get; private set; }
        public void Minimize() => IsMinimized = true;
        public void Maximize() => IsMaximized = true;
        public void Unmaximize() => IsMaximized = false;
        public void SetFullscreen(bool fullscreen) => IsFullscreen = fullscreen;
        public void Focus() => Focused++;
    }

    private sealed class Runtime : IGameRuntime, IWindowBridge
    {
        public Exception? StartError { get; set; }
        public int Starts { get; private set; }
        public List<string> Sent { get; } = [];
        public string Display { get; private set; } = "";
        public Action<string> Line { get; private set; } = _ => { };
        public Action<int> Exit { get; private set; } = _ => { };
        public Action Unavailable { get; private set; } = () => { };

        public int Start(LaunchPlan plan, Action<int> exited)
        {
            Starts++;
            Exit = exited;
            return StartError is null ? 1 : throw StartError;
        }

        public IWindowBridge OpenBridge(int processId, LaunchPlan plan, string display, Action<string> line, Action unavailable)
        {
            (Display, Line, Unavailable) = (display, line, unavailable);
            return this;
        }

        public void Send(string line) => Sent.Add(line);
        public void Close() { }
    }

    private readonly AppState state = new();
    private readonly Window window = new();
    private readonly Runtime runtime = new();
    private readonly GameSessions sessions;
    private DateTimeOffset now = DateTimeOffset.FromUnixTimeSeconds(1_000_000);
    private TaskCompletionSource<bool> wait = new();
    private long savedSeconds;

    public GameSessionsTests()
    {
        var library = new GameLibrary(state, async settings =>
        {
            await Task.Yield();
            savedSeconds = settings.PlayStats.TryGetValue(Game, out var stats) ? stats.Seconds : 0;
        }, null!, () => { });
        sessions = new(state, window, runtime, library.SaveSettings, () => { }, () => now, (_, _) => wait.Task);
    }

    private Task Launch(string platform = Platforms.Pc, bool tv = false, bool direct = false) => sessions.Launch(() => Task.FromResult(new LaunchPlan
    {
        Platform = platform, Mode = LaunchModes.Game, Label = "Jogo", Application = "Jogo", Installation = new("jogo.exe", "."),
        GameId = Game, DirectWindow = direct, StateKeys = platform == Platforms.Pc ? null : ("F2", "F12"),
    }), tv);

    [Fact]
    public async Task Erro_ao_abrir_encerra_a_sessao_e_permite_tentar_de_novo()
    {
        runtime.StartError = new Win32Exception(740);
        await Launch();
        Assert.Null(state.Session);
        Assert.Matches("Não foi possível abrir Jogo.*administrador", state.Notice);
        await Launch();
        Assert.Equal(2, runtime.Starts);
        Assert.False(sessions.Active);
    }

    [Fact]
    public async Task O_controle_salva_carrega_e_encerra_so_com_o_jogo_aberto()
    {
        await Launch(Platforms.Ps2);
        var before = runtime.Sent.Count;
        sessions.PadAction("save");
        Assert.Equal(before, runtime.Sent.Count);
        runtime.Line("embedded");
        sessions.PadAction("save");
        sessions.PadAction("load");
        sessions.PadAction("quit");
        Assert.Equal(["press 2", "press 12", "ask-close"], runtime.Sent.Skip(before));
        Assert.Throws<ArgumentException>(() => sessions.PadAction("outra"));
        // The bridge only asks for the end when the game is in front.
        runtime.Line("close-request");
        Assert.Equal("close", runtime.Sent.Last());
        Assert.Equal(SessionPhases.Closing, state.Session!.Phase);
    }

    [Fact]
    public async Task Um_jogo_de_PC_so_pode_ser_encerrado_pelo_controle()
    {
        await Launch();
        runtime.Line("embedded");
        var before = runtime.Sent.Count;
        sessions.PadAction("save");
        Assert.Equal(before, runtime.Sent.Count);
        sessions.PadAction("quit");
        Assert.Equal("ask-close", runtime.Sent.Last());
    }

    [Fact]
    public async Task So_uma_sessao_pode_abrir_por_vez()
    {
        var plan = new TaskCompletionSource<LaunchPlan>();
        var first = sessions.Launch(() => plan.Task);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Launch());
        plan.SetException(new InvalidOperationException("indisponível"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => first);
        await Launch();
        Assert.NotNull(state.Session);
    }

    [Fact]
    public async Task Fechar_o_app_grava_o_tempo_jogado_antes_de_concluir()
    {
        await Launch();
        now += TimeSpan.FromSeconds(90);
        var release = sessions.ReleaseForExit();
        Assert.Equal("detach", runtime.Sent.Last());
        Assert.False(release.IsCompleted);
        runtime.Line("external");
        await release;
        Assert.Equal(90, savedSeconds);
    }

    [Fact]
    public async Task Fechar_o_app_nao_espera_para_sempre_por_uma_ponte_que_nao_responde()
    {
        await Launch();
        now += TimeSpan.FromSeconds(10);
        var release = sessions.ReleaseForExit();
        wait.SetResult(true);
        await release;
        Assert.Equal(10, savedSeconds);
    }

    [Fact]
    public async Task Janela_ja_destacada_tambem_tem_o_tempo_gravado_ao_fechar_o_app()
    {
        await Launch();
        runtime.Line("external");
        now += TimeSpan.FromSeconds(30);
        await sessions.ReleaseForExit();
        Assert.Equal(30, savedSeconds);
        Assert.DoesNotContain("detach", runtime.Sent);
    }

    [Fact]
    public async Task Jogo_que_termina_durante_o_fechamento_nao_conta_o_tempo_em_dobro()
    {
        await Launch();
        now += TimeSpan.FromSeconds(60);
        var release = sessions.ReleaseForExit();
        runtime.Line("ended");
        await release;
        Assert.Null(state.Session);
        Assert.Equal(60, savedSeconds);
    }

    [Fact]
    public async Task Jogo_aberto_pelo_Modo_TV_mantem_a_tela_cheia_ate_terminar_e_devolve_o_foco()
    {
        window.IsFullscreen = true;
        await Launch(tv: true);
        Assert.Equal("viewport fullscreen", runtime.Sent.Last());
        foreach (var line in new[] { "starting", "waiting", "embedded" })
        {
            runtime.Line(line);
            Assert.True(window.IsFullscreen);
            Assert.True(state.Session!.Tv);
        }
        Assert.Equal(0, window.Focused);
        runtime.Line("ended");
        Assert.Null(state.Session);
        Assert.True(window.IsFullscreen);
        Assert.Equal(1, window.Focused);
    }

    [Fact]
    public async Task F11_devolve_a_janela_que_nao_volta_sozinha_a_tela_cheia()
    {
        await Launch(tv: true);
        Assert.True(window.IsFullscreen);
        runtime.Line("embedded");
        runtime.Line("leave-fullscreen");
        Assert.False(window.IsFullscreen);
        Assert.False(state.Session!.Tv);
        runtime.Line("starting");
        runtime.Line("embedded");
        Assert.False(window.IsFullscreen);
    }

    [Fact]
    public async Task Jogo_destacado_sai_da_tela_cheia_do_Modo_TV()
    {
        await Launch(tv: true);
        runtime.Line("external");
        Assert.False(window.IsFullscreen);
        Assert.False(state.Session!.Tv);
    }

    [Fact]
    public async Task Jogo_em_janela_direta_do_Modo_TV_recupera_a_tela_cheia_depois_de_minimizar()
    {
        window.IsFullscreen = true;
        await Launch(tv: true, direct: true);
        Assert.Equal("direct", runtime.Display);
        Assert.Equal("viewport fullscreen", runtime.Sent.Last());
        runtime.Line("embedded");
        Assert.True(state.Session!.Fullscreen);
        window.IsMinimized = true;
        sessions.OnMinimize();
        Assert.Equal("viewport", runtime.Sent.Last());
        window.IsMinimized = false;
        sessions.OnRestore();
        Assert.Equal("viewport fullscreen", runtime.Sent.Last());
        runtime.Line("leave-fullscreen");
        Assert.False(state.Session!.Fullscreen);
        Assert.False(window.IsFullscreen);
    }

    [Fact]
    public async Task Jogo_aberto_pela_area_de_trabalho_continua_saindo_da_tela_cheia_ao_terminar()
    {
        await Launch();
        runtime.Line("embedded");
        sessions.WindowAction("toggle-fullscreen");
        Assert.True(window.IsFullscreen);
        runtime.Line("ended");
        Assert.False(window.IsFullscreen);
        Assert.Equal(0, window.Focused);
    }

    [Fact]
    public async Task O_fim_do_emulador_encerra_a_sessao_e_informa_o_codigo_de_falha()
    {
        await Launch(Platforms.Ps2);
        runtime.Exit(unchecked((int)0xC0000005));
        Assert.Null(state.Session);
        Assert.Equal("Jogo encerrou com o código 3221225477.", state.Notice);
    }

    [Fact]
    public async Task Jogo_de_PC_que_troca_de_processo_continua_ate_a_ponte_terminar()
    {
        await Launch();
        runtime.Exit(0);
        Assert.NotNull(state.Session);
        runtime.Line("ended");
        Assert.Null(state.Session);
    }

    [Fact]
    public async Task Sem_a_ponte_o_jogo_continua_na_janela_original()
    {
        await Launch();
        runtime.Unavailable();
        Assert.Equal(SessionPhases.External, state.Session!.Phase);
        Assert.Throws<InvalidOperationException>(sessions.Stop);
        Assert.Throws<InvalidOperationException>(sessions.Attach);
        runtime.Exit(0);
        Assert.Null(state.Session);
    }

    [Fact]
    public async Task Fechamento_sem_resposta_avisa_que_pode_haver_uma_confirmacao()
    {
        await Launch();
        runtime.Line("embedded");
        sessions.Stop();
        Assert.Equal("close", runtime.Sent.Last());
        runtime.Line("waiting");
        Assert.Equal(SessionPhases.Closing, state.Session!.Phase);
        wait.SetResult(true);
        for (var attempt = 0; attempt < 200 && state.Session.Phase == SessionPhases.Closing; attempt++) await Task.Delay(5);
        Assert.Equal(SessionPhases.Embedded, state.Session.Phase);
        Assert.Contains("confirmação", state.Session.Detail);
    }

    [Fact]
    public async Task O_modo_de_exibicao_escolhido_vale_na_proxima_abertura()
    {
        await Launch();
        Assert.Equal(DisplayModes.Fit, runtime.Display);
        await sessions.SetDisplayMode(DisplayModes.Stretch);
        Assert.Equal("display stretch", runtime.Sent.Last());
        runtime.Line("ended");
        await Launch();
        Assert.Equal(DisplayModes.Stretch, runtime.Display);
        Assert.Equal(DisplayModes.Stretch, state.Session!.DisplayMode);
    }

    [Fact]
    public async Task A_area_do_jogo_acompanha_a_janela()
    {
        sessions.SetViewport(new(10, 20, 300, 200));
        await Launch();
        Assert.Equal("viewport 10 20 300 200", runtime.Sent.Last());
        runtime.Line("size 640 480");
        Assert.Equal(new WindowSize(640, 480), state.Session!.WindowSize);
        window.IsMinimized = true;
        sessions.OnMinimize();
        Assert.Equal("viewport", runtime.Sent.Last());
    }
}
