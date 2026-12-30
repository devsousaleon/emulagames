using System.Text.Json;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

// The emulators have one configuration of controls. For a game with its own, EmulaGames changes it before the session and returns to the general one before the next.
internal static class GameControls
{
    // What the emulator had before. The folder tells which RPCS3 it belongs to, and there are no contents when the file did not exist.
    private sealed record Original(string Folder, string? Contents);

    private static string OwnFile(string data, string gameId) => Path.Combine(data, "controls", gameId + ".json");

    private static string OriginalFile(string data, string console) => Path.Combine(data, "controls", console + "-original.json");

    private static T? Read<T>(string file) where T : class
    {
        try { return Files.ReadOptional(file, Files.Utf8) is { } contents ? JsonSerializer.Deserialize<T>(contents) : null; }
        catch (JsonException) { return null; }
    }

    private static void Write<T>(string file, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        Files.WriteAtomic(file, JsonSerializer.Serialize(value));
    }

    private static bool Same(string left, string right) => left.Equals(right, StringComparison.OrdinalIgnoreCase);

    private static string? ReadEmulator(string console, string data, string folder) =>
        console == Platforms.Ps2 ? Pcsx2Controls.ReadSections(data) : Rpcs3Controls.ReadFile(folder);

    private static void WriteEmulator(string console, string data, string folder, string? contents)
    {
        if (console == Platforms.Ps2) Pcsx2Controls.WriteSections(data, contents ?? "");
        else Rpcs3Controls.WriteFile(folder, contents);
    }

    private static Controls Parse(string console, string? contents) =>
        console == Platforms.Ps2 ? Pcsx2Controls.Read(contents ?? "") : Rpcs3Controls.Read(contents);

    private static string Change(string console, string? contents, IReadOnlyList<ControllerPort> ports) =>
        console == Platforms.Ps2 ? Pcsx2Controls.Change(contents ?? "", ports) : Rpcs3Controls.Change(contents, ports);

    private static Original General(string data, string console, string folder) =>
        Read<Original>(OriginalFile(data, console)) is { } original && Same(original.Folder, folder) ? original : new(folder, ReadEmulator(console, data, folder));

    private static Controls LoadGeneral(string data, string console, string folder) =>
        console == Platforms.Snes ? AresControls.Load(data) : Parse(console, General(data, console, folder).Contents);

    // The folder is only necessary for the PS3, where the user may have another RPCS3.
    public static Controls Load(string data, string console, string folder, string? gameId = null)
    {
        var general = LoadGeneral(data, console, folder);
        if (gameId is null) return general;
        var own = Own(data, console, gameId);
        return general with { Ports = own ?? general.Ports, Own = own is not null };
    }

    private static ControllerPort[]? Own(string data, string console, string gameId)
    {
        var ports = Read<ControllerPort[]>(OwnFile(data, gameId));
        if (ports is null || !ports.All(ControlsInput.IsValid)) return null;
        return console != Platforms.Snes || AresControls.IsValid(ports) ? ports : null;
    }

    public static IReadOnlyList<ControllerPort> ForAres(string data, string? gameId) =>
        (gameId is null ? null : Own(data, Platforms.Snes, gameId)) ?? AresControls.Load(data).Ports;

    // Without ports, the game returns to the general configuration.
    public static void Save(string data, string console, string folder, string? gameId, IReadOnlyList<ControllerPort>? ports)
    {
        if (ports is null)
        {
            if (gameId is null) throw new ArgumentException("Configuração de controles inválida.");
            File.Delete(OwnFile(data, gameId));
            return;
        }
        if (console == Platforms.Snes)
        {
            if (gameId is null) AresControls.Save(data, ports);
            else
            {
                AresControls.Check(ports);
                Write(OwnFile(data, gameId), ports);
            }
            return;
        }
        var general = General(data, console, folder);
        // This also refuses what the emulator would not understand.
        var changed = Change(console, general.Contents, ports);
        if (gameId is not null) Write(OwnFile(data, gameId), ports);
        else if (File.Exists(OriginalFile(data, console)) && Read<Original>(OriginalFile(data, console)) is { } original && Same(original.Folder, folder))
            Write(OriginalFile(data, console), general with { Contents = changed });
        else WriteEmulator(console, data, folder, changed);
    }

    public static void Apply(string data, string console, string folder, string? gameId)
    {
        var journal = OriginalFile(data, console);
        var original = Read<Original>(journal);
        if (original is not null && !Same(original.Folder, folder))
        {
            Restore(original);
            original = null;
        }
        var own = gameId is null ? null : Own(data, console, gameId);
        if (own is null)
        {
            if (original is not null) Restore(original);
            return;
        }

        var general = original ?? new(folder, ReadEmulator(console, data, folder));
        var ports = LoadGeneral(data, console, folder).Ports;
        string changed;
        // A device that only RPCS3 knows may no longer be the one of the general configuration.
        try { changed = Change(console, general.Contents, [.. own.Select((port, index) => console == Platforms.Ps3 && !Rpcs3Controls.Knows(port) ? ports[index] : port)]); }
        catch (ArgumentException) { return; }
        // An interruption after this still leaves the general configuration known.
        if (original is null) Write(journal, general);
        WriteEmulator(console, data, folder, changed);

        void Restore(Original value)
        {
            WriteEmulator(console, data, value.Folder, value.Contents);
            File.Delete(journal);
        }
    }
}
