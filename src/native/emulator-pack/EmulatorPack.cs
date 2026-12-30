using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;

// Joins the files of an emulator in one LZMA package, which the application reverses to install it.
public static class EmulatorPack
{
    private static int Main(string[] args)
    {
        if (args.Length != 2) return 2;
        Create(args[0], args[1]);
        return 0;
    }

    public static void Create(string folder, string result)
    {
        folder = Path.GetFullPath(folder).TrimEnd('\\');
        string archive = result + ".zip", compressed = result + ".lzma";
        try
        {
            using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            {
                // Similar files stay together, without a compression of their own, so that LZMA finds what they repeat.
                foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
                    .OrderBy(item => Path.GetExtension(item).ToLowerInvariant(), StringComparer.Ordinal).ThenBy(item => item, StringComparer.Ordinal))
                {
                    byte[] data = File.ReadAllBytes(file);
                    if (IsProgram(file)) AbsoluteCalls(data);
                    var entry = zip.CreateEntry(file.Substring(folder.Length + 1).Replace('\\', '/'), CompressionLevel.NoCompression);
                    using (var stream = entry.Open()) stream.Write(data, 0, data.Length);
                }
            }

            string tar = Path.Combine(Environment.SystemDirectory, "tar.exe");
            var options = new ProcessStartInfo(tar, "--format=raw --lzma --options lzma:compression-level=9 -cf \"" + Path.GetFileName(compressed)
                + "\" \"" + Path.GetFileName(archive) + "\"") {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(result)),
            };
            using (var process = Process.Start(options))
            {
                process.WaitForExit();
                if (process.ExitCode != 0) throw new InvalidOperationException("O tar deste Windows não gera pacotes LZMA. Use o Windows 11 atualizado.");
            }

            byte[] package = File.ReadAllBytes(compressed);
            // tar does not know the size beforehand, and the application needs it to reserve the memory.
            BitConverter.GetBytes(new FileInfo(archive).Length).CopyTo(package, 5);
            File.WriteAllBytes(result, package);
        }
        finally
        {
            File.Delete(archive);
            File.Delete(compressed);
        }
    }

    private static bool IsProgram(string file)
    {
        string extension = Path.GetExtension(file).ToLowerInvariant();
        return extension == ".exe" || extension == ".dll";
    }

    // Calls to the same function become equal when they have its address instead of the distance to it. BundledEmulator does the opposite.
    private static void AbsoluteCalls(byte[] data)
    {
        for (int index = 0; index + 5 <= data.Length; index++)
        {
            if ((data[index] & 0xFE) != 0xE8) continue;
            if (data[index + 4] == 0 || data[index + 4] == 0xFF)
            {
                int value = BitConverter.ToInt32(data, index + 1) + index + 5;
                BitConverter.GetBytes(value << 7 >> 7).CopyTo(data, index + 1);
            }
            // Skipping it in both cases guarantees that no later change affects this decision.
            index += 4;
        }
    }
}
