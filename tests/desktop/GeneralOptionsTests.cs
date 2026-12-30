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
        foreach (var console in Platforms.Consoles) Assert.Empty(GeneralOptions.Wanted(console, new()));
    }

    [Fact]
    public void Desistir_de_uma_escolha_devolve_o_valor_que_estava_no_emulador()
    {
        const string original = "Core:\n  PPU Threads: 2\nVideo:\n  VSync Mode: Adaptive\n  Vulkan:\n    Adapter: X\nAudio:\n  Master Volume: 45\n  Audio Device: \"@@@default@@@\"\n";
        var config = folder.Write(@"rpcs3\config\config.yml", original);
        void Apply(GeneralChoices choices) => Rpcs3.ApplyGeneral(folder["dados"], folder["rpcs3"], new Settings { General = choices });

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
        Assert.Equal(original, changed.Replace("  Stretch To Display Area: false\n", ""));

        // What the user changes in the emulator after that stays.
        File.WriteAllText(config, original.Replace("45", "60"));
        Apply(new());
        Assert.Contains("  Master Volume: 60\n", File.ReadAllText(config));
    }

    [Fact]
    public void Um_RPCS3_sem_configuracao_recebe_so_o_que_foi_escolhido()
    {
        Rpcs3.ApplyGeneral(folder["dados"], folder["novo"], new Settings { General = new() { Volume = 50, Vsync = false } });
        Assert.Equal("Video:\n  VSync Mode: Disabled\nAudio:\n  Master Volume: 50\n", File.ReadAllText(folder["novo", "config", "config.yml"]));
    }

    [Fact]
    public void Le_as_opcoes_do_PCSX2_na_secao_certa()
    {
        const string ini = "[EmuCore/GS]\r\nAspectRatio = 16:9\r\n[SPU2/Output]\r\nStandardVolume = 30\r\n";
        Assert.Equal("16:9", Pcsx2.GetSetting(ini, "EmuCore/GS", "AspectRatio"));
        Assert.Null(Pcsx2.GetSetting(ini, "EmuCore/GS", "StandardVolume"));
    }
}
