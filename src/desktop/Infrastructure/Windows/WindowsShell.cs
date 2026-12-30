using System.Diagnostics;
using EmulaGames.Application;

namespace EmulaGames.Infrastructure.Windows;

internal sealed class WindowsShell : ISystemShell
{
    public void OpenPage(string url)
    {
        using (Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })) { }
    }

    public void ShowInFolder(string path)
    {
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        using (Process.Start(new ProcessStartInfo(explorer, "/select,\"" + path + "\"") { UseShellExecute = false })) { }
    }

    public Task ShutdownComputer() => Task.Run(() =>
    {
        // A delay would make Windows force other programs to close, losing unsaved work.
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/s /t 0")
        {
            UseShellExecute = false, CreateNoWindow = true,
        });
        process.WaitForExit();
        if (process.ExitCode != 0) throw new InvalidOperationException("O Windows não permitiu desligar o computador.");
    });
}
