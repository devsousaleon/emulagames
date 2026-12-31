using System.Diagnostics;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Updates;

// The place where the installer keeps EmulaGames. Its own file has the emulators and the next installation.
internal sealed record AppInstallation(string Folder)
{
    private const string SetupFile = "EmulaGames-Setup.exe";

    public string Setup => Path.Combine(Folder, SetupFile);

    public static AppInstallation? Find(string application)
    {
        application = Path.GetFullPath(application).TrimEnd('\\');
        if (!Path.GetFileName(application).Equals("app", StringComparison.OrdinalIgnoreCase)) return null;
        var installation = new AppInstallation(Path.GetDirectoryName(application));
        return File.Exists(installation.Setup) ? installation : null;
    }

    // The installer writes this when a version does not open and the previous one returns.
    public string? FailedVersion
    {
        get
        {
            try { return File.ReadAllText(Path.Combine(Folder, "falha.txt")).Trim(); }
            catch (Exception error) when (Files.IsAccessError(error)) { return null; }
        }
    }
}

// The new version comes with its own installer, which starts when this application exits.
internal sealed class InstalledUpdates(GitHubReleases releases, Func<string?> getToken, string userData, AppInstallation installation)
    : ReleaseUpdates(releases, getToken, userData)
{
    private (string File, Release Release, bool Restart)? request;

    public override async Task<Release> Latest()
    {
        var release = await base.Latest();
        if (release.Version == installation.FailedVersion)
            throw new InvalidOperationException("A versão " + release.Version + " não abriu neste computador, e a anterior voltou. O EmulaGames espera a próxima.");
        return release;
    }

    public override Task RequestInstall(string file, Release release, bool restart)
    {
        request = (file, release, restart);
        return Task.CompletedTask;
    }

    // Returns the command only while the file is still the published one.
    public ProcessStartInfo? Command(int process) =>
        request is var (file, release, restart) && GitHubReleases.HasHash(file, release.Sha256)
            ? new(file, "--update " + process + (restart ? " restart" : "")) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(file) } : null;
}
