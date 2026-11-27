using System.Text.RegularExpressions;

namespace CrimeCity.Releaser;

/// <summary>Reading release.ps1's output: which lines mark a step worth announcing, and what an error actually says.</summary>
public static partial class ScriptOutput
{
    /// <summary>The lines the script prints as it reaches each step, announced as they come so the window can be left alone while it works.</summary>
    public static bool IsMilestone(string line) =>
        line is "Building." or "Packaging." or "Uploading." ||
        line.StartsWith("Rolling players back", StringComparison.Ordinal) ||
        line.StartsWith("Released CrimeCity", StringComparison.Ordinal) ||
        line.StartsWith("Dry run finished", StringComparison.Ordinal) ||
        line.StartsWith("Deleting the unfinished draft", StringComparison.Ordinal);

    /// <summary>
    /// The message of the last error in the output, or null if there was none. PowerShell writes an error as a block of lines starting with a bar, the code that failed, a line of tildes under it, and then the message, so the message is the last barred line that isn't tildes.
    /// </summary>
    public static string? ErrorMessage(IEnumerable<string> lines)
    {
        string? message = null;
        foreach (string line in lines)
        {
            Match match = BarredLine().Match(line);
            if (match.Success && !match.Groups["message"].Value.TrimStart().StartsWith('~'))
                message = match.Groups["message"].Value.Trim();
        }
        return string.IsNullOrEmpty(message) ? null : message;
    }

    /// <summary>Colour codes, in case a terminal setting turns them back on despite NO_COLOR.</summary>
    public static string Plain(string line) => ColourCode().Replace(line, "");

    [GeneratedRegex(@"^\s+\|\s?(?<message>.*)$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BarredLine();

    [GeneratedRegex(@"\x1b\[[0-9;]*[A-Za-z]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ColourCode();
}
