using System.Text.RegularExpressions;

namespace EmulaGames.Domain;

internal sealed record UpdateStatus(string Phase, string? Version = null, int? Percent = null, string? Detail = null);

internal sealed record Release(string Version, string Url, long Size, string Sha256);

internal static class Versions
{
    private static int[]? Parse(string value)
    {
        var match = Regex.Match(value, @"^v?([0-9]{1,6})\.([0-9]{1,6})\.([0-9]{1,6})\z");
        return match.Success ? [.. Enumerable.Range(1, 3).Select(index => int.Parse(match.Groups[index].Value))] : null;
    }

    public static string? Normalize(string value) => Parse(value) is { } parts ? string.Join(".", parts) : null;

    public static bool IsNewer(string candidate, string current)
    {
        if (Parse(candidate) is not { } left || Parse(current) is not { } right) return false;
        var index = Enumerable.Range(0, 3).FirstOrDefault(position => left[position] != right[position]);
        return left[index] > right[index];
    }
}
