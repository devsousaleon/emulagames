using System.Text.Json;
using System.Text.Json.Serialization;
using EmulaGames.Domain;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization;

namespace EmulaGames.Infrastructure.Consoles;

internal static class Rpcs3
{
    // Remembers what the user had before, so entries created by EmulaGames can be undone later.
    internal sealed record ManagedGame
    {
        public string? Original { get; init; }
        public string Registered { get; init; } = "";
        public string? Previous { get; init; }
    }

    private static readonly JsonSerializerOptions Format = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static Dictionary<string, string> ReadMapping(string? contents)
    {
        var entries = new Dictionary<string, string>();
        if (contents is null) return entries;
        var yaml = new YamlStream();
        try { yaml.Load(new StringReader(contents)); }
        catch (YamlException error) { throw InvalidMap(error); }
        if (yaml.Documents.Count == 0 || IsNull(yaml.Documents[0].RootNode)) return entries;
        if (yaml.Documents.Count > 1 || yaml.Documents[0].RootNode is not YamlMappingNode map) throw InvalidMap();
        foreach (var entry in map.Children)
        {
            if (entry.Key is not YamlScalarNode { Value: { } serial } || entry.Value is not YamlScalarNode { Value: { } path } || IsNull(entry.Value))
                throw new InvalidDataException("A lista games.yml do RPCS3 contém um caminho inválido.");
            entries[serial] = path;
        }
        return entries;
    }

    private static InvalidDataException InvalidMap(Exception? error = null) =>
        new("A lista games.yml do RPCS3 não é um mapa de jogos válido.", error);

    private static bool IsNull(YamlNode node) =>
        node is YamlScalarNode { Style: ScalarStyle.Plain or ScalarStyle.Any, Value: null or "" or "~" or "null" };

    public static void SyncGames(string data, string executable, IEnumerable<ConsoleGame> games)
    {
        var installation = Paths.Directory(executable);
        var config = Path.Combine(installation, "config", "games.yml");
        var ownershipFile = Path.Combine(data, "rpcs3-games.json");
        var wanted = new Dictionary<string, string>();
        foreach (var entry in games.Select(game => game.NativeEntry).OfType<NativeEntry>())
            if (!wanted.ContainsKey(entry.Serial)) wanted[entry.Serial] = entry.Path.Replace('\\', '/');

        var ownership = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, ManagedGame>>>(
            Files.ReadOptional(ownershipFile, Files.Utf8) ?? "{}", Format)!;
        var key = installation.ToLowerInvariant();
        if (!ownership.TryGetValue(key, out var owned)) owned = [];
        if (wanted.Count == 0 && owned.Count == 0) return;
        var mapping = ReadMapping(Files.ReadOptional(config, Files.Utf8) ?? Files.ReadOptional(Path.Combine(installation, "games.yml"), Files.Utf8));
        var next = new Dictionary<string, ManagedGame>();
        var journal = new Dictionary<string, ManagedGame>(owned);
        var changed = false;

        foreach (var entry in wanted)
        {
            owned.TryGetValue(entry.Key, out var prior);
            mapping.TryGetValue(entry.Key, out var existing);
            var managed = prior is not null && (existing == prior.Registered || existing == prior.Previous);
            if (existing == entry.Value && !managed) continue;
            next[entry.Key] = new() { Original = managed ? prior!.Original : existing, Registered = entry.Value };
            journal[entry.Key] = next[entry.Key] with { Previous = existing };
            if (existing == entry.Value) continue;
            mapping[entry.Key] = entry.Value;
            changed = true;
        }
        foreach (var entry in owned.Where(entry => !wanted.ContainsKey(entry.Key)))
        {
            mapping.TryGetValue(entry.Key, out var existing);
            if ((existing != entry.Value.Registered && existing != entry.Value.Previous) || existing == entry.Value.Original) continue;
            if (entry.Value.Original is not null) mapping[entry.Key] = entry.Value.Original;
            else mapping.Remove(entry.Key);
            changed = true;
        }
        if (changed)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(config));
            // The journal is written first, so an interruption between the two files can still be undone.
            SaveOwnership(journal);
            Files.WriteAtomic(config, new SerializerBuilder().WithNewLine("\n").WithQuotingNecessaryStrings().Build().Serialize(mapping));
        }
        if (changed || !owned.OrderBy(entry => entry.Key).SequenceEqual(next.OrderBy(entry => entry.Key))) SaveOwnership(next);

        void SaveOwnership(Dictionary<string, ManagedGame> value)
        {
            ownership[key] = value;
            Files.WriteAtomic(ownershipFile, JsonSerializer.Serialize(ownership, Format));
        }
    }
}
