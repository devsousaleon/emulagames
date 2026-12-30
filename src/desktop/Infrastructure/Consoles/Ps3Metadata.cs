using System.Text;
using System.Text.RegularExpressions;

namespace EmulaGames.Infrastructure.Consoles;

internal sealed record Ps3Info(string? Title = null, string? Serial = null);

internal static class Ps3Metadata
{
    private const int Limit = 1024 * 1024, Block = 2048;

    public static (string Executable, Ps3Info Info)? FindBoot(string directory)
    {
        foreach (var root in new[] { Path.Combine(directory, "PS3_GAME"), directory })
        {
            var executable = Path.Combine(root, "USRDIR", "EBOOT.BIN");
            if (File.Exists(executable)) return (executable, ReadFolder(root));
        }
        return null;
    }

    private static Ps3Info ReadFolder(string directory)
    {
        try
        {
            var file = new FileInfo(Path.Combine(directory, "PARAM.SFO"));
            if (file.Length <= Limit) return ParseSfo(File.ReadAllBytes(file.FullName));
        }
        // A manually selected executable can still boot without catalog metadata.
        catch (Exception error) when (Files.IsAccessError(error)) { }
        return new();
    }

    internal static Ps3Info ParseSfo(byte[] data)
    {
        if (data.Length < 20 || BitConverter.ToUInt32(data, 0) != 0x46535000) return new();
        long keys = BitConverter.ToUInt32(data, 8), values = BitConverter.ToUInt32(data, 12);
        var length = Math.Min(BitConverter.ToUInt32(data, 16), (data.Length - 20) / 16);
        string? title = null, serial = null;
        for (var index = 0; index < length; index++)
        {
            var entry = 20 + index * 16;
            var key = keys + BitConverter.ToUInt16(data, entry);
            if (key >= data.Length) continue;
            var name = Files.Latin1.GetString(data, (int)key, (int)Math.Min(10, data.Length - key)).Split('\0')[0];
            if (name is not ("TITLE" or "TITLE_ID")) continue;
            var value = values + BitConverter.ToUInt32(data, entry + 12);
            long size = BitConverter.ToUInt32(data, entry + 4);
            if (value + size > data.Length) continue;
            var text = Encoding.UTF8.GetString(data, (int)value, (int)size).Split('\0')[0].Trim();
            if (name == "TITLE") title = text.Length > 0 ? text : null;
            else if (Regex.IsMatch(text, @"^[A-Z]{4}[0-9]{5}\z")) serial = text;
        }
        return new(title, serial);
    }

    private static byte[]? ReadAt(Stream file, long offset, long size)
    {
        if (size is < 1 or > Limit) return null;
        var buffer = new byte[size];
        file.Position = offset;
        for (int total = 0, count; total < buffer.Length; total += count)
            if ((count = file.Read(buffer, total, buffer.Length - total)) == 0) return null;
        return buffer;
    }

    private static byte[]? ReadExtent(Stream file, byte[] record, int start) =>
        ReadAt(file, (long)BitConverter.ToUInt32(record, start + 2) * Block, BitConverter.ToUInt32(record, start + 10));

    private static byte[]? FindEntry(byte[]? entries, string name)
    {
        for (var offset = 0; entries is not null && offset + 34 <= entries.Length;)
        {
            int length = entries[offset];
            if (length == 0)
            {
                offset += Block - offset % Block;
                continue;
            }
            if (length < 34 || offset + length > entries.Length) return null;
            var nameLength = Math.Min(entries[offset + 32], length - 33);
            if (Files.Latin1.GetString(entries, offset + 33, nameLength).Split(';')[0] == name)
                return [.. entries.Skip(offset).Take(length)];
            offset += length;
        }
        return null;
    }

    public static Ps3Info ReadIso(string path)
    {
        try
        {
            using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            for (var index = 16; index < 32; index++)
            {
                if (ReadAt(file, index * Block, Block) is not { } descriptor ||
                    Files.Latin1.GetString(descriptor, 1, 5) != "CD001" || descriptor[0] == 255) break;
                if (descriptor[0] != 1) continue;
                var folder = FindEntry(ReadExtent(file, descriptor, 156), "PS3_GAME");
                var sfo = folder is null ? null : FindEntry(ReadExtent(file, folder, 0), "PARAM.SFO");
                return sfo is not null && ReadExtent(file, sfo, 0) is { } data ? ParseSfo(data) : new();
            }
        }
        // RPCS3 can still open an image without readable metadata.
        catch (Exception error) when (Files.IsAccessError(error)) { }
        return new();
    }
}
