using System.Security.Cryptography;
using System.Text;

namespace EmulaGames.Infrastructure;

internal static class Paths
{
    public static bool IsAbsolute(string path) =>
        path.Length > 0 && (path[0] is '\\' or '/' || (path.Length > 2 && path[1] == ':' && path[2] is '\\' or '/'));

    public static string Resolve(string path)
    {
        try
        {
            var full = Path.GetFullPath(path.Length == 0 ? "." : path);
            return full.Length > Path.GetPathRoot(full).Length ? full.TrimEnd('\\') : full;
        }
        catch (Exception error) when (Files.IsAccessError(error)) { return path; }
    }

    public static string Directory(string path) =>
        path.Length == 0 ? "." : Path.GetDirectoryName(path) is { Length: > 0 } directory ? directory : Path.GetPathRoot(path) is { Length: > 0 } root ? root : ".";

    // A name such as ".iso" has no extension.
    public static string Extension(string path)
    {
        var name = Path.GetFileName(path);
        var dot = name.LastIndexOf('.');
        return dot > 0 ? name.Substring(dot + 1).ToLowerInvariant() : "";
    }

    public static string Stem(string path)
    {
        var name = Path.GetFileName(path);
        var dot = name.LastIndexOf('.');
        return dot > 0 ? name.Substring(0, dot) : name;
    }

    // Favorites and play time are stored under these identifiers, so the calculation must never change.
    public static string GameId(string platform, string path)
    {
        using var algorithm = SHA256.Create();
        var hash = algorithm.ComputeHash(Encoding.UTF8.GetBytes(platform + ":" + path.Replace("İ", "i̇").ToLowerInvariant()));
        return string.Concat(hash.Take(12).Select(value => value.ToString("x2")));
    }
}
