using System.Diagnostics;
using System.Text;

namespace CrimeCity.Releaser;

/// <summary>Runs release.ps1 with pwsh, passing each line it prints to <see cref="LinePrinted"/> as it comes, from a background thread.</summary>
public sealed class ScriptRunner(string repositoryRoot)
{
    private Process? _process;

    public string ScriptPath { get; } = Path.Combine(repositoryRoot, "release.ps1");

    public event Action<string>? LinePrinted;

    public bool IsRunning => _process is { HasExited: false };

    /// <summary>Runs the script to the end and returns its exit code, 0 when it succeeded.</summary>
    public async Task<int> RunAsync(ReleaseOptions options)
    {
        var start = new ProcessStartInfo("pwsh")
        {
            WorkingDirectory = repositoryRoot,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (string argument in options.ToArguments(ScriptPath))
            start.ArgumentList.Add(argument);
        // PowerShell leaves out its colour codes when NO_COLOR is set, so errors arrive as plain text.
        start.Environment["NO_COLOR"] = "1";

        using var process = new Process { StartInfo = start };
        process.OutputDataReceived += (_, e) => Print(e.Data);
        process.ErrorDataReceived += (_, e) => Print(e.Data);
        process.Start();
        _process = process;
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        try
        {
            await process.WaitForExitAsync().ConfigureAwait(false);
            return process.ExitCode;
        }
        finally
        {
            _process = null;
        }
    }

    /// <summary>Ends the script and everything it started. An upload stopped partway leaves a draft release on GitHub, which the next run replaces.</summary>
    public void Stop() => _process?.Kill(entireProcessTree: true);

    private void Print(string? line)
    {
        if (line is not null)
            LinePrinted?.Invoke(ScriptOutput.Plain(line));
    }
}
