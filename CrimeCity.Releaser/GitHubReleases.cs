using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CrimeCity.Releaser;

public sealed record ReleaseEntry(string Tag, bool IsDraft, bool IsLatest, DateTimeOffset? PublishedAt)
{
    public Version? Version => System.Version.TryParse(Tag.TrimStart('v'), out Version? version) ? version : null;

    public override string ToString()
    {
        string state = IsDraft ? ", unfinished draft" : IsLatest ? ", latest" : "";
        string date = PublishedAt is { } at ? $", {at.LocalDateTime:d MMMM, HH:mm}" : "";
        return $"{Tag}{state}{date}";
    }
}

/// <summary>The game's releases on GitHub, read through the GitHub CLI, which is signed in already for releasing.</summary>
public static partial class GitHubReleases
{
    /// <summary>The repository, read from the same constant in GameUpdater.cs that the game and release.ps1 use, so the three can't disagree.</summary>
    public static string RepositoryName(string repositoryRoot)
    {
        string source = File.ReadAllText(Path.Combine(repositoryRoot, "CrimeCity", "Core", "Updating", "GameUpdater.cs"));
        Match match = RepoUrl().Match(source);
        return match.Success ? match.Groups["repo"].Value : throw new InvalidDataException("Could not find RepoUrl in GameUpdater.cs.");
    }

    public static async Task<IReadOnlyList<ReleaseEntry>> ListAsync(string repositoryName)
    {
        var start = new ProcessStartInfo("gh", ["release", "list", "--repo", repositoryName, "--limit", "50", "--json", "tagName,isDraft,isLatest,publishedAt"])
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("The GitHub CLI didn't start.");
        string json = await process.StandardOutput.ReadToEndAsync().ConfigureAwait(false);
        string error = await process.StandardError.ReadToEndAsync().ConfigureAwait(false);
        await process.WaitForExitAsync().ConfigureAwait(false);
        if (process.ExitCode != 0)
            throw new InvalidOperationException(error.Trim());
        return Parse(json);
    }

    /// <summary>The JSON the GitHub CLI prints for a list of releases, newest first.</summary>
    public static IReadOnlyList<ReleaseEntry> Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        var releases = new List<ReleaseEntry>();
        foreach (JsonElement release in document.RootElement.EnumerateArray())
        {
            DateTimeOffset? publishedAt = release.TryGetProperty("publishedAt", out JsonElement at) && at.ValueKind == JsonValueKind.String && at.TryGetDateTimeOffset(out DateTimeOffset parsed) && parsed.Year > 1 ? parsed : null;
            releases.Add(new ReleaseEntry(release.GetProperty("tagName").GetString() ?? "", release.GetProperty("isDraft").GetBoolean(), release.GetProperty("isLatest").GetBoolean(), publishedAt));
        }
        return releases;
    }

    /// <summary>The version after the highest published one, as release.ps1 would choose it, or 0.1.0 when nothing is published.</summary>
    public static string NextVersion(IEnumerable<ReleaseEntry> releases)
    {
        Version? highest = releases.Where(release => !release.IsDraft).Select(release => release.Version).Where(version => version is not null).Max();
        return highest is null ? "0.1.0" : $"{highest.Major}.{highest.Minor}.{highest.Build + 1}";
    }

    [GeneratedRegex(@"RepoUrl\s*=\s*""https://github\.com/(?<repo>[^/""]+/[^/""]+)""", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RepoUrl();
}
