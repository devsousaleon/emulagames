using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace EmulaGames.Infrastructure;

internal sealed record Entry(string Name, string Path, bool IsFile, bool IsDirectory);

internal static class Files
{
    public static readonly Encoding Utf8 = new UTF8Encoding(false);
    public static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

    // Links are neither files nor directories here, so a scan never follows one out of the chosen folders or into a loop.
    public static IReadOnlyList<Entry> Read(string directory) =>
        [.. new DirectoryInfo(directory).EnumerateFileSystemInfos().Select(item =>
        {
            var link = item.Attributes.HasFlag(FileAttributes.ReparsePoint);
            var folder = item.Attributes.HasFlag(FileAttributes.Directory);
            return new Entry(item.Name, item.FullName, !link && !folder, !link && folder);
        })];

    public static IReadOnlyList<Entry> Listing(string directory)
    {
        try { return Read(directory); }
        catch (Exception error) when (IsAccessError(error)) { return []; }
    }

    public static bool IsAccessError(Exception error) =>
        error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException;

    public static string? ReadOptional(string file, Encoding encoding)
    {
        try
        {
            using var reader = new StreamReader(file, encoding, encoding is UTF8Encoding);
            return reader.ReadToEnd();
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    public static void WriteAtomic(string file, string contents, Encoding? encoding = null)
    {
        var temporary = file + ".emulagames.tmp";
        File.WriteAllText(temporary, contents, encoding ?? Utf8);
        Replace(temporary, file);
    }

    public static void Replace(string source, string destination)
    {
        const uint replaceExisting = 1;
        if (!MoveFileEx(source, destination, replaceExisting)) throw LastError(destination);
    }

    // Copies only when the destination does not exist yet.
    public static void CopyNew(string source, string destination)
    {
        if (!File.Exists(destination)) File.Copy(source, destination, false);
    }

    public static void CopyNewer(string source, string destination)
    {
        var current = new FileInfo(source);
        var previous = new FileInfo(destination);
        if (previous.Exists && previous.Length == current.Length &&
            Math.Abs((previous.LastWriteTimeUtc - current.LastWriteTimeUtc).TotalMilliseconds) < 10) return;
        File.Copy(source, destination, true);
        File.SetLastWriteTimeUtc(destination, current.LastWriteTimeUtc);
    }

    public static void SyncFolder(string source, string destination)
    {
        if (!Directory.Exists(source)) return;
        foreach (var entry in Read(source))
        {
            Directory.CreateDirectory(destination);
            var target = Path.Combine(destination, entry.Name);
            if (entry.IsDirectory) SyncFolder(entry.Path, target);
            if (entry.IsFile) CopyNewer(entry.Path, target);
        }
    }

    public static string RealPath(string path)
    {
        const uint backupSemantics = 0x02000000;
        using var handle = CreateFile(path, 0, FileShare.ReadWrite | FileShare.Delete, IntPtr.Zero, FileMode.Open, backupSemantics, IntPtr.Zero);
        if (handle.IsInvalid) throw LastError(path);
        var buffer = new StringBuilder(32768);
        var length = GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Capacity, 0);
        if (length == 0 || length >= buffer.Capacity) throw LastError(path);
        return buffer.ToString();
    }

    private static IOException LastError(string path)
    {
        var error = new Win32Exception(Marshal.GetLastWin32Error());
        return new IOException(error.Message + " (" + path + ")", error);
    }

    [DllImport("kernel32.dll", EntryPoint = "MoveFileExW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool MoveFileEx(string source, string destination, uint flags);

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, FileShare share, IntPtr security, FileMode mode, uint flags, IntPtr template);

    [DllImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandle(SafeFileHandle handle, StringBuilder path, uint length, uint flags);
}
