using EmulaGames.Domain;
using EmulaGames.Infrastructure.Consoles;

namespace EmulaGames.Tests;

public sealed class HotkeyOptionsTests : IDisposable
{
    private readonly TemporaryDirectory folder = new();

    public void Dispose() => folder.Dispose();

    private static readonly Settings On = new() { Hotkeys = new() { Enabled = true } };

    private string Apply(string console, Settings settings, string ini) => HotkeyOptions.ApplyIni(folder["dados"], console, "", settings, ini);

    [Fact]
    public void Desligar_os_atalhos_devolve_os_que_estavam_no_PCSX2()
    {
        const string original = "[Hotkeys]\r\nTogglePause = Keyboard/Space\r\nTogglePause = SDL-0/Guide\r\nToggleFrameLimit = Keyboard/F4\r\nToggleTurbo = Keyboard/Tab\r\n[UI]\r\nTheme = dark\r\n";
        Assert.Equal(original, Apply(Platforms.Ps2, new(), original));
        Assert.False(Directory.Exists(folder["dados"]));

        var changed = Apply(Platforms.Ps2, On, original);
        Assert.Equal("Keyboard/F2", Pcsx2.GetSetting(changed, "Hotkeys", "SaveStateToSlot"));
        Assert.Equal("Keyboard/F4", Pcsx2.GetSetting(changed, "Hotkeys", "LoadStateFromSlot"));
        Assert.Equal("Keyboard/F6", Pcsx2.GetSetting(changed, "Hotkeys", "TogglePause"));
        Assert.Equal("", Pcsx2.GetSetting(changed, "Hotkeys", "ResetVM"));
        // The key now loads the state, so it does not change the speed too.
        Assert.Equal("", Pcsx2.GetSetting(changed, "Hotkeys", "ToggleFrameLimit"));
        Assert.Equal("Keyboard/Tab", Pcsx2.GetSetting(changed, "Hotkeys", "ToggleTurbo"));
        Assert.Equal(changed, Apply(Platforms.Ps2, On, changed));

        // A key that is free again returns to its shortcut in the emulator.
        var freed = Apply(Platforms.Ps2, new() { Hotkeys = On.Hotkeys with { LoadState = "F7" } }, changed);
        Assert.Equal("Keyboard/F4", Pcsx2.GetSetting(freed, "Hotkeys", "ToggleFrameLimit"));

        Assert.Equal(original.Split('\n').OrderBy(line => line), Apply(Platforms.Ps2, new(), freed).Split('\n').OrderBy(line => line));
    }

    [Fact]
    public void Os_atalhos_no_controle_so_mudam_salvar_e_carregar()
    {
        const string original = "[Hotkeys]\r\nSaveStateToSlot = Keyboard/F1\r\nTogglePause = Keyboard/Space\r\nToggleFrameLimit = Keyboard/F4\r\n";
        var changed = Apply(Platforms.Ps2, new() { Hotkeys = new() { Gamepad = true } }, original);
        Assert.Equal("Keyboard/F2", Pcsx2.GetSetting(changed, "Hotkeys", "SaveStateToSlot"));
        Assert.Equal("Keyboard/F4", Pcsx2.GetSetting(changed, "Hotkeys", "LoadStateFromSlot"));
        Assert.Equal("Keyboard/Space", Pcsx2.GetSetting(changed, "Hotkeys", "TogglePause"));
        Assert.Equal("", Pcsx2.GetSetting(changed, "Hotkeys", "ToggleFrameLimit"));
        Assert.Null(Pcsx2.GetSetting(changed, "Hotkeys", "Mute"));

        Assert.Null(On.Hotkeys.StateKeys());
        Assert.Equal(("F2", "F4"), (On.Hotkeys with { Gamepad = true }).StateKeys());
        // A shortcut without a key receives a free one, which no other action uses.
        Assert.Equal(("F1", "F3"), (On.Hotkeys with { Gamepad = true, SaveState = null, LoadState = null, Pause = "F2" }).StateKeys());
    }

    [Fact]
    public void O_F11_deixa_de_gravar_video_no_RPCS3()
    {
        var changed = Apply(Platforms.Ps3, On, "[Shortcuts]\r\ngame_window_restart=Ctrl+R\r\ngw_home_menu=F2\r\n");
        string? Value(string name) => Pcsx2.GetSetting(changed, "Shortcuts", name);
        Assert.Equal("F2", Value("game_window_savestate"));
        Assert.Equal("F4", Value("game_window_savestate_1"));
        Assert.Equal("", Value("game_window_restart"));
        Assert.Equal("", Value("gw_home_menu"));
        Assert.Equal("", Value("game_window_toggle_recording"));

        changed = Apply(Platforms.Ps3, new(), changed);
        Assert.Equal("Ctrl+R", Value("game_window_restart"));
        Assert.Equal("F2", Value("gw_home_menu"));
        Assert.Null(Value("game_window_toggle_recording"));
        Assert.Null(Value("game_window_savestate"));
        Assert.Equal("Ctrl+F9", Pcsx2.GetSetting(Apply(Platforms.Ps3, On, "[Shortcuts]\r\ngame_window_toggle_recording=Ctrl+F9\r\n"), "Shortcuts", "game_window_toggle_recording"));
    }

    [Fact]
    public void O_ares_recebe_as_teclas_pelo_numero()
    {
        const string bml = "Hotkey\n  SaveState: 0x1/0/2;;\n  FastForward: 0x1/0/12;;\n  Rewind: 0x1/0/1;;\nAudio\n  Volume: 1.0\n";
        Assert.Empty(HotkeyOptions.ForAres(new(), bml));
        var values = HotkeyOptions.ForAres(On, bml).ToDictionary(item => item.Key, item => item.Value);
        Assert.Equal("0x1/0/2", values["Hotkey/SaveState"]);
        Assert.Equal("0x1/0/12", values["Hotkey/CaptureScreenshot"]);
        Assert.Equal("0x1/0/10", values["Hotkey/IncreaseAudio"]);
        Assert.Equal("", values["Hotkey/ResetSystem"]);
        Assert.Equal("", values["Hotkey/FastForward"]);
        Assert.False(values.ContainsKey("Hotkey/Rewind"));
    }

    [Fact]
    public void Uma_tecla_serve_a_uma_so_acao()
    {
        Assert.True(new Hotkeys().IsValid());
        Assert.True(new Hotkeys { SaveState = null, LoadState = null }.IsValid());
        Assert.False(new Hotkeys { SaveState = "F4" }.IsValid());
        Assert.False(new Hotkeys { SaveState = "F11" }.IsValid());
    }
}
