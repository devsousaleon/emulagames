using EmulaGames.Application;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

// ares runs from its own folder and receives through arguments where the profile is.
internal static class Ares
{
    // The initial preferences, which the user can change in ares: the same state keys as ZSNES (F2 saves, F4 loads) and no empty borders.
    private const string InitialSettings = "Video\n  Overscan: false\n\nHotkey\n  SaveState: 0x1/0/2\n  LoadState: 0x1/0/4\n";

    private static string Folder(string data, string name) => Path.Combine(data, "ares", name).Replace('\\', '/') + "/";

    private static string? Filter(string? choice) => choice switch
    {
        "none" => "None",
        "curved" => "crt/crt-geom.slangp",
        "flat" => "crt/crt-easymode.slangp",
        "smooth" => "edge-smoothing/xbr/xbr-lv2.slangp",
        _ => null,
    };

    // ZSNES kept the save next to the ROM or in its own profile, with the same contents.
    private static void ImportSave(string data, string gamePath)
    {
        var name = Paths.Stem(gamePath);
        var target = Path.Combine(data, "ares", "saves", "Super Famicom", name + ".ram");
        if (File.Exists(target)) return;
        var source = new[] { Path.Combine(data, "zsnes"), Paths.Directory(gamePath) }.Select(folder => Path.Combine(folder, name + ".srm")).FirstOrDefault(File.Exists);
        if (source is null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        Files.CopyNew(source, target);
    }

    public static (Installation Installation, string[] Arguments) Prepare(string data, Settings settings, GeneralChoices choices, BundledEmulator bundled, string? gamePath, string[] state)
    {
        var program = bundled.Install(data, "ares.exe");
        var file = Path.Combine(data, "ares", "settings.bml");
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        if (!File.Exists(file)) Files.WriteAtomic(file, InitialSettings);

        var overrides = new Dictionary<string, string>
        {
            ["Paths/Home"] = Folder(data, "system"), ["Paths/Saves"] = Folder(data, "saves"), ["Paths/Screenshots"] = Folder(data, "screenshots"),
            // EmulaGames chooses the size of the window and tells ares when the game has the focus.
            ["Video/AdaptiveSizing"] = "false", ["Input/Driver"] = "SDL", ["Input/Defocus"] = "Block",
        };
        foreach (var item in AresControls.Settings(data, SdlControllers.Connected(Paths.Directory(program)),
            GameControls.ForAres(data, gamePath is null ? null : Paths.GameId(Platforms.Snes, gamePath)))) overrides[item.Key] = item.Value;
        // ares returns to the values of its own file when it closes.
        foreach (var item in GeneralOptions.Wanted(Platforms.Snes, choices)) overrides[item.Key] = item.Value;
        foreach (var item in HotkeyOptions.ForAres(settings, Files.ReadOptional(file, Files.Utf8) ?? "")) overrides[item.Key] = item.Value;

        // Outside a game, ares looks for the filter in its own folder.
        if (gamePath is not null && Filter(choices.ScreenFilter) is { } filter)
            overrides["Video/Shader"] = filter == "None" ? filter : Paths.Directory(program).Replace('\\', '/') + "/Shaders/" + filter;

        string[] arguments = ["--settings-file", file, .. overrides.SelectMany(item => new[] { "--setting", item.Key + "=" + item.Value })];
        if (gamePath is not null)
        {
            ImportSave(data, gamePath);
            // This mode opens a window that only has the image.
            arguments = [.. arguments, .. state, "--kiosk", "--system", "Super Famicom", Paths.Resolve(gamePath)];
        }
        return (new(program, Paths.Directory(program)), arguments);
    }
}
