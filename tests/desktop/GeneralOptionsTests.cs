using EmulaGames.Domain;
using EmulaGames.Infrastructure.Consoles;

namespace EmulaGames.Tests;

public sealed class GeneralOptionsTests : IDisposable
{
    private readonly TemporaryDirectory folder = new();

    public void Dispose() => folder.Dispose();

    private static readonly GeneralChoices Everything = new() { Volume = 70, Muted = false, Stretch = true, Vsync = true };

    [Fact]
    public void Cada_console_recebe_o_geral_e_so_troca_o_que_tem_valor_proprio()
    {
        var settings = new Settings().WithGeneral(null, Everything).WithGeneral(Platforms.Snes, new() { Volume = 125 });
        Assert.Equal(Everything, settings.Choices(Platforms.Ps2));
        Assert.Equal(Everything with { Volume = 125 }, settings.Choices(Platforms.Snes));
    }

    [Fact]
    public void Um_jogo_so_troca_o_que_tem_valor_proprio()
    {
        var settings = new Settings().WithGeneral(null, new() { Volume = 70, Resolution = 100, TextureFilter = 16 }).WithGeneral(Platforms.Ps3, new() { Resolution = 200 });
        var changed = settings.WithGeneral(Platforms.Ps3, new() { Resolution = 150, Sharpen = false }, "a");
        Assert.Equal(new GeneralChoices { Volume = 70, Resolution = 150, Sharpen = false }, changed.Choices(Platforms.Ps3, "a"));
        Assert.Equal(new GeneralChoices { Volume = 70, Resolution = 200 }, changed.Choices(Platforms.Ps3, "b"));
        Assert.Equal(changed.Choices(Platforms.Ps3, "b"), changed.Choices(Platforms.Ps3));
        Assert.Empty(changed.WithGeneral(Platforms.Ps3, new(), "a").GameGeneral);
    }

    [Fact]
    public void O_filtro_de_tela_so_aceita_os_que_acompanham_o_ares()
    {
        Assert.Equal("curved", new GeneralChoices { ScreenFilter = "curved" }.Valid().ScreenFilter);
        Assert.Null(new GeneralChoices { ScreenFilter = @"C:\outro.slangp" }.Valid().ScreenFilter);
        var settings = new Settings().WithGeneral(Platforms.Snes, new() { ScreenFilter = "flat" }).WithGeneral(Platforms.Snes, new() { ScreenFilter = "none" }, "a");
        Assert.Equal("none", settings.Choices(Platforms.Snes, "a").ScreenFilter);
        Assert.Equal("flat", settings.Choices(Platforms.Snes, "b").ScreenFilter);
    }

    [Fact]
    public void O_filtro_de_texturas_do_PS3_precisa_de_uma_escolha_propria()
    {
        var settings = new Settings().WithGeneral(null, new() { Resolution = 200, TextureFilter = 16 });
        Assert.Equal(16, settings.Choices(Platforms.Ps2).TextureFilter);
        Assert.Equal(new GeneralChoices { Resolution = 200 }, settings.Choices(Platforms.Ps3));
        Assert.Equal(4, settings.WithGeneral(Platforms.Ps3, new() { TextureFilter = 4 }).Choices(Platforms.Ps3).TextureFilter);
    }

    [Fact]
    public void As_escolhas_usam_os_nomes_e_os_valores_de_cada_emulador()
    {
        Assert.Equal(new()
        {
            ["SPU2/Output/StandardVolume"] = "70", ["SPU2/Output/OutputMuted"] = "false", ["EmuCore/GS/AspectRatio"] = "Stretch", ["EmuCore/GS/VsyncEnable"] = "true",
        }, GeneralOptions.Wanted(Platforms.Ps2, Everything));
        Assert.Equal(new() { ["Audio/Master Volume"] = "70", ["Video/Stretch To Display Area"] = "true", ["Video/VSync Mode"] = "Full" },
            GeneralOptions.Wanted(Platforms.Ps3, Everything));
        Assert.Equal(new() { ["Audio/Volume"] = "0.7", ["Audio/Mute"] = "false", ["Video/Output"] = "Stretch", ["Video/Blocking"] = "true" },
            GeneralOptions.Wanted(Platforms.Snes, Everything));
        Assert.Equal("1.25", GeneralOptions.Wanted(Platforms.Snes, new() { Volume = 125 })["Audio/Volume"]);
        Assert.Equal("0", GeneralOptions.Wanted(Platforms.Ps3, Everything with { Muted = true })["Audio/Master Volume"]);
        Assert.Equal("true", GeneralOptions.Wanted(Platforms.Ps2, new() { PauseUnfocused = true })["UI/PauseOnFocusLoss"]);
        Assert.Equal("true", GeneralOptions.Wanted(Platforms.Ps3, new() { PauseUnfocused = true })["Miscellaneous/Pause emulation on RPCS3 focus loss"]);
        Assert.Equal("Pause", GeneralOptions.Wanted(Platforms.Snes, new() { PauseUnfocused = true })["Input/Defocus"]);
        Assert.Equal("Block", GeneralOptions.Wanted(Platforms.Snes, new() { PauseUnfocused = false })["Input/Defocus"]);
        foreach (var console in Platforms.Consoles) Assert.Empty(GeneralOptions.Wanted(console, new()));
    }

    [Fact]
    public void A_imagem_so_muda_no_PS2_e_no_PS3()
    {
        var choices = new GeneralChoices { Resolution = 150, TextureFilter = 16, ShowFps = true };
        Assert.Equal(new() { ["EmuCore/GS/upscale_multiplier"] = "1.5", ["EmuCore/GS/MaxAnisotropy"] = "16", ["EmuCore/GS/OsdShowFPS"] = "true" },
            GeneralOptions.Wanted(Platforms.Ps2, choices));
        Assert.Equal(new()
        {
            ["Video/Resolution Scale"] = "150", ["Video/Anisotropic Filter Override"] = "16",
            ["Video/Performance Overlay/Enabled"] = "true", ["Video/Performance Overlay/Detail level"] = "Minimal",
        }, GeneralOptions.Wanted(Platforms.Ps3, choices));
        Assert.Equal(new() { ["Video/Performance Overlay/Enabled"] = "false" }, GeneralOptions.Wanted(Platforms.Ps3, new() { ShowFps = false }));
        Assert.Empty(GeneralOptions.Wanted(Platforms.Snes, choices with { Sharpen = true }));
        Assert.Equal(new() { ["EmuCore/GS/CASMode"] = "1", ["EmuCore/GS/CASSharpness"] = "50" }, GeneralOptions.Wanted(Platforms.Ps2, new() { Sharpen = true }));
        Assert.Equal(new() { ["EmuCore/GS/CASMode"] = "0" }, GeneralOptions.Wanted(Platforms.Ps2, new() { Sharpen = false }));
        Assert.Equal(new() { ["Video/Output Scaling Mode"] = "FidelityFX Super Resolution", ["Video/FidelityFX CAS Sharpening Intensity"] = "50" },
            GeneralOptions.Wanted(Platforms.Ps3, new() { Sharpen = true }));
        Assert.Equal(new() { ["Video/Output Scaling Mode"] = "Bilinear" }, GeneralOptions.Wanted(Platforms.Ps3, new() { Sharpen = false }));
        Assert.True(new Settings().WithGeneral(null, new() { Sharpen = true }).Choices(Platforms.Ps3).Sharpen);
    }

    [Fact]
    public void O_FPS_do_PS3_muda_so_dentro_do_seu_grupo()
    {
        const string option = "Video/Performance Overlay/Enabled";
        const string yaml = "Video:\n  Vulkan:\n    Enabled: yes\n  Performance Overlay:\n    Enabled: false\n    Font: x\nAudio:\n  Enabled: no\n";
        Assert.Equal("false", GeneralOptions.GetYaml(yaml, option));
        Assert.Equal(yaml.Replace("Enabled: false", "Enabled: true"), GeneralOptions.SetYaml(yaml, option, "true"));
        Assert.Null(GeneralOptions.GetYaml(yaml, "Video/Enabled"));
        Assert.Equal(yaml.Replace("    Enabled: false\n", ""), GeneralOptions.SetYaml(yaml, option, null));
        Assert.Equal("Video:\n  Vulkan: x\n", GeneralOptions.SetYaml("Video:\n  Performance Overlay:\n    Enabled: true\n  Vulkan: x\n", option, null));
        Assert.Equal("Video:\n  Performance Overlay:\n    Enabled: true\n  Vulkan:\n    Enabled: yes\n",
            GeneralOptions.SetYaml("Video:\n  Vulkan:\n    Enabled: yes\n", option, "true"));
        Assert.Equal("Video:\n  Performance Overlay:\n    Enabled: true\n", GeneralOptions.SetYaml("", option, "true"));
    }

    [Fact]
    public void Desistir_de_uma_escolha_devolve_o_valor_que_estava_no_emulador()
    {
        const string original = "Core:\n  PPU Threads: 2\nVideo:\n  VSync Mode: Adaptive\n  Vulkan:\n    Adapter: X\nAudio:\n  Master Volume: 45\n  Audio Device: \"@@@default@@@\"\n";
        var config = folder.Write(@"rpcs3\config\config.yml", original);
        void Apply(GeneralChoices choices) => Rpcs3.ApplyGeneral(folder["dados"], folder["rpcs3"], choices);

        Apply(new());
        Assert.Equal(original, File.ReadAllText(config));
        Assert.False(Directory.Exists(folder["dados"]));

        Apply(Everything with { Muted = true });
        var changed = File.ReadAllText(config);
        Assert.Contains("Audio:\n  Master Volume: 0\n", changed);
        Assert.Contains("  VSync Mode: Full\n", changed);
        Assert.Contains("Video:\n  Stretch To Display Area: true\n", changed);
        Assert.Contains("    Adapter: X\n", changed);

        // A second choice does not replace the value that is remembered.
        Apply(new() { Volume = 80 });
        Assert.Contains("  Master Volume: 80\n", File.ReadAllText(config));
        Apply(new());
        changed = File.ReadAllText(config);
        Assert.Equal(original, changed);

        // What the user changes in the emulator after that stays.
        File.WriteAllText(config, original.Replace("45", "60"));
        Apply(new());
        Assert.Contains("  Master Volume: 60\n", File.ReadAllText(config));
    }

    [Fact]
    public void Um_RPCS3_sem_configuracao_recebe_so_o_que_foi_escolhido()
    {
        Rpcs3.ApplyGeneral(folder["dados"], folder["novo"], new() { Volume = 50, Vsync = false });
        Assert.Equal("Video:\n  VSync Mode: Disabled\nAudio:\n  Master Volume: 50\n", File.ReadAllText(folder["novo", "config", "config.yml"]));
        Rpcs3.ApplyGeneral(folder["dados"], folder["novo"], new());
        Assert.Equal("", File.ReadAllText(folder["novo", "config", "config.yml"]).Trim());
    }

    [Fact]
    public void Le_as_opcoes_do_PCSX2_na_secao_certa()
    {
        const string ini = "[EmuCore/GS]\r\nAspectRatio = 16:9\r\n[SPU2/Output]\r\nStandardVolume = 30\r\n";
        Assert.Equal("16:9", Pcsx2.GetSetting(ini, "EmuCore/GS", "AspectRatio"));
        Assert.Null(Pcsx2.GetSetting(ini, "EmuCore/GS", "StandardVolume"));
    }
}
