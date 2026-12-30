using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace EmulaGames.Infrastructure.Consoles;

// An emulator that comes inside the portable executable. Each version is extracted only once, to a folder without user data.
internal sealed class BundledEmulator(string name, string version, Func<Stream> open)
{
    public string Version { get; } = version;

    public static BundledEmulator? Find(string? package, string name)
    {
        if (package is null) return null;
        try
        {
            // This context reads the resources without running the launcher or loading them all into memory.
            var assembly = Assembly.ReflectionOnlyLoadFrom(package);
            foreach (var resource in assembly.GetManifestResourceNames())
            {
                var match = Regex.Match(resource, "^" + Regex.Escape(name) + @"-([0-9a-f.-]+)\.pack\z");
                if (match.Success) return new(name, match.Groups[1].Value, () => assembly.GetManifestResourceStream(resource));
            }
        }
        catch (Exception error) when (error is BadImageFormatException || Files.IsAccessError(error)) { /* External emulators still work. */ }
        return null;
    }

    private static string Root(string data) => Path.Combine(data, "emulators");

    private string Folder(string data) => Path.Combine(Root(data), name + "-" + Version);

    public bool IsInstalled(string data, string executable) => File.Exists(Path.Combine(Folder(data), executable));

    // Returns the full path of the executable.
    public string Install(string data, string executable)
    {
        var folder = Folder(data);
        if (IsInstalled(data, executable))
        {
            // An earlier version of EmulaGames left the files with their whole size.
            if (IsLarge(Path.Combine(folder, executable))) Shrink(folder, executable);
            return Path.Combine(folder, executable);
        }

        var temporary = folder + ".tmp";
        foreach (var incomplete in new[] { temporary, folder })
            if (Directory.Exists(incomplete)) Directory.Delete(incomplete, true);
        using (var archive = new ZipArchive(new MemoryStream(Unpack(open))))
        {
            if (archive.GetEntry(executable) is null) throw new InvalidDataException("O emulador integrado está incompleto.");
            Extract(archive, temporary);
        }
        Shrink(temporary, executable);
        Publish(temporary, folder);

        foreach (var entry in Files.Listing(Root(data)).Where(entry => entry.IsDirectory && entry.Path != folder
            && entry.Name.StartsWith(name + "-", StringComparison.OrdinalIgnoreCase)))
        {
            try { Directory.Delete(entry.Path, true); }
            catch (Exception error) when (Files.IsAccessError(error)) { /* The next version tries again. */ }
        }
        return Path.Combine(folder, executable);
    }

    private static void Publish(string temporary, string folder)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Move(temporary, folder);
                return;
            }
            // An antivirus may still be reading the new files.
            catch (Exception error) when (attempt < 20 && error is IOException or UnauthorizedAccessException) { Thread.Sleep(250); }
        }
    }

    private static byte[] Unpack(Func<Stream> open)
    {
        using var source = open();
        using var copy = new MemoryStream();
        source.CopyTo(copy);
        try { return Lzma.Decompress(copy.ToArray()); }
        catch (InvalidDataException error) { throw new InvalidDataException("Não foi possível extrair o emulador integrado.", error); }
    }

    private static void Extract(ZipArchive archive, string folder)
    {
        var root = Path.GetFullPath(folder) + "\\";
        foreach (var entry in archive.Entries)
        {
            var file = Path.GetFullPath(Path.Combine(root, entry.FullName));
            if (!file.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("O emulador integrado está incompleto.");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var data = new byte[entry.Length];
            using (var stream = entry.Open())
                for (int read = 0, count; read < data.Length; read += count)
                    if ((count = stream.Read(data, read, data.Length - read)) == 0) throw new InvalidDataException("O emulador integrado está incompleto.");
            if (Paths.Extension(file) is "exe" or "dll") RelativeCalls(data);
            File.WriteAllBytes(file, data);
        }
    }

    // The package has the address of each function called, which compresses better than the distance that the processor uses.
    private static void RelativeCalls(byte[] data)
    {
        for (var index = 0; index + 5 <= data.Length; index++)
        {
            if ((data[index] & 0xFE) != 0xE8) continue;
            index += 4;
            if (data[index] is not (0 or 0xFF)) continue;
            var value = (data[index - 3] | data[index - 2] << 8 | data[index - 1] << 16 | data[index] << 24) - index - 1 << 7 >> 7;
            data[index - 3] = (byte)value;
            data[index - 2] = (byte)(value >> 8);
            data[index - 1] = (byte)(value >> 16);
            data[index] = (byte)(value >> 24);
        }
    }

    // Windows keeps the files compressed and opens them normally, with about a third of the size. Other disks keep them as they are.
    private static void Shrink(string folder, string executable)
    {
        const int worthwhile = 64 * 1024;
        try
        {
            if (!Compress(Path.Combine(folder, executable))) return;
            Parallel.ForEach(new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).Where(file => file.Length >= worthwhile),
                new ParallelOptions { MaxDegreeOfParallelism = 4 }, file => Compress(file.FullName));
        }
        catch (Exception error) when (error is AggregateException or DllNotFoundException or EntryPointNotFoundException || Files.IsAccessError(error)) { /* Only the space is lost. */ }
    }

    private static bool Compress(string file)
    {
        const int fileProvider = 2, lzx = 1;
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
            var options = new CompressionOptions { Algorithm = lzx };
            return WofSetFileDataLocation(stream.SafeFileHandle, fileProvider, ref options, Marshal.SizeOf<CompressionOptions>()) == 0;
        }
        catch (Exception error) when (Files.IsAccessError(error)) { return false; }
    }

    // Tells whether the file still occupies its whole size.
    private static bool IsLarge(string file) => GetCompressedFileSize(file, out _) is var size && size != uint.MaxValue && size >= new FileInfo(file).Length;

    [StructLayout(LayoutKind.Sequential)]
    private struct CompressionOptions
    {
        public int Algorithm, Flags;
    }

    [DllImport("wofutil.dll")]
    private static extern int WofSetFileDataLocation(SafeFileHandle file, int provider, ref CompressionOptions options, int size);

    [DllImport("kernel32.dll", EntryPoint = "GetCompressedFileSizeW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetCompressedFileSize(string file, out uint high);
}
