using EmulaGames.Domain;

namespace EmulaGames.Application;

internal interface IUpdateAdapters
{
    Task<Release> Latest();
    // Only returns a file whose content matches the hash of the release.
    Task<string> Download(Release release, Action<int> progress);
    Task Prune();
    // The portable launcher or the installer continues after the application exits.
    Task RequestInstall(string file, Release release, bool restart);
}

internal sealed class AppUpdates(
    AppState state, IUpdateAdapters? adapters, Func<bool> gameActive, Action quit, Action publish,
    Func<TimeSpan, CancellationToken, Task>? delay = null)
{
    private static readonly TimeSpan FirstCheck = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);
    private static readonly TimeSpan RetryDuringGame = TimeSpan.FromMinutes(10);

    private readonly Func<TimeSpan, CancellationToken, Task> delay = delay ?? Task.Delay;
    private readonly CancellationTokenSource stopping = new();
    private (string File, Release Release)? ready;
    private bool started, running, installing;

    private void Report(UpdateStatus update)
    {
        state.Update = update;
        publish();
    }

    // Failures stay in the update status, so they never interrupt the use of the application.
    public async Task Check()
    {
        if (adapters is null || running || ready is not null) return;
        running = true;
        try
        {
            Report(new("checking"));
            var release = await adapters.Latest();
            if (!Versions.IsNewer(release.Version, state.Version))
            {
                await adapters.Prune();
                Report(new("current"));
                return;
            }
            Report(new("downloading", release.Version, 0));
            var file = await adapters.Download(release, percent => Report(new("downloading", release.Version, percent)));
            await adapters.RequestInstall(file, release, false);
            ready = (file, release);
            Report(new("ready", release.Version));
        }
        catch (Exception error)
        {
            Report(new("failed", Detail: error.Message));
        }
        finally
        {
            running = false;
        }
    }

    public async Task InstallNow()
    {
        if (adapters is null || ready is not var (file, release)) throw new InvalidOperationException("Nenhuma atualização está pronta para instalar.");
        AssertIdle();
        if (installing) return;
        installing = true;
        try
        {
            await adapters.RequestInstall(file, release, true);
            // A game may have started while the request was being written.
            if (gameActive()) await adapters.RequestInstall(file, release, false);
            AssertIdle();
            quit();
        }
        finally
        {
            installing = false;
        }
    }

    private void AssertIdle()
    {
        if (gameActive()) throw new InvalidOperationException("Encerre o jogo antes de instalar a atualização.");
    }

    public async void Start()
    {
        if (adapters is null || started) return;
        started = true;
        var wait = FirstCheck;
        try
        {
            while (true)
            {
                await delay(wait, stopping.Token);
                if (gameActive())
                {
                    wait = RetryDuringGame;
                    continue;
                }
                await Check();
                wait = CheckInterval;
            }
        }
        catch (OperationCanceledException) { }
    }

    public void Stop() => stopping.Cancel();
}
