using System.Runtime.InteropServices;
using EmulaGames.Application;
using EmulaGames.Domain;
using EmulaGames.Infrastructure.Windows;

namespace EmulaGames.Tests;

public sealed class WindowsRuntimeTests : IDisposable
{
    private readonly TemporaryDirectory home = new();
    public void Dispose() => home.Dispose();

    private static LaunchPlan Plan(string executable, params string[] arguments) => new()
    {
        Platform = Platforms.Ps2, Mode = LaunchModes.Game, Label = "Jogo", Application = "Jogo",
        Installation = new(executable, Path.GetDirectoryName(executable)!), Arguments = arguments,
    };

    [Theory]
    [InlineData("simples")]
    [InlineData("")]
    [InlineData(@"C:\Meus Jogos\Ação\")]
    [InlineData("aspas \" e \\\" juntas")]
    [InlineData(@"\\servidor\pasta com espaço\\")]
    public void Os_argumentos_chegam_iguais_ao_programa(string argument)
    {
        var list = CommandLineToArgv("programa " + CommandLine.Join([argument, "fim"]), out var count);
        try
        {
            Assert.Equal(["programa", argument, "fim"], Enumerable.Range(0, count).Select(index => Marshal.PtrToStringUni(Marshal.ReadIntPtr(list, index * IntPtr.Size))));
        }
        finally { Marshal.FreeHGlobal(list); }
    }

    [Fact]
    public async Task O_codigo_de_saida_do_programa_e_informado()
    {
        var finished = new TaskCompletionSource<int>();
        var runtime = new WindowsGameRuntime("ausente.exe", () => IntPtr.Zero, new SynchronizationContext());
        Assert.True(runtime.Start(Plan(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c", "exit", "3"), finished.SetResult) > 0);
        Assert.Same(finished.Task, await Task.WhenAny(finished.Task, Task.Delay(10_000)));
        Assert.Equal(3, await finished.Task);
    }

    [Fact]
    public void Executavel_invalido_e_recusado_ao_abrir()
    {
        home.Write("jogo.exe", "não é um executável");
        var runtime = new WindowsGameRuntime("ausente.exe", () => IntPtr.Zero, new SynchronizationContext());
        Assert.ThrowsAny<Exception>(() => runtime.Start(Plan(home["jogo.exe"]), _ => { }));
        Assert.ThrowsAny<Exception>(() => runtime.OpenBridge(1, Plan(home["jogo.exe"]), "fit", _ => { }, () => { }));
    }

    [DllImport("shell32.dll", EntryPoint = "CommandLineToArgvW", CharSet = CharSet.Unicode)]
    private static extern IntPtr CommandLineToArgv(string command, out int count);
}
