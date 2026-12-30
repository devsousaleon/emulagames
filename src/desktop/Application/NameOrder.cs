using System.Globalization;

namespace EmulaGames.Application;

internal sealed class NameOrder : IComparer<string>
{
    public static readonly NameOrder Default = new();
    private static readonly CompareInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR").CompareInfo;

    // Without StringSort, hyphens are ignored and "SCPH-7" comes after "SCPH1".
    public int Compare(string? left, string? right) => Portuguese.Compare(left, right, CompareOptions.StringSort);
}
