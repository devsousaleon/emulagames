namespace EmulaGames.Tests;

internal sealed class TemporaryDirectory : IDisposable
{
    public string Path { get; } = Directory.CreateDirectory(
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "emulagames-test-" + Guid.NewGuid().ToString("N"))).FullName;

    public string this[params string[] parts] => System.IO.Path.Combine([Path, .. parts]);

    public string Write(string name, string contents = "")
    {
        var file = this[name];
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
        File.WriteAllText(file, contents);
        return file;
    }

    public void Dispose() => Directory.Delete(Path, true);
}
