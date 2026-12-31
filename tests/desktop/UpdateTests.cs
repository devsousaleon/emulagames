using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using EmulaGames.Application;
using EmulaGames.Domain;
using EmulaGames.Infrastructure.Updates;

namespace EmulaGames.Tests;

public sealed class UpdateTests : IDisposable
{
    private const string Url = "https://github.com/" + GitHubReleases.Repository + "/releases/download/v0.3.0/EmulaGames.exe";
    private const string PrivateUrl = "https://api.github.com/repos/" + GitHubReleases.Repository + "/releases/assets/7";
    private const string Storage = "https://objects.example/arquivo";
    private static readonly string Token = "github_pat_" + new string('a', 30);
    private static readonly byte[] Content = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("executável novo ", 1000)));
    private static readonly string Hash = BitConverter.ToString(SHA256.Create().ComputeHash(Content)).Replace("-", "").ToLowerInvariant();
    private static readonly Release Published = new("0.3.0", Url, Content.Length, Hash);
    private readonly TemporaryDirectory folder = new();
    private string Updates => folder["updates"];

    public void Dispose() => folder.Dispose();

    private sealed class Server(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            await Task.Yield();
            return reply(request);
        }
    }

    private static GitHubReleases Releases(Func<HttpRequestMessage, HttpResponseMessage> reply) => new(new Server(reply));
    private static HttpResponseMessage Reply(string body, int status = 200) => new((HttpStatusCode)status) { Content = new StringContent(body) };
    private static HttpResponseMessage Bytes(byte[] body) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };
    private static JsonObject Asset() => new()
    {
        ["name"] = "EmulaGames.exe", ["size"] = Content.Length, ["digest"] = "sha256:" + Hash, ["browser_download_url"] = Url, ["url"] = PrivateUrl,
    };
    private static string Body(JsonObject asset, string tag = "v0.3.0") =>
        new JsonObject { ["tag_name"] = tag, ["assets"] = new JsonArray(asset) }.ToJsonString();

    [Theory]
    [InlineData("v0.10.0", "0.9.9", true)]
    [InlineData("0.2.0", "0.2.0", false)]
    [InlineData("0.1.9", "0.2.0", false)]
    [InlineData("1.0.0", "0.9.9", true)]
    [InlineData("1.0.0-beta", "0.2.0", false)]
    [InlineData("0.9.0", "1.0.0", false)]
    public void Compara_versoes_por_numero(string candidate, string current, bool expected) => Assert.Equal(expected, Versions.IsNewer(candidate, current));

    [Fact]
    public async Task Le_a_versao_publicada_e_recusa_dados_incompletos_ou_de_outra_origem()
    {
        Assert.Equal(Published, await Releases(_ => Reply(Body(Asset()))).Latest());
        var invalid = new List<string> { "", "null", "{}", "[]", "{\"tag_name\":\"v0.3.0\",\"assets\":[]}", Body(Asset(), "nova") };
        foreach (var (key, value) in new (string, JsonNode?)[] { ("digest", null), ("size", 0), ("size", "7"), ("browser_download_url", "https://exemplo.com/EmulaGames.exe") })
        {
            var asset = Asset();
            asset[key] = value;
            invalid.Add(Body(asset));
        }
        foreach (var body in invalid)
            Assert.Contains("incompleta", (await Assert.ThrowsAsync<InvalidDataException>(() => Releases(_ => Reply(body)).Latest())).Message);
        await Fails(Releases(_ => Reply("{}", 403)).Latest(), "código 403");
        await Fails(Releases(_ => throw new HttpRequestException("falhou")).Latest(), "conexão com a internet");
    }

    private static async Task Fails(Task task, string message) => Assert.Contains(message, (await Assert.ThrowsAnyAsync<Exception>(() => task)).Message);

    [Fact]
    public async Task Baixa_verifica_e_reaproveita_o_arquivo()
    {
        var percents = new List<int>();
        var file = await Releases(_ => Bytes(Content)).Download(Updates, Published, null, percents.Add);
        Assert.Equal(Content, File.ReadAllBytes(file));
        Assert.Equal(100, percents.Last());
        Assert.Equal(file, await Releases(_ => throw new HttpRequestException("não deveria baixar")).Download(Updates, Published, null, _ => { }));
        File.WriteAllText(file, "alterado");
        await Releases(_ => Bytes(Content)).Download(Updates, Published, null, _ => { });
        Assert.Equal(Content, File.ReadAllBytes(file));
    }

    private sealed class BrokenStream : MemoryStream
    {
        private bool started;
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellation)
        {
            if (started) throw new IOException("conexão perdida");
            started = true;
            return Task.FromResult(10);
        }
    }

    [Fact]
    public async Task Descarta_downloads_adulterados_truncados_maiores_ou_interrompidos()
    {
        var changed = (byte[])Content.Clone();
        changed[0] ^= 1;
        foreach (var (reply, message) in new (Func<HttpResponseMessage>, string)[]
        {
            (() => Bytes(changed), "integridade"), (() => Bytes([.. Content.Skip(1)]), "integridade"),
            (() => Bytes([.. Content, .. Content]), "tamanho inesperado"),
            (() => new(HttpStatusCode.OK) { Content = new StreamContent(new BrokenStream()) }, "interrompido"),
        })
        {
            await Fails(Releases(_ => reply()).Download(Updates, Published, null, _ => { }), message);
            Assert.Empty(Directory.GetFiles(Updates));
        }
    }

    [Fact]
    public async Task O_pedido_de_instalacao_informa_arquivo_hash_e_reinicio_ao_lancador()
    {
        var request = folder["update.txt"];
        var updates = new PortableUpdates(Releases(_ => Reply("{}")), () => null, folder.Path, request);
        await updates.RequestInstall(@"C:\Jogos\não.exe", Published, false);
        Assert.Equal(Encoding.UTF8.GetBytes("C:\\Jogos\\não.exe\n" + Hash + "\nexit"), File.ReadAllBytes(request));
        await updates.RequestInstall(@"C:\Jogos\não.exe", Published, true);
        Assert.EndsWith("\nrestart", File.ReadAllText(request));
    }

    [Fact]
    public async Task Diferencia_repositorio_privado_codigo_recusado_e_falta_de_versoes()
    {
        await Assert.ThrowsAsync<PrivateRepositoryException>(() => Releases(_ => Reply("{}", 404)).Latest());
        await Fails(Releases(_ => Reply("{}", 404)).Latest(Token), "permissão");
        await Fails(Releases(_ => Reply("{}", 401)).Latest(Token), "vencido");
        await Fails(Releases(request => Reply("{}", request.RequestUri.AbsolutePath.EndsWith("/latest") ? 404 : 200)).Latest(), "Nenhuma versão");
    }

    [Fact]
    public async Task O_repositorio_privado_recebe_o_codigo_somente_pela_API()
    {
        var requests = new List<(string, string?)>();
        var updates = new PortableUpdates(Releases(request =>
        {
            requests.Add((request.RequestUri.Host, request.Headers.Authorization?.Parameter));
            if (request.RequestUri.AbsoluteUri == Storage) return Bytes(Content);
            if (request.Headers.Authorization is null) return Reply("{}", 404);
            if (request.RequestUri.AbsoluteUri != PrivateUrl) return Reply(Body(Asset()));
            return new(HttpStatusCode.Found) { Headers = { Location = new(Storage) } };
        }), () => Token, folder.Path, folder["update.txt"]);
        var file = await updates.Download(await updates.Latest(), _ => { });
        Assert.Equal(Content, File.ReadAllBytes(file));
        Assert.Equal([("api.github.com", null), ("api.github.com", null), ("api.github.com", Token), ("api.github.com", Token), ("objects.example", null)], requests);
    }

    [Fact]
    public async Task O_repositorio_publico_atualiza_sem_usar_o_codigo_salvo()
    {
        var updates = new PortableUpdates(Releases(request => request.Headers.Authorization is not null ? Reply("{}", 401)
            : request.RequestUri.AbsoluteUri == Url ? Bytes(Content) : Reply(Body(Asset()))), () => Token, folder.Path, folder["update.txt"]);
        Assert.Equal(Content, File.ReadAllBytes(await updates.Download(await updates.Latest(), _ => { })));
    }

    [Theory]
    [InlineData("http://objects.example/arquivo")]
    [InlineData(Url)]
    public async Task Recusa_redirecionamento_sem_criptografia_ou_sem_fim(string location) =>
        await Fails(Releases(_ => new(HttpStatusCode.Found) { Headers = { Location = new(location) } }).Download(Updates, Published, null, _ => { }), "interrompido");

    [Fact]
    public void O_codigo_de_acesso_e_cifrado_recarregado_e_removido()
    {
        var file = folder["github-access.bin"];
        var saved = new AccessToken(file);
        Assert.Null(saved.Value);
        foreach (var invalid in new[] { null, "", "curto", Token + "\nX: y" }) Assert.Throws<ArgumentException>(() => saved.Set(invalid));
        saved.Set(" " + Token + "\n");
        Assert.DoesNotContain(Token, Encoding.UTF8.GetString(File.ReadAllBytes(file)));
        Assert.Equal(Token, new AccessToken(file).Value);
        saved.Clear();
        Assert.Null(new AccessToken(file).Value);
        File.WriteAllText(file, "v10 da versão anterior");
        Assert.Null(new AccessToken(file).Value);
    }

    [Fact]
    public async Task O_aplicativo_instalado_entrega_a_nova_versao_ao_instalador_dela()
    {
        folder.Write(@"EmulaGames\app\EmulaGames.exe", "");
        Assert.Null(AppInstallation.Find(folder["EmulaGames", "app"]));
        folder.Write(@"EmulaGames\EmulaGames-Setup.exe", "");
        Assert.Null(AppInstallation.Find(folder["EmulaGames"]));
        var installation = AppInstallation.Find(folder["EmulaGames", "app"] + "\\")!;
        Assert.Equal(folder["EmulaGames", "EmulaGames-Setup.exe"], installation.Setup);
        Assert.Null(installation.FailedVersion);

        var updates = new InstalledUpdates(new(), () => null, folder["perfil"], installation);
        Assert.Null(updates.Command(7));
        var file = folder.Write("novo.exe", "nova versão");
        using var algorithm = System.Security.Cryptography.SHA256.Create();
        var hash = BitConverter.ToString(algorithm.ComputeHash(File.ReadAllBytes(file))).Replace("-", "").ToLowerInvariant();
        await updates.RequestInstall(file, Published with { Sha256 = hash }, false);
        Assert.Equal("--update 7", updates.Command(7)!.Arguments);
        await updates.RequestInstall(file, Published with { Sha256 = hash }, true);
        Assert.Equal("--update 7 restart", updates.Command(7)!.Arguments);
        // Another program may have changed the file after the download.
        File.AppendAllText(file, "x");
        Assert.Null(updates.Command(7));

        folder.Write(@"EmulaGames\falha.txt", "0.3.0");
        Assert.Equal("0.3.0", installation.FailedVersion);
    }

    private sealed class Adapters : IUpdateAdapters
    {
        public List<string> Calls { get; } = [];
        public Func<Release> OnLatest { get; set; } = () => Published;
        public Action<bool> OnInstall { get; set; } = _ => { };
        public Task<Release> Latest() => Task.FromResult(OnLatest());
        public Task<string> Download(Release release, Action<int> progress) => Task.FromResult("novo.exe");
        public Task Prune() { Calls.Add("prune"); return Task.CompletedTask; }
        public Task RequestInstall(string file, Release release, bool restart)
        {
            Calls.Add(restart ? "restart" : "exit");
            OnInstall(restart);
            return Task.CompletedTask;
        }
    }

    private readonly Adapters adapters = new();
    private readonly AppState state = new() { Version = "0.2.0" };
    private bool game;

    private AppUpdates Create(Func<TimeSpan, CancellationToken, Task>? delay = null) =>
        new(state, adapters, () => game, () => adapters.Calls.Add("quit"), () => { }, delay);

    [Fact]
    public async Task Prepara_a_atualizacao_para_o_fechamento_e_reinicia_a_pedido()
    {
        var updates = Create();
        await Fails(updates.InstallNow(), "Nenhuma atualização");
        await updates.Check();
        Assert.Equal(new UpdateStatus("ready", "0.3.0"), state.Update);
        Assert.Equal(["exit"], adapters.Calls);
        await updates.InstallNow();
        Assert.Equal(["exit", "restart", "quit"], adapters.Calls);
    }

    [Fact]
    public async Task Nunca_reinicia_com_um_jogo_aberto_nem_quando_ele_abre_durante_o_pedido()
    {
        adapters.OnInstall = restart => game |= restart;
        var updates = Create();
        await updates.Check();
        game = true;
        await Fails(updates.InstallNow(), "Encerre o jogo");
        Assert.Equal(["exit"], adapters.Calls);
        game = false;
        await Fails(updates.InstallNow(), "Encerre o jogo");
        Assert.Equal(["exit", "restart", "exit"], adapters.Calls);
    }

    [Fact]
    public async Task Falhas_ficam_na_situacao_da_atualizacao_e_permitem_tentar_de_novo()
    {
        adapters.OnLatest = () => throw new IOException("sem rede");
        var updates = Create();
        await updates.Check();
        Assert.Equal(new UpdateStatus("failed", Detail: "sem rede"), state.Update);
        Assert.Equal("", state.Notice);
        adapters.OnLatest = () => Published;
        await updates.Check();
        Assert.Equal("ready", state.Update.Phase);
    }

    [Fact]
    public async Task A_mesma_versao_nao_e_baixada_e_limpa_arquivos_antigos()
    {
        adapters.OnLatest = () => Published with { Version = "0.2.0" };
        await Create().Check();
        Assert.Equal("current", state.Update.Phase);
        Assert.Equal(["prune"], adapters.Calls);
    }

    [Fact]
    public void A_procura_automatica_espera_o_fim_do_jogo()
    {
        var waits = new List<(TimeSpan Time, TaskCompletionSource<bool> Finish)>();
        var updates = Create((time, cancellation) =>
        {
            var finish = new TaskCompletionSource<bool>();
            cancellation.Register(() => finish.TrySetCanceled());
            waits.Add((time, finish));
            return finish.Task;
        });
        game = true;
        updates.Start();
        waits[0].Finish.SetResult(true);
        SpinWait.SpinUntil(() => waits.Count == 2, 2000);
        Assert.Equal("idle", state.Update.Phase);
        game = false;
        waits[1].Finish.SetResult(true);
        SpinWait.SpinUntil(() => waits.Count == 3, 2000);
        Assert.Equal("ready", state.Update.Phase);
        Assert.Equal([TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(10), TimeSpan.FromHours(6)], waits.Select(wait => wait.Time));
        updates.Stop();
    }
}
