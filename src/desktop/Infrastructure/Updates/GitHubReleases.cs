using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Updates;

internal sealed class PrivateRepositoryException()
    : Exception("O repositório das atualizações é privado. Informe um código de acesso do GitHub.");

// As versões são publicadas em Releases. O código de acesso só é necessário se o repositório for privado.
internal sealed class GitHubReleases
{
    public const string Repository = "devsousaleon/emulagames";
    private const string Api = "https://api.github.com/repos/" + Repository, AssetName = "EmulaGames.exe";
    private const long MaximumSize = 1024 * 1024 * 1024;
    private const int MaximumRedirects = 5;
    private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(30);

    private readonly HttpMessageInvoker client;

    // Redirects are followed here, so the handler must not follow them on its own.
    public GitHubReleases(HttpMessageHandler? handler = null) =>
        client = new(handler ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });

    private async Task<HttpResponseMessage> Send(string url, string accept, string? token, CancellationToken cancellation)
    {
        var address = new Uri(url);
        for (var redirects = 0; ; redirects++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("EmulaGames", null));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
            // O GitHub responde com um endereço temporário em outro servidor, que não deve receber o código de acesso.
            if (token is not null && address.Host == "api.github.com") request.Headers.Authorization = new("Bearer", token);
            var response = await client.SendAsync(request, cancellation);
            if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308) || response.Headers.Location is not { } location) return response;
            response.Dispose();
            address = new Uri(address, location);
            if (redirects == MaximumRedirects || address.Scheme != Uri.UriSchemeHttps) throw new HttpRequestException("Redirecionamento recusado.");
        }
    }

    public async Task<Release> Latest(string? token = null)
    {
        using var timeout = new CancellationTokenSource(StallTimeout);
        using var response = await Request(Api + "/releases/latest");
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new InvalidOperationException("O GitHub recusou o código de acesso. Ele pode estar incorreto ou vencido.");
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            // GitHub hides private repositories, so the repository itself tells the two cases apart.
            using var repository = await Request(Api);
            if (repository.StatusCode != HttpStatusCode.NotFound) throw new InvalidOperationException("Nenhuma versão publicada foi encontrada.");
            throw token is null ? new PrivateRepositoryException()
                : new InvalidOperationException("O código de acesso não tem permissão para ler o repositório das atualizações.");
        }
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("O servidor de atualizações respondeu com o código " + (int)response.StatusCode + ".");
        return Parse(await response.Content.ReadAsStringAsync(), token is not null) ?? throw new InvalidDataException("A versão publicada está incompleta.");

        async Task<HttpResponseMessage> Request(string url)
        {
            try { return await Send(url, "application/vnd.github+json", token, timeout.Token); }
            catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
            {
                throw new IOException("Não foi possível acessar o servidor de atualizações. Verifique a conexão com a internet.", error);
            }
        }
    }

    private static Release? Parse(string body, bool isPrivate)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (Text(root, "tag_name") is not { } tag || Versions.Normalize(tag) is not { } version ||
                !root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;
            var asset = assets.EnumerateArray().FirstOrDefault(item => Text(item, "name") == AssetName);
            var digest = Regex.Match(Text(asset, "digest") ?? "", @"^sha256:([0-9a-f]{64})\z", RegexOptions.IgnoreCase);
            // Private files are only available through the API.
            var url = Text(asset, isPrivate ? "url" : "browser_download_url");
            var origin = isPrivate ? Api + "/releases/assets/" : "https://github.com/" + Repository + "/releases/download/";
            if (!digest.Success || url?.StartsWith(origin, StringComparison.Ordinal) != true ||
                !asset.TryGetProperty("size", out var bytes) || bytes.ValueKind != JsonValueKind.Number ||
                !bytes.TryGetInt64(out var size) || size is < 1 or > MaximumSize) return null;
            return new(version, url, size, digest.Groups[1].Value.ToLowerInvariant());
        }
        catch (JsonException) { return null; }
    }

    private static string? Text(JsonElement parent, string key) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private static string Hex(byte[] hash) => BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();

    private static bool HasHash(string file, string sha256)
    {
        try
        {
            using var algorithm = SHA256.Create();
            using var input = File.OpenRead(file);
            return Hex(algorithm.ComputeHash(input)) == sha256;
        }
        catch (Exception error) when (Files.IsAccessError(error)) { return false; }
    }

    public async Task<string> Download(string directory, Release release, string? token, Action<int> progress)
    {
        var file = Path.Combine(directory, "EmulaGames-" + release.Version + ".exe");
        if (await Task.Run(() => HasHash(file, release.Sha256))) return file;
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
        Directory.CreateDirectory(directory);

        var partial = file + ".partial";
        try
        {
            await Receive(partial, release, token, progress);
            Files.Replace(partial, file);
            return file;
        }
        catch
        {
            try { File.Delete(partial); }
            catch (Exception error) when (Files.IsAccessError(error)) { }
            throw;
        }
    }

    private async Task Receive(string partial, Release release, string? token, Action<int> progress)
    {
        // The limit applies to silence from the server, so a slow connection can still finish.
        using var timeout = new CancellationTokenSource(StallTimeout);
        using var response = await Network(() => Send(release.Url, "application/octet-stream", token, timeout.Token));
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("O download da atualização falhou com o código " + (int)response.StatusCode + ".");
        // Reads on .NET Framework ignore the cancellation, so a stalled one only ends when the response is closed.
        using var abort = timeout.Token.Register(response.Dispose);
        using var input = await Network(() => response.Content.ReadAsStreamAsync());
        using var algorithm = SHA256.Create();
        using var output = File.Create(partial);
        var buffer = new byte[128 * 1024];
        long received = 0;
        var reported = 0;
        for (int count; (count = await Network(() => input.ReadAsync(buffer, 0, buffer.Length))) > 0;)
        {
            timeout.CancelAfter(StallTimeout);
            received += count;
            if (received > release.Size) throw new InvalidDataException("O arquivo da atualização tem um tamanho inesperado.");
            algorithm.TransformBlock(buffer, 0, count, null, 0);
            await output.WriteAsync(buffer, 0, count);
            // Each report publishes the whole snapshot to the interface.
            var percent = (int)(received * 20 / release.Size) * 5;
            if (percent > reported) progress(reported = percent);
        }
        algorithm.TransformFinalBlock(buffer, 0, 0);
        if (received != release.Size || Hex(algorithm.Hash) != release.Sha256)
            throw new InvalidDataException("O arquivo da atualização não passou na verificação de integridade e foi descartado.");
    }

    private static async Task<T> Network<T>(Func<Task<T>> request)
    {
        try { return await request(); }
        catch (Exception error) { throw new IOException("O download da atualização foi interrompido.", error); }
    }
}
