using System.Text.RegularExpressions;

namespace EmulaGames.Infrastructure.Windows;

internal static class CommandLine
{
    public static string Join(IEnumerable<string> arguments) => string.Join(" ", arguments.Select(Quote));

    // Backslashes are only special before a quote, where each one has to be doubled.
    private static string Quote(string argument) =>
        argument.Length > 0 && argument.IndexOfAny([' ', '\t', '"']) < 0
            ? argument : "\"" + Regex.Replace(Regex.Replace(argument, @"(\\*)""", @"$1$1\"""), @"(\\+)\z", "$1$1") + "\"";
}
