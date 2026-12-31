using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyProduct("EmulaGames")]
[assembly: AssemblyTitle("EmulaGames")]

internal static class PortableLauncher
{
    private static readonly Assembly Package = Assembly.GetExecutingAssembly();

    public static readonly string Executable = Package.Location;
    private static readonly string Replaced = Executable + ".emulagames-old";
    private static readonly string Incoming = Executable + ".emulagames-new";

    private sealed class Step
    {
        public readonly int Percent;
        public readonly string Label;
        public Step(int percent, string label) { Percent = percent; Label = label; }
    }

    private sealed class StartupWindow : Form
    {
        private readonly Bitmap controller;
        private readonly Icon applicationIcon;
        private readonly System.Windows.Forms.Timer animation;
        private readonly Stopwatch elapsed = Stopwatch.StartNew();
        private readonly Font heading = new Font("Segoe UI", 20, FontStyle.Bold);
        private readonly Font details = new Font("Segoe UI", 10);
        private volatile Step step = new Step(1, "Preparando o EmulaGames");
        private readonly string progressFile;
        private volatile bool followsApplication;
        private bool canClose;

        public StartupWindow(string progressFile)
        {
            this.progressFile = progressFile;
            Text = "EmulaGames — Carregando";
            ClientSize = new Size(510, 300);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            ControlBox = false;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(17, 19, 28);
            using (Stream image = OpenResource("EmulaGames.Controller"))
            using (var original = new Bitmap(image)) controller = new Bitmap(original);
            using (Stream icon = OpenResource("EmulaGames.Icon"))
            using (var original = new Icon(icon)) applicationIcon = (Icon)original.Clone();
            Icon = applicationIcon;
            animation = new System.Windows.Forms.Timer { Interval = 40 };
            animation.Tick += delegate {
                ReadDesktopProgress();
                Invalidate();
            };
            animation.Start();
        }

        public void Report(int percent, string label)
        {
            // The last steps wait for the application, which tells its own progress.
            followsApplication = label == "Abrindo o EmulaGames";
            step = new Step(percent, label);
        }

        // The application had its own window until now.
        public void ShowAgain()
        {
            BeginInvoke((Action)delegate {
                step = new Step(1, "Instalando o EmulaGames");
                Text = "EmulaGames — Instalando";
                animation.Start();
                Show();
                Activate();
            });
        }

        public void Complete()
        {
            animation.Stop();
            canClose = true;
            Close();
        }

        private void ReadDesktopProgress()
        {
            if (!followsApplication || !File.Exists(progressFile)) return;
            try
            {
                string[] lines = File.ReadAllLines(progressFile, Encoding.UTF8);
                int percent;
                if (lines.Length < 2 || !Int32.TryParse(lines[0], out percent) ||
                    percent < step.Percent || percent > 100) return;
                step = new Step(percent, lines[1]);
                if (percent == 100)
                {
                    animation.Stop();
                    Hide();
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!canClose && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
            base.OnFormClosing(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics canvas = e.Graphics;
            canvas.SmoothingMode = SmoothingMode.AntiAlias;
            canvas.ScaleTransform(ClientSize.Width / 510f, ClientSize.Height / 300f);
            var transform = canvas.Save();
            canvas.TranslateTransform(255, 86);
            canvas.RotateTransform(SystemInformation.IsMenuAnimationEnabled ? elapsed.ElapsedMilliseconds % 2500 * 0.144f : 0);
            canvas.DrawImage(controller, -35, -35, 70, 70);
            canvas.Restore(transform);

            Step current = step;
            using (var centered = new StringFormat { Alignment = StringAlignment.Center })
            using (var bright = new SolidBrush(Color.FromArgb(244, 239, 255)))
            using (var muted = new SolidBrush(Color.FromArgb(177, 176, 199)))
            using (var track = new SolidBrush(Color.FromArgb(48, 45, 66)))
            using (var progress = new SolidBrush(Color.FromArgb(189, 164, 255)))
            {
                canvas.DrawString("EmulaGames", heading, bright, new PointF(255, 144), centered);
                canvas.DrawString(current.Label, details, muted, new PointF(255, 190), centered);
                canvas.FillRectangle(track, 95, 225, 320, 8);
                canvas.FillRectangle(progress, 95, 225, 320 * current.Percent / 100f, 8);
                canvas.DrawString(current.Percent + "%", details, muted, new PointF(255, 244), centered);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                animation.Dispose();
                controller.Dispose();
                applicationIcon.Dispose();
                heading.Dispose();
                details.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    [STAThread]
    private static int Main(string[] arguments)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string action = arguments.Length > 0 ? arguments[0] : "";
        bool quiet = Array.IndexOf(arguments, "--quiet") > 0;
        int process = 0;
        if (arguments.Length > 1) Int32.TryParse(arguments[1], out process);
        try
        {
            if (action == "--uninstall") return Installer.AskUninstall(quiet);
            if (action == "--remove") return Installer.Remove(process, quiet);
            // Without a new start, the user has already closed the application and does not need to see the change.
            if (action == "--update" && arguments.Length == 2) return UpdateSilently(process);
        }
        catch (Exception error)
        {
            if (action != "--update") MessageBox.Show(error.Message, "EmulaGames", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
        if (action == "--update") return Show((progress, splash) => Update(process, progress, splash));
        if (Path.GetFileName(Executable).IndexOf("setup", StringComparison.OrdinalIgnoreCase) >= 0) return Show(InstallAndOpen);
        if (OpenInstalled()) return 0;
        return Show(Start);
    }

    // Who opens this file after an installation goes to the installed version, unless it is older.
    private static bool OpenInstalled()
    {
        if (!String.IsNullOrEmpty(Environment.GetEnvironmentVariable("ARCADE_DATA_DIR"))) return false;
        try
        {
            Version installed = Installer.InstalledVersion();
            if (installed == null || installed < OwnVersion) return false;
            using (Installer.Open(null)) return true;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    private static Version OwnVersion
    {
        get
        {
            Version version = Package.GetName().Version;
            return new Version(version.Major, version.Minor, version.Build);
        }
    }

    public static void WaitForExit(int id)
    {
        try { using (Process process = Process.GetProcessById(id)) process.WaitForExit(30000); }
        catch (ArgumentException) { /* It has already exited. */ }
        catch (InvalidOperationException) { }
    }

    private static int InstallAndOpen(string progressFile, StartupWindow splash)
    {
        Version installed = Installer.InstalledVersion();
        if (installed != null && installed > OwnVersion && MessageBox.Show("A versão " + installed + ", mais nova, já está instalada.\n\nDeseja trocá-la pela " + OwnVersion + "?",
            "EmulaGames", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return 1;
        return InstallAndOpen(progressFile, splash, Installer.AskToClose);
    }

    private static int InstallAndOpen(string progressFile, StartupWindow splash, Func<bool> tryAgain)
    {
        Installer.Install(splash.Report, tryAgain);
        splash.Report(96, "Abrindo o EmulaGames");
        using (Process app = Installer.Open(progressFile))
        {
            if (Opened(app, progressFile))
            {
                Installer.Confirm();
                return 0;
            }
            Installer.ReturnToPrevious(OwnVersion);
            throw new InvalidOperationException("A versão " + OwnVersion + " não abriu neste computador.");
        }
    }

    // The application writes 100 when its window is ready. Who closes it before that does not mean a failure.
    private static bool Opened(Process app, string progressFile)
    {
        var limit = Stopwatch.StartNew();
        while (limit.Elapsed < TimeSpan.FromMinutes(4))
        {
            if (app.WaitForExit(200)) return app.ExitCode == 0;
            try { if (File.Exists(progressFile) && File.ReadAllText(progressFile).StartsWith("100", StringComparison.Ordinal)) return true; }
            catch (IOException) { }
        }
        app.Kill();
        app.WaitForExit(10000);
        return false;
    }

    private static int UpdateSilently(int process)
    {
        WaitForExit(process);
        Installer.Install(delegate { }, null);
        Installer.Confirm();
        return 0;
    }

    private static int Update(int process, string progressFile, StartupWindow splash)
    {
        splash.Text = "EmulaGames — Atualizando";
        splash.Report(1, "Fechando a versão anterior");
        WaitForExit(process);
        try { return InstallAndOpen(progressFile, splash, null); }
        catch (Exception error)
        {
            if (Installer.InstalledVersion() == null) throw;
            MessageBox.Show("Não foi possível instalar a atualização. A versão anterior será aberta novamente.\n\n" + error.Message,
                "EmulaGames", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            using (Installer.Open(null)) return 1;
        }
    }

    private static int Show(Func<string, StartupWindow, int> work)
    {
        string temp = Path.GetFullPath(Path.GetTempPath());
        string directory = Path.Combine(temp, "EmulaGames-" + Guid.NewGuid().ToString("N"));
        string progress = Path.Combine(directory, "startup.txt");
        int result = 1;
        using (var splash = new StartupWindow(progress))
        {
            Directory.CreateDirectory(directory);
            splash.Shown += async delegate {
                try
                {
                    result = await Task.Run(() => work(progress, splash));
                }
                catch (Exception error)
                {
                    MessageBox.Show(error.Message, "EmulaGames", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally { splash.Complete(); }
            };
            try
            {
                // Use a thread context so hiding the splash does not stop the message loop.
                using (var context = new ApplicationContext(splash)) Application.Run(context);
            }
            finally { Clean(directory, temp); }
        }
        return result;
    }

    private static Stream OpenResource(string name)
    {
        Stream stream = Package.GetManifestResourceStream(name);
        if (stream == null) throw new InvalidOperationException("O pacote do EmulaGames está indisponível.");
        return stream;
    }

    public static void Extract(string folder, Action<int, string> report, int start, int end)
    {
        string prefix = folder + Path.DirectorySeparatorChar;
        using (var zip = new ZipArchive(OpenResource("EmulaGames.Runtime")))
        {
            long total = 0;
            foreach (ZipArchiveEntry entry in zip.Entries) total += entry.Length;
            long done = 0;
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                string target = Path.GetFullPath(Path.Combine(folder, entry.FullName));
                if (!target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("O pacote contém um caminho inválido.");
                if (String.IsNullOrEmpty(entry.Name))
                {
                    Directory.CreateDirectory(target);
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                using (Stream source = entry.Open())
                using (FileStream output = File.Create(target))
                    CopyProgress(source, output, entry.Length, done, total, start, end,
                        "Extraindo o EmulaGames", report);
                done += entry.Length;
            }
        }
    }

    private static int Start(string progressFile, StartupWindow splash)
    {
        Task.Run((Action)RemoveReplaced);
        string directory = Path.GetDirectoryName(progressFile), runtime = Path.Combine(directory, "app");
        Extract(runtime, splash.Report, 2, 49);
        var start = new ProcessStartInfo(Path.Combine(runtime, "EmulaGames.exe"))
        {
            WorkingDirectory = runtime,
            UseShellExecute = false
        };
        string updateRequest = Path.Combine(directory, "update.txt");
        start.EnvironmentVariables["EMULAGAMES_STARTUP_PROGRESS"] = progressFile;
        start.EnvironmentVariables["EMULAGAMES_UPDATE_REQUEST"] = updateRequest;
        // The bundled emulators stay in this file until the application needs them.
        start.EnvironmentVariables["EMULAGAMES_PACKAGE"] = Executable;
        splash.Report(49, "Abrindo o EmulaGames");
        using (Process app = Process.Start(start))
        {
            app.WaitForExit();
            if (File.Exists(updateRequest + ".install"))
            {
                File.Delete(progressFile);
                splash.ShowAgain();
                return InstallAndOpen(progressFile, splash);
            }
            ApplyUpdate(updateRequest);
            return app.ExitCode;
        }
    }

    // The application only asks for the update. The swap happens here, after it has exited.
    private static void ApplyUpdate(string requestFile)
    {
        bool restart = false;
        try
        {
            if (!File.Exists(requestFile)) return;
            string[] request = File.ReadAllLines(requestFile, Encoding.UTF8);
            if (request.Length != 3) return;
            restart = request[2] == "restart";
            File.Copy(request[0], Incoming, true);
            // Check the copy that will be used, since the download may have changed after the first check.
            if (!String.Equals(Hash(Incoming), request[1], StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("O arquivo da atualização não passou na verificação de integridade.");
            File.Delete(Replaced);
            // Windows allows a running executable to be renamed, but not overwritten.
            File.Move(Executable, Replaced);
            try { File.Move(Incoming, Executable); }
            catch
            {
                File.Move(Replaced, Executable);
                throw;
            }
        }
        catch (Exception error)
        {
            try { File.Delete(Incoming); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (restart) MessageBox.Show("Não foi possível instalar a atualização. A versão atual será aberta novamente.\n\n" +
                error.Message, "EmulaGames", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        if (restart) using (Process.Start(new ProcessStartInfo(Executable) { UseShellExecute = false })) { }
    }

    private static string Hash(string file)
    {
        using (SHA256 algorithm = SHA256.Create())
        using (FileStream input = File.OpenRead(file))
            return BitConverter.ToString(algorithm.ComputeHash(input)).Replace("-", "");
    }

    private static void RemoveReplaced()
    {
        // The previous launcher may still be closing when the new version starts.
        for (int attempt = 0; attempt < 20 && File.Exists(Replaced); attempt++)
        {
            try { File.Delete(Replaced); }
            catch (IOException) { Thread.Sleep(500); }
            catch (UnauthorizedAccessException) { Thread.Sleep(500); }
        }
    }

    private static void CopyProgress(Stream source, Stream target, long size, long done, long total,
        int start, int end, string label, Action<int, string> report)
    {
        byte[] buffer = new byte[128 * 1024];
        long copied = 0;
        int last = -1;
        int count;
        while ((count = source.Read(buffer, 0, buffer.Length)) != 0)
        {
            target.Write(buffer, 0, count);
            copied += count;
            int percent = start + (int)((done + copied) * (end - start) / Math.Max(1, total));
            if (percent != last)
            {
                report(percent, label);
                last = percent;
            }
        }
        if (copied != size) throw new InvalidDataException("Não foi possível extrair todos os arquivos.");
    }

    private static void Clean(string directory, string temp)
    {
        var parent = Directory.GetParent(directory);
        if (parent == null ||
            !String.Equals(parent.FullName.TrimEnd('\\'), temp.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(directory).StartsWith("EmulaGames-", StringComparison.Ordinal) ||
            !Directory.Exists(directory) ||
            (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) return;

        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                Directory.Delete(directory, true);
                return;
            }
            catch (IOException) { Thread.Sleep(250); }
            catch (UnauthorizedAccessException) { Thread.Sleep(250); }
        }
    }
}
