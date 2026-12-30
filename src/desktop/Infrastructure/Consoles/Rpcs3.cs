using System.Text.Json;
using System.Text.Json.Serialization;
using EmulaGames.Application;
using EmulaGames.Domain;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization;
using Settings = EmulaGames.Domain.Settings;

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

    // The bundled program continues with the firmware, the saves and the games of an RPCS3 that the user already has.
    public static string Folder(Settings settings, string data, bool bundled)
    {
        var existing = settings.Ps3Executable.Length > 0 ? Paths.Directory(settings.Ps3Executable) : "";
        if (!bundled) return existing;
        var own = Path.Combine(data, "rpcs3");
        return !Directory.Exists(own) && existing.Length > 0 && Directory.Exists(Path.Combine(existing, "dev_hdd0")) ? existing : own;
    }

    public static Installation Prepare(string data, string folder, bool playing, BundledEmulator bundled)
    {
        const string executable = "rpcs3.exe";
        var preferences = Path.Combine(folder, "GuiConfigs", "CurrentSettings.ini");
        // Another version of RPCS3 may have created these files, and an older one may not read them after this.
        if (!bundled.IsInstalled(data, executable))
        {
            var backup = Path.Combine(data, "rpcs3-backup-" + bundled.Version);
            foreach (var item in new[] { "config", @"dev_hdd0\home" }) Files.SyncFolder(Path.Combine(folder, item), Path.Combine(backup, item));
            if (File.Exists(preferences))
            {
                Directory.CreateDirectory(Path.Combine(backup, "GuiConfigs"));
                Files.CopyNewer(preferences, Path.Combine(backup, "GuiConfigs", "CurrentSettings.ini"));
            }
        }
        var program = bundled.Install(data, executable);
        // RPCS3 only looks for these files next to its data.
        foreach (var file in new[] { @"GuiConfigs\compat_database.dat", @"GuiConfigs\config_database.dat", @"config\input_configs\gamecontrollerdb.txt" })
        {
            var (source, target) = (Path.Combine(Paths.Directory(program), file), Path.Combine(folder, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            if (File.Exists(source)) Files.CopyNew(source, target);
        }
        var ini = Files.ReadOptional(preferences, Files.Utf8) ?? "";
        // Each version of EmulaGames brings its own RPCS3.
        var changed = Pcsx2.SetSetting(ini, "Meta", "checkUpdateStart", "false");
        // EmulaGames closes the session with its own button.
        changed = Pcsx2.SetSetting(changed, "main_window", "confirmationBoxExitGame", playing ? "false" : "true");
        if (changed != ini) Files.WriteAtomic(preferences, changed);
        return new(program, Paths.Directory(program))
        {
            // RPCS3 ignores what comes after the last slash.
            Environment = new Dictionary<string, string> { ["RPCS3_CONFIG_DIR"] = folder + "\\" },
        };
    }

    public static void ApplyGeneral(string data, string folder, Settings settings)
    {
        var file = Path.Combine(folder, "config", "config.yml");
        var contents = Files.ReadOptional(file, Files.Utf8) ?? "";
        GeneralOptions.Apply(data, Platforms.Ps3, folder, settings, option => GeneralOptions.GetYaml(contents, option), changes =>
        {
            var changed = changes.Aggregate(contents, (text, change) => GeneralOptions.SetYaml(text, change.Key, change.Value));
            if (changed == contents) return;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            Files.WriteAtomic(file, changed);
        });
    }

    public static void ApplyHotkeys(string data, string folder, Settings settings)
    {
        var preferences = Path.Combine(folder, "GuiConfigs", "CurrentSettings.ini");
        var ini = Files.ReadOptional(preferences, Files.Utf8) ?? "";
        var changed = HotkeyOptions.ApplyIni(data, Platforms.Ps3, folder, settings, ini);
        if (changed == ini) return;
        Directory.CreateDirectory(Path.GetDirectoryName(preferences));
        Files.WriteAtomic(preferences, changed);
    }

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

    public static void SyncGames(string data, string installation, IEnumerable<ConsoleGame> games)
    {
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
