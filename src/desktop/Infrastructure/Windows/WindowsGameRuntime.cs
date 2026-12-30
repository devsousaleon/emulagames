using System.Diagnostics;
using System.Text;
using EmulaGames.Application;

namespace EmulaGames.Infrastructure.Windows;

internal sealed class WindowsGameRuntime(string bridgeExecutable, Func<IntPtr> getWindow, SynchronizationContext context) : IGameRuntime
{
    public int Start(LaunchPlan plan, Action<int> exited)
    {
        var process = new Process
        {
            StartInfo = new(plan.Installation.Executable, CommandLine.Join(plan.Arguments))
            {
                WorkingDirectory = plan.Installation.WorkingDirectory, UseShellExecute = false,
            },
            EnableRaisingEvents = true,
        };
        foreach (var variable in plan.Installation.Environment) process.StartInfo.EnvironmentVariables[variable.Key] = variable.Value;
        process.Exited += (_, _) => context.Post(_ =>
        {
            var code = process.ExitCode;
            process.Dispose();
            exited(code);
        }, null);
        process.Start();
        return process.Id;
    }

    public IWindowBridge OpenBridge(int processId, LaunchPlan plan, string display, Action<string> line, Action unavailable)
    {
        var process = new Process
        {
            StartInfo = new(bridgeExecutable, CommandLine.Join([processId.ToString(), getWindow().ToInt64().ToString(), plan.Platform, plan.Mode, display, plan.PauseUnfocused ? "pause" : "run"]))
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            },
        };
        process.OutputDataReceived += (_, output) => context.Post(_ =>
        {
            // The end of the output comes after every line, unlike the exit of the process.
            if (output.Data is { } text) line(text);
            else unavailable();
        }, null);
        process.ErrorDataReceived += (_, output) =>
        {
            if (output.Data is { } text) Trace.TraceWarning("Integração de janelas: " + text);
        };
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return new Bridge(process);
    }

    private sealed class Bridge(Process process) : IWindowBridge
    {
        private bool closed;

        public void Send(string line)
        {
            if (closed) return;
            try
            {
                // The writer of the process may add a byte order mark before the first command.
                var bytes = Encoding.ASCII.GetBytes(line + "\n");
                var input = process.StandardInput.BaseStream;
                input.Write(bytes, 0, bytes.Length);
                input.Flush();
            }
            catch (IOException) { closed = true; }
        }

        public void Close()
        {
            Send("exit");
            closed = true;
        }
    }
}
