using System.Text;
using System.Text.RegularExpressions;
using EmulaGames.Application;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

internal static class Ps2Bios
{
    private static readonly byte[] Marker = Encoding.ASCII.GetBytes("RESET\0");

    private static string Region(string code) => code switch
    {
        "A" => "América do Norte",
        "E" => "Europa",
        "J" => "Japão",
        "H" => "Ásia",
        "C" => "China",
        _ => code,
    };

    private static int FindMarker(byte[] data, int length, int start)
    {
        for (var index = start; index + Marker.Length <= length; index++)
        {
            var position = 0;
            while (position < Marker.Length && data[index + position] == Marker[position]) position++;
            if (position == Marker.Length) return index;
        }
        return -1;
    }

    private static Match? ReadVersion(byte[] data, int length)
    {
        const int limit = 0x80000;
        for (var table = FindMarker(data, length, 0); table >= 0 && table < limit; table = FindMarker(data, length, table + 1))
        {
            long offset = 0;
            var isTable = false;
            for (var entry = table; entry < table + 0x1000 && entry + 16 <= length; entry += 16)
            {
                var name = Files.Latin1.GetString(data, entry, 10).Split('\0')[0];
                if (!Regex.IsMatch(name, @"^[A-Z0-9_]+\z")) break;
                var size = BitConverter.ToUInt32(data, entry + 12);
                if (name == "ROMDIR" && offset == table) isTable = true;
                if (isTable && name == "ROMVER" && size >= 14 && offset + 14 <= length)
                {
                    var match = Regex.Match(Files.Latin1.GetString(data, (int)offset, 14), @"^([0-9]{2})([0-9]{2})([A-Z])[A-Z]([0-9]{8})\z");
                    return match.Success ? match : null;
                }
                if (size > limit) break;
                offset += (size + 15L) / 16 * 16;
            }
        }
        return null;
    }

    private static BiosOption? Read(Entry entry)
    {
        try
        {
            using var file = File.Open(entry.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (file.Length is < 0x200000 or > 0x800000) return null;
            var data = new byte[0x81000];
            var length = 0;
            for (int count; length < data.Length && (count = file.Read(data, length, data.Length - length)) > 0;) length += count;
            if (ReadVersion(data, length) is not { } version) return null;
            return new(entry.Name, Region(version.Groups[3].Value) + " · v" + int.Parse(version.Groups[1].Value) + "." + version.Groups[2].Value);
        }
        catch (Exception error) when (Files.IsAccessError(error)) { return null; }
    }

    public static IReadOnlyList<BiosOption> Discover(string directory) =>
        [.. Files.Listing(directory)
            .Where(entry => entry.IsFile && Regex.IsMatch(entry.Name, @"\.(bin|rom)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            .Select(Read).OfType<BiosOption>().OrderBy(option => option.File, NameOrder.Default)];
}
