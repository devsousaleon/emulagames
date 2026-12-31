using System.IO.Compression;
using EmulaGames.Domain;
using EmulaGames.Infrastructure.Consoles;

namespace EmulaGames.Tests;

public sealed class SaveBackupTests : IDisposable
{
    private readonly TemporaryDirectory folder = new();

    public void Dispose() => folder.Dispose();

    private string Read(string name) => File.ReadAllText(folder[name]);

    [Fact]
    public void Os_saves_voltam_como_estavam_e_os_atuais_ficam_guardados()
    {
        folder.Write(@"dados\pcsx2\memcards\Mcd001.ps2", "cartao");
        folder.Write(@"dados\ares\saves\Super Famicom\Mario.ram", "mario");
        folder.Write(@"dados\ares\saves\Super Famicom\Mario.bs1", "estado");
        folder.Write(@"rpcs3\dev_hdd0\home\00000001\savedata\BLUS1\DADOS", "ps3");
        folder.Write(@"rpcs3\dev_hdd0\home\00000001\exdata\licenca.rap", "licenca");
        var (data, ps3, zip) = (folder["dados"], folder["rpcs3"], folder["pen drive", "saves.zip"]);
        Assert.Equal(Platforms.Consoles, SaveBackup.Create(data, ps3, zip)!.Consoles);
        using (var archive = ZipFile.OpenRead(zip))
            Assert.Equal(["emulagames-saves.txt", "ps2/Mcd001.ps2", "ps3/00000001/savedata/BLUS1/DADOS", "snes/Mario.ram"], archive.Entries.Select(entry => entry.FullName).OrderBy(name => name, StringComparer.Ordinal));

        folder.Write(@"dados\pcsx2\memcards\Mcd001.ps2", "cartao novo");
        folder.Write(@"dados\pcsx2\memcards\Mcd002.ps2", "outro cartao");
        // Files of two versions of the same save would damage it.
        folder.Write(@"rpcs3\dev_hdd0\home\00000001\savedata\BLUS1\EXTRA", "novo");
        folder.Write(@"rpcs3\dev_hdd0\home\00000001\savedata\BLUS2\DADOS", "outro jogo");
        var previous = SaveBackup.Restore(data, ps3, zip).File;
        Assert.Equal("cartao", Read(@"dados\pcsx2\memcards\Mcd001.ps2"));
        Assert.Equal("outro cartao", Read(@"dados\pcsx2\memcards\Mcd002.ps2"));
        Assert.Equal("ps3", Read(@"rpcs3\dev_hdd0\home\00000001\savedata\BLUS1\DADOS"));
        Assert.False(File.Exists(folder[@"rpcs3\dev_hdd0\home\00000001\savedata\BLUS1\EXTRA"]));
        Assert.Equal("outro jogo", Read(@"rpcs3\dev_hdd0\home\00000001\savedata\BLUS2\DADOS"));
        Assert.Equal("licenca", Read(@"rpcs3\dev_hdd0\home\00000001\exdata\licenca.rap"));

        SaveBackup.Restore(data, ps3, previous);
        Assert.Equal("cartao novo", Read(@"dados\pcsx2\memcards\Mcd001.ps2"));
        Assert.Equal("novo", Read(@"rpcs3\dev_hdd0\home\00000001\savedata\BLUS1\EXTRA"));
    }

    [Theory]
    [InlineData("ps2/../../fora.txt")]
    [InlineData("ps2/..")]
    [InlineData("ps2/C:fora.txt")]
    [InlineData("ps3/00000001/exdata/a/licenca.rap")]
    [InlineData("pc/jogo.exe")]
    [InlineData(null)]
    public void Um_arquivo_que_nao_e_um_backup_nao_muda_nada(string? entry)
    {
        folder.Write(@"dados\pcsx2\memcards\Mcd001.ps2", "cartao");
        using (var archive = ZipFile.Open(folder["outro.zip"], ZipArchiveMode.Create))
        {
            if (entry is not null) archive.CreateEntry("emulagames-saves.txt");
            archive.CreateEntry("ps2/Mcd001.ps2");
            if (entry is not null) archive.CreateEntry(entry);
        }
        Assert.Throws<InvalidOperationException>(() => SaveBackup.Restore(folder["dados"], folder["rpcs3"], folder["outro.zip"]));
        Assert.Throws<InvalidOperationException>(() => SaveBackup.Restore(folder["dados"], folder["rpcs3"], folder.Write("texto.zip", "nada")));
        Assert.Equal("cartao", Read(@"dados\pcsx2\memcards\Mcd001.ps2"));
        Assert.Null(SaveBackup.Create(folder["vazio"], folder["vazio"], folder["vazio.zip"]));
        Assert.False(File.Exists(folder["vazio.zip"]));
    }
}
