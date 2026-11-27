namespace CrimeCity.Releaser;

/// <summary>What the window asks release.ps1 to do, and how that's said on its command line.</summary>
/// <param name="Version">The version to release, or null for the next one after the highest released.</param>
/// <param name="RollbackTo">A released version to put players back on, or null for an ordinary release.</param>
public sealed record ReleaseOptions(string? Version, string Notes, bool Installer, bool Portable, bool DryRun, string? RollbackTo, bool RestoreCode)
{
    /// <summary>The arguments for pwsh, starting with the script. Always non-interactive, since nobody can answer the script's questions through the window.</summary>
    public IReadOnlyList<string> ToArguments(string scriptPath)
    {
        List<string> arguments = ["-NoProfile", "-File", scriptPath, "-NonInteractive"];
        if (!string.IsNullOrWhiteSpace(Version))
            arguments.AddRange(["-Version", Version.Trim()]);
        if (!string.IsNullOrWhiteSpace(Notes))
            arguments.AddRange(["-Notes", Notes.Trim()]);
        if (Installer)
            arguments.Add("-Installer");
        if (Portable)
            arguments.Add("-Portable");
        if (DryRun)
            arguments.Add("-DryRun");
        if (RollbackTo is not null)
        {
            arguments.AddRange(["-RollbackTo", RollbackTo]);
            if (RestoreCode)
                arguments.Add("-RestoreCode");
        }
        return arguments;
    }
}
