using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using EmulaGames.Application;
using EmulaGames.Domain;

namespace EmulaGames.Infrastructure.Consoles;

// The emulators replace the state that the shortcut saved before. EmulaGames keeps a copy of each one, with an image, so any of them can be opened later.
internal sealed class SaveStates(string data, Func<Bitmap?> capture, Func<CancellationToken, Task>? wait = null) : IStateWatcher
{
    private const int Kept = 10, ImageWidth = 480;
    private const string ImageFile = "imagem.jpg";
    // The slot that receives an older state of the Super Nintendo. The shortcuts use the first one.
    private const string AresSlot = "9";

    private readonly Func<CancellationToken, Task> wait = wait ?? (token => Task.Delay(TimeSpan.FromSeconds(1), token));
    private CancellationTokenSource? watching;
    private Task last = Task.CompletedTask;

    public static StateSource Source(string console, string data, string ps3Folder, string gamePath)
    {
        if (console == Platforms.Ps2) return new(Path.Combine(data, "pcsx2", "sstates"), name => Paths.Extension(name) == "p2s");
        if (console == Platforms.Ps3)
            return new(Path.Combine(ps3Folder, "savestates"), name => Regex.IsMatch(name, @"\.SAVESTAT(?:\.\w+)?\z", RegexOptions.IgnoreCase)) { Link = true };
        var game = Paths.Stem(gamePath);
        return new(AresFolder(data), name => Paths.Stem(name) == game && Regex.IsMatch(name, @"\.bs[1-9]\z"));
    }

    private static string AresFolder(string data) => Path.Combine(data, "ares", "saves", "Super Famicom");

    private string GameFolder(string gameId) => Path.Combine(data, "states", gameId);

    public void Begin(LaunchPlan plan)
    {
        if (plan is not { GameId: { } gameId, States: { } source }) return;
        watching = new();
        last = Watch(gameId, source, last, watching.Token);
    }

    public void End()
    {
        watching?.Cancel();
        watching = null;
    }

    private static Dictionary<string, (long Length, DateTime Written)> Scan(StateSource source)
    {
        var files = new Dictionary<string, (long, DateTime)>();
        Add(source.Folder);
        return files;

        void Add(string folder)
        {
            foreach (var entry in Files.Listing(folder))
            {
                if (entry.IsDirectory) Add(entry.Path);
                else if (entry.IsFile && source.Includes(entry.Name) && new FileInfo(entry.Path) is { Exists: true, Length: > 0 } file) files[entry.Path] = (file.Length, file.LastWriteTimeUtc);
            }
        }
    }

    private async Task Watch(string gameId, StateSource source, Task previous, CancellationToken token)
    {
        await previous;
        var known = await Task.Run(() => Scan(source));
        var changing = new Dictionary<string, ((long, DateTime) Stamp, Bitmap? Image)>();
        for (var ended = false; !ended;)
        {
            try { await wait(token); }
            catch (OperationCanceledException) { }
            ended = token.IsCancellationRequested;
            foreach (var entry in await Task.Run(() => Scan(source)))
            {
                if (known.TryGetValue(entry.Key, out var stamp) && stamp == entry.Value) continue;
                var found = changing.TryGetValue(entry.Key, out var change);
                if (!found || change.Stamp != entry.Value)
                {
                    changing[entry.Key] = change = (entry.Value, found ? change.Image : ended ? null : capture());
                    // The emulator may still be writing.
                    if (!ended) continue;
                }
                if (!await Task.Run(() => Keep(gameId, entry.Key, source.Link, change.Image))) continue;
                known[entry.Key] = entry.Value;
                changing.Remove(entry.Key);
                change.Image?.Dispose();
            }
        }
    }

    // Returns whether the file does not need another attempt.
    private bool Keep(string gameId, string file, bool link, Bitmap? image)
    {
        try
        {
            using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read)) { }
            var folder = Path.Combine(GameFolder(gameId), new DateTimeOffset(File.GetLastWriteTimeUtc(file)).ToUnixTimeMilliseconds().ToString());
            if (Directory.Exists(folder)) return true;
            var temporary = folder + ".tmp";
            if (Directory.Exists(temporary)) Directory.Delete(temporary, true);
            Directory.CreateDirectory(temporary);
            var copy = Path.Combine(temporary, Path.GetFileName(file));
            // The states of the PS3 are large, and RPCS3 never writes to an existing one.
            if (!link || !CreateHardLink(copy, file, IntPtr.Zero)) File.Copy(file, copy);
            SaveImage(file, image, Path.Combine(temporary, ImageFile));
            Directory.Move(temporary, folder);
            foreach (var old in Saved(gameId).Skip(Kept)) Directory.Delete(old, true);
            return true;
        }
        catch (Exception error) when (Files.IsAccessError(error)) { return false; }
    }

    // PCSX2 keeps the image of the game inside its file, without what was in front of it.
    private static void SaveImage(string state, Bitmap? captured, string target)
    {
        try
        {
            if (Paths.Extension(state) == "p2s")
            {
                using var archive = ZipFile.OpenRead(state);
                if (archive.GetEntry("Screenshot.png") is { } entry)
                {
                    using var contents = entry.Open();
                    using var image = new Bitmap(contents);
                    Reduce(image, target);
                    return;
                }
            }
        }
        catch (Exception error) when (error is InvalidDataException or ExternalException || Files.IsAccessError(error)) { }
        if (captured is not null) Reduce(captured, target);
    }

    private static void Reduce(Bitmap image, string target)
    {
        using var reduced = new Bitmap(ImageWidth, Math.Max(1, image.Height * ImageWidth / image.Width), PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(reduced))
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(image, 0, 0, reduced.Width, reduced.Height);
        }
        reduced.Save(target, ImageFormat.Jpeg);
    }

    // The most recent ones come first.
    private IEnumerable<string> Saved(string gameId) =>
        Files.Listing(GameFolder(gameId)).Where(entry => entry.IsDirectory && IsId(entry.Name)).OrderByDescending(entry => entry.Name).Select(entry => entry.Path);

    // The number of milliseconds of the moment in which the state was saved.
    private static bool IsId(string? id) => id is not null && Regex.IsMatch(id, @"^\d{13}\z");

    public async Task<IReadOnlyList<SavedState>> List(string gameId)
    {
        await last;
        return await Task.Run(() => (IReadOnlyList<SavedState>)[.. Saved(gameId).Select(folder =>
        {
            var image = Path.Combine(folder, ImageFile);
            return new SavedState(Path.GetFileName(folder), File.Exists(image) ? "data:image/jpeg;base64," + Convert.ToBase64String(File.ReadAllBytes(image)) : null);
        })]);
    }

    private string Folder(string gameId, string? id)
    {
        var folder = IsId(id) ? Path.Combine(GameFolder(gameId), id!) : "";
        return Directory.Exists(folder) ? folder : throw new InvalidOperationException("Este estado salvo não existe mais.");
    }

    public Task Delete(string gameId, string? id) => Task.Run(() => Directory.Delete(Folder(gameId, id), true));

    public string StateFile(string gameId, string? id) =>
        Files.Read(Folder(gameId, id)).First(entry => entry.IsFile && entry.Name != ImageFile).Path;

    // The arguments that open the game in this state.
    public static string[] Arguments(string console, string data, string gamePath, string state)
    {
        if (console == Platforms.Ps2) return ["-statefile", state];
        if (console == Platforms.Ps3) return ["--savestate", state];
        Directory.CreateDirectory(AresFolder(data));
        File.Copy(state, Path.Combine(AresFolder(data), Paths.Stem(gamePath) + ".bs" + AresSlot), true);
        return ["--save-state", AresSlot];
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode)]
    private static extern bool CreateHardLink(string link, string existing, IntPtr security);
}
