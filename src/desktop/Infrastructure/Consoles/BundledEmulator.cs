using System.ComponentModel;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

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
        if (IsInstalled(data, executable)) return Path.Combine(folder, executable);

        var temporary = folder + ".tmp";
        foreach (var incomplete in new[] { temporary, folder })
            if (Directory.Exists(incomplete)) Directory.Delete(incomplete, true);
        using (var archive = new ZipArchive(new MemoryStream(Unpack(open))))
        {
            if (archive.GetEntry(executable) is null) throw new InvalidDataException("O emulador integrado está incompleto.");
            archive.ExtractToDirectory(temporary);
        }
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
        const uint lzms = 5;
        byte[] packed;
        using (var source = open())
        using (var copy = new MemoryStream())
        {
            source.CopyTo(copy);
            packed = copy.ToArray();
        }
        if (!CreateDecompressor(lzms, IntPtr.Zero, out var decompressor)) throw Damaged();
        try
        {
            // The first call only tells the original size.
            Decompress(decompressor, packed, new(packed.Length), null, IntPtr.Zero, out var size);
            if (size.ToInt64() is <= 0 or > 1L << 30) throw Damaged();
            var data = new byte[size.ToInt64()];
            return Decompress(decompressor, packed, new(packed.Length), data, size, out _) ? data : throw Damaged();
        }
        finally { CloseDecompressor(decompressor); }
    }

    private static InvalidDataException Damaged() =>
        new("Não foi possível extrair o emulador integrado.", new Win32Exception(Marshal.GetLastWin32Error()));

    [DllImport("cabinet.dll", SetLastError = true)]
    private static extern bool CreateDecompressor(uint algorithm, IntPtr allocation, out IntPtr decompressor);

    [DllImport("cabinet.dll", SetLastError = true)]
    private static extern bool Decompress(IntPtr decompressor, byte[] data, IntPtr size, byte[]? output, IntPtr outputSize, out IntPtr written);

    [DllImport("cabinet.dll")]
    private static extern bool CloseDecompressor(IntPtr decompressor);
}
