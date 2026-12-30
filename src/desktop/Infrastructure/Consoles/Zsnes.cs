using System.Text.RegularExpressions;
using EmulaGames.Application;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

internal static class Zsnes
{
    private static string SetValue(string configuration, string name, string value)
    {
        var row = new Regex("^" + name + @"=[^\r\n]*", RegexOptions.Multiline);
        var text = name + "=" + value;
        return row.IsMatch(configuration) ? row.Replace(configuration, _ => text, 1) : configuration + "\r\n" + text + "\r\n";
    }

    private static string EncodePath(string path)
    {
        var value = Paths.Resolve(path).TrimEnd('\\') + "\\";
        if (Regex.IsMatch(value, "[^\x20-\xff]|\"") || value.Length >= 240)
            throw new InvalidOperationException("O ZSNES requer um caminho de ROM curto e compatível com Windows ANSI.");
        return "\"" + value.Replace("\\", "\\\\") + "\"";
    }

    public static Installation Prepare(string data, Settings settings)
    {
        var source = Paths.Directory(settings.SnesExecutable);
        var profile = Path.Combine(data, "zsnes");
        var executable = Path.Combine(profile, Path.GetFileName(settings.SnesExecutable));
        Directory.CreateDirectory(profile);
        File.Copy(settings.SnesExecutable, executable, true);
        foreach (var name in new[] { "zinput.cfg", "zmovie.cfg", "zfont.txt" })
            if (File.Exists(Path.Combine(source, name))) Files.CopyNew(Path.Combine(source, name), Path.Combine(profile, name));

        var config = Path.Combine(profile, "zsnesw.cfg");
        var stored = Files.ReadOptional(config, Files.Latin1);
        var current = stored;
        if (current is null)
        {
            current = SetValue(Files.ReadOptional(Path.Combine(source, "zsnesw.cfg"), Files.Latin1) ?? "", "cvidmode", "5");
            foreach (var field in new[] { "SRAMPath", "SnapPath", "SPCPath" }) current = SetValue(current, field, "\"\"");
        }
        var updated = SetValue(current, "ROMPath", EncodePath(settings.GameDirectories[Platforms.Snes].FirstOrDefault() ?? profile));
        if (stored != updated) Files.WriteAtomic(config, updated, Files.Latin1);
        return new(executable, profile);
    }
}
