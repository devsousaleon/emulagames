using System.Text.Json;

namespace EmulaGames.Infrastructure.Consoles;

// Remembers the values that an emulator had, which return when the user gives up a choice. Without a value, the emulator did not have the option.
internal static class OriginalValues
{
    public static void Apply(string file, string key, Func<IReadOnlyDictionary<string, string?>, Dictionary<string, string?>> choose,
        Func<string, string?> read, Action<IReadOnlyDictionary<string, string?>> write)
    {
        var saved = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string?>>>(Files.ReadOptional(file, Files.Utf8) ?? "{}")!;
        var originals = saved.TryGetValue(key, out var known) ? known : [];
        var changes = choose(originals);
        var added = changes.Keys.Where(name => !originals.ContainsKey(name)).ToList();
        var restored = originals.Keys.Where(name => !changes.ContainsKey(name)).ToList();
        foreach (var name in added) originals[name] = read(name);
        foreach (var name in restored) changes[name] = originals[name];
        if (changes.Count == 0) return;

        // An interruption before the write leaves the original values known.
        if (added.Count > 0) Save();
        write(changes);
        foreach (var name in restored) originals.Remove(name);
        if (restored.Count > 0) Save();

        void Save()
        {
            saved[key] = originals;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            Files.WriteAtomic(file, JsonSerializer.Serialize(saved));
        }
    }
}
