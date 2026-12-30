using System.Runtime.InteropServices;
using EmulaGames.Infrastructure;

namespace EmulaGames.Presentation;

// Two copies on the same profile would overwrite the preferences of each other.
internal sealed class SingleInstance : IDisposable
{
    private readonly EventWaitHandle opened;
    private RegisteredWaitHandle? waiting;
    public bool IsFirst { get; }

    public SingleInstance(string profile)
    {
        opened = new(false, EventResetMode.AutoReset, @"Local\EmulaGames-" + Paths.GameId("profile", profile), out var created);
        IsFirst = created;
    }

    public void OpenFirst()
    {
        const int anyProcess = -1;
        // Only the program that the user has just opened may bring another window to the front.
        AllowSetForegroundWindow(anyProcess);
        opened.Set();
    }

    public void OnOpened(Action action) =>
        waiting = ThreadPool.RegisterWaitForSingleObject(opened, (_, _) => action(), null, Timeout.Infinite, false);

    public void Dispose()
    {
        waiting?.Unregister(null);
        opened.Dispose();
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int process);
}
