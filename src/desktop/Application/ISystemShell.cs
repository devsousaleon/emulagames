namespace EmulaGames.Application;

internal interface ISystemShell
{
    void OpenPage(string url);
    void ShowInFolder(string path);
    Task ShutdownComputer();
}
