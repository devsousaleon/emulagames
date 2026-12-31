using EmulaGames.Application;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Updates;

internal abstract class ReleaseUpdates(GitHubReleases releases, Func<string?> getToken, string userData) : IUpdateAdapters
{
    private readonly string directory = Path.Combine(userData, "updates");
    private string? releaseToken;

    public virtual async Task<Release> Latest()
    {
        releaseToken = null;
        // A public repository needs no token, so an expired one must not block the update.
        try { return await releases.Latest(); }
        catch (PrivateRepositoryException) when (getToken() is not null)
        {
            var token = getToken();
            var release = await releases.Latest(token);
            releaseToken = token;
            return release;
        }
    }

    public Task<string> Download(Release release, Action<int> progress) => releases.Download(directory, release, releaseToken, progress);

    public Task Prune() => Task.Run(() =>
    {
        try { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
        catch (Exception error) when (Files.IsAccessError(error)) { }
    });

    public abstract Task RequestInstall(string file, Release release, bool restart);
}

internal sealed class PortableUpdates(GitHubReleases releases, Func<string?> getToken, string userData, string requestFile)
    : ReleaseUpdates(releases, getToken, userData)
{
    // The portable launcher installs EmulaGames after the application exits.
    public void RequestSetup() => Files.WriteAtomic(requestFile + ".install", "");

    public override Task RequestInstall(string file, Release release, bool restart) =>
        Task.Run(() => Files.WriteAtomic(requestFile, string.Join("\n", file, release.Sha256, restart ? "restart" : "exit")));
}
