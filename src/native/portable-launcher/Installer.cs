using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// The same file that runs without installation also installs, updates and removes EmulaGames for the current user, without an administrator.
//   EmulaGames\EmulaGames-Setup.exe  a copy of this file, with the emulators and the removal
//   EmulaGames\app                   the program that the shortcuts open
internal static class Installer
{
    private const string Name = "EmulaGames", SetupFile = "EmulaGames-Setup.exe", UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\";
    private const string Description = "Jogos de PC, PlayStation 2, PlayStation 3 e Super Nintendo";

    // The tests install in another place, without changing the shortcuts and the programs of the user.
    private static readonly string TestFolder = Environment.GetEnvironmentVariable("EMULAGAMES_INSTALL_TEST");

    private static readonly string Folder = TestFolder != null ? Path.Combine(TestFolder, "Programs", Name)
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Name);
    private static readonly string RegistryName = Name + (TestFolder != null ? "-teste" : "");
    private static readonly string Current = Path.Combine(Folder, "app"), Next = Current + ".new", Previous = Current + ".old";
    private static readonly string Setup = Path.Combine(Folder, SetupFile), PreviousSetup = Setup + ".old";
    private static readonly string FailedVersion = Path.Combine(Folder, "falha.txt");

    public static readonly string Program = Path.Combine(Current, "EmulaGames.exe");

    private static string Shortcut(Environment.SpecialFolder folder)
    {
        return Path.Combine(TestFolder != null ? Path.Combine(TestFolder, folder.ToString()) : Environment.GetFolderPath(folder), Name + ".lnk");
    }

    private static string DesktopShortcut { get { return Shortcut(Environment.SpecialFolder.DesktopDirectory); } }
    private static string MenuShortcut { get { return Shortcut(Environment.SpecialFolder.Programs); } }

    // Without an installation, there is no version.
    public static Version InstalledVersion()
    {
        Version version;
        return File.Exists(Setup) && File.Exists(Program) && Version.TryParse(FileVersionInfo.GetVersionInfo(Program).ProductVersion, out version) ? version : null;
    }

    public static Process Open(string progressFile)
    {
        var start = new ProcessStartInfo(Program) { WorkingDirectory = Current, UseShellExecute = false };
        // These belong to the run without installation.
        foreach (string variable in new[] { "EMULAGAMES_UPDATE_REQUEST", "EMULAGAMES_PACKAGE", "EMULAGAMES_STARTUP_PROGRESS" })
            start.EnvironmentVariables.Remove(variable);
        if (progressFile != null) start.EnvironmentVariables["EMULAGAMES_STARTUP_PROGRESS"] = progressFile;
        return Process.Start(start);
    }

    // The files are ready and checked before the current version leaves its place.
    public static void Install(Action<int, string> report, Func<bool> tryAgain)
    {
        bool first = InstalledVersion() == null;
        Directory.CreateDirectory(Folder);
        DeleteFolder(Next);
        PortableLauncher.Extract(Next, report, 2, 70);
        report(72, "Verificando os arquivos");
        Check();
        bool replaceSetup = !Same(PortableLauncher.Executable, Setup);
        if (replaceSetup) File.Copy(PortableLauncher.Executable, Setup + ".new", true);

        report(88, first ? "Instalando" : "Trocando a versão");
        DeleteFolder(Previous);
        File.Delete(PreviousSetup);
        // An open program keeps its folder in place.
        while (Directory.Exists(Current) && !Move(Current, Previous))
        {
            if (tryAgain != null && tryAgain()) continue;
            DeleteFolder(Next);
            File.Delete(Setup + ".new");
            throw new OperationCanceledException("O EmulaGames está aberto. Feche-o e tente novamente.");
        }
        try
        {
            if (!Move(Next, Current)) throw new IOException("O Windows não permitiu gravar em " + Folder + ".");
            if (replaceSetup)
            {
                if (File.Exists(Setup)) File.Move(Setup, PreviousSetup);
                File.Move(Setup + ".new", Setup);
            }
        }
        catch
        {
            Restore();
            throw;
        }
        report(94, "Criando os atalhos");
        // Who deleted a shortcut does not want it back in the next version.
        if (first || File.Exists(DesktopShortcut)) CreateShortcut(DesktopShortcut);
        if (first || File.Exists(MenuShortcut)) CreateShortcut(MenuShortcut);
        Register();
    }

    // Removes what only served to return to the previous version.
    public static void Confirm()
    {
        DeleteFolder(Previous);
        TryDelete(PreviousSetup);
        TryDelete(FailedVersion);
    }

    // Returns whether there was a previous version.
    public static bool Restore()
    {
        if (!Directory.Exists(Previous)) return false;
        DeleteFolder(Current);
        if (!Move(Previous, Current)) return false;
        if (File.Exists(PreviousSetup))
        {
            TryDelete(Setup);
            File.Move(PreviousSetup, Setup);
        }
        return true;
    }

    // The application does not look for this version by itself again.
    public static void ReturnToPrevious(Version failed)
    {
        if (!Restore()) return;
        File.WriteAllText(FailedVersion, failed.ToString(3));
        Register();
    }

    private static void Check()
    {
        var start = new ProcessStartInfo(Path.Combine(Next, "EmulaGames.exe"), "--check") { WorkingDirectory = Next, UseShellExecute = false };
        using (Process check = Process.Start(start))
        {
            if (!check.WaitForExit(60000))
            {
                check.Kill();
                check.WaitForExit();
            }
            if (check.ExitCode != 0) throw new InvalidDataException("Os arquivos do EmulaGames não abriram neste computador.");
        }
    }

    private static void Register()
    {
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKey + RegistryName))
        {
            Version version = InstalledVersion();
            key.SetValue("DisplayName", Name);
            key.SetValue("DisplayVersion", version == null ? "" : version.ToString());
            key.SetValue("Publisher", Name);
            key.SetValue("DisplayIcon", Program);
            key.SetValue("InstallLocation", Folder);
            key.SetValue("UninstallString", "\"" + Setup + "\" --uninstall");
            key.SetValue("QuietUninstallString", "\"" + Setup + "\" --uninstall --quiet");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            long size = new DirectoryInfo(Folder).GetFiles("*", SearchOption.AllDirectories).Sum(file => file.Length);
            key.SetValue("EstimatedSize", (int)(size / 1024), RegistryValueKind.DWord);
        }
    }

    // A program cannot delete its own file, so a copy outside the folder continues the removal.
    public static int AskUninstall(bool quiet)
    {
        if (!quiet && MessageBox.Show("Deseja remover o EmulaGames deste computador?\n\nSeus jogos, saves, estados salvos e configurações continuam guardados para uma nova instalação.",
            Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return 1;
        string temporary = Path.Combine(Path.GetTempPath(), "EmulaGames-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporary);
        string copy = Path.Combine(temporary, SetupFile);
        File.Copy(PortableLauncher.Executable, copy);
        using (Process.Start(new ProcessStartInfo(copy, "--remove " + Process.GetCurrentProcess().Id + (quiet ? " --quiet" : "")) { UseShellExecute = false, WorkingDirectory = temporary })) { }
        return 0;
    }

    public static int Remove(int previousProcess, bool quiet)
    {
        PortableLauncher.WaitForExit(previousProcess);
        int result = 0;
        while (Directory.Exists(Current) && !Move(Current, Previous))
        {
            if (!quiet && AskToClose()) continue;
            result = 1;
            break;
        }
        if (result == 0)
        {
            DeleteFolder(Folder);
            // The emulators return with a new installation. The rest of this folder belongs to the user.
            DeleteFolder(Path.Combine(ProfileFolder(), "emulators"));
            TryDelete(DesktopShortcut);
            TryDelete(MenuShortcut);
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey + RegistryName, false);
            if (!quiet) MessageBox.Show("O EmulaGames foi removido deste computador.", Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        DeleteOwnFolder();
        return result;
    }

    private static void DeleteOwnFolder()
    {
        string folder = Path.GetDirectoryName(PortableLauncher.Executable);
        if (!Path.GetFileName(folder).StartsWith("EmulaGames-", StringComparison.Ordinal)) return;
        // The wait gives this program time to exit.
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /c \"ping -n 4 127.0.0.1 >nul & rmdir /s /q \"" + folder + "\"\"") {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath()
        };
        using (Process.Start(start)) { }
    }

    public static bool AskToClose()
    {
        return MessageBox.Show("Feche o EmulaGames para continuar.", Name, MessageBoxButtons.RetryCancel, MessageBoxIcon.Information) == DialogResult.Retry;
    }

    // The same choice that the application makes.
    private static string ProfileFolder()
    {
        string chosen = Environment.GetEnvironmentVariable("ARCADE_DATA_DIR");
        if (!String.IsNullOrEmpty(chosen)) return chosen;
        if (TestFolder != null) return Path.Combine(TestFolder, "Perfil");
        string data = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), legacy = Path.Combine(data, "Estação Play");
        return Directory.Exists(legacy) ? legacy : Path.Combine(data, Name);
    }

    private static bool Same(string left, string right)
    {
        return String.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
    }

    // An antivirus or a program that is still closing may keep the folder for a moment.
    private static bool Move(string source, string target)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                Directory.Move(source, target);
                return true;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (attempt == 20) return false;
            Thread.Sleep(250);
        }
    }

    private static void DeleteFolder(string folder)
    {
        for (int attempt = 0; attempt < 8 && Directory.Exists(folder); attempt++)
        {
            try
            {
                Directory.Delete(folder, true);
                return;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            Thread.Sleep(250);
        }
    }

    private static void TryDelete(string file)
    {
        try { File.Delete(file); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static void CreateShortcut(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        var link = (IShellLink)new ShellLink();
        link.SetPath(Program);
        link.SetWorkingDirectory(Current);
        link.SetDescription(Description);
        link.SetIconLocation(Program, 0);
        ((IPersistFile)link).Save(file, true);
        Marshal.FinalReleaseComObject(link);
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink { }

    // The methods stay in the order that Windows expects, even the ones that nothing here uses.
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLink
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int length, IntPtr data, uint flags);
        void GetIDList(out IntPtr list);
        void SetIDList(IntPtr list);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int length);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder folder, int length);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int length);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
        void GetHotkey(out short hotkey);
        void SetHotkey(short hotkey);
        void GetShowCmd(out int command);
        void SetShowCmd(int command);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int length, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr window, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("0000010b-0000-0000-C000-000000000046")]
    private interface IPersistFile
    {
        void GetClassID(out Guid id);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string file, uint mode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string file, [MarshalAs(UnmanagedType.Bool)] bool remember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string file);
        void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string file);
    }
}
