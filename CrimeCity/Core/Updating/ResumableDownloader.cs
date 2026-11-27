using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Velopack.Sources;

namespace CrimeCity.Updating;

/// <summary>
/// Velopack's downloader with resuming added. Each file is written to its own partial file in a folder Velopack never cleans, so pausing, a dropped connection or quitting the game leaves the bytes already fetched on disk, and the next attempt asks the server for only the rest.
/// Velopack still checks every finished file against the checksum in the release, so a resume that went wrong can't install a broken package; it's caught there and the file is fetched again from scratch.
/// </summary>
/// <param name="partialDirectory">Where partial files are kept between attempts.</param>
/// <param name="stallTimeout">How long a request may go without receiving a byte before it's dropped and retried; 30 seconds unless a test wants it shorter.</param>
public sealed class ResumableDownloader(string partialDirectory, TimeSpan? stallTimeout = null) : HttpClientFileDownloader
{
    /// <summary>How many times one file is attempted before the download fails. Each attempt resumes where the last stopped, so these only run out when the network is down for minutes.</summary>
    private const int MaxAttempts = 8;

    /// <summary>How long a request may go without receiving a byte before it's dropped and retried. A stalled connection otherwise hangs for as long as the operating system lets it.</summary>
    private readonly TimeSpan _stallTimeout = stallTimeout ?? TimeSpan.FromSeconds(30);

    /// <summary>
    /// Called with a file's URL, how many of its bytes are on disk, and its size when the server says, once when a request starts, counting what an earlier attempt or a pause left, and after every block written. On the downloading thread, so it has to be quick and thread-safe.
    /// </summary>
    public Action<string, long, long?>? BytesProgress { get; set; }

    private static readonly TimeSpan MaxBackoff = TimeSpan.FromSeconds(30);

    // Windows' error codes for a full disk, in the low half of an IOException's HResult. Retrying can't help, so these fail at once.
    private const int ErrorDiskFull = 0x70, ErrorHandleDiskFull = 0x27;

    /// <summary>Deletes every partial file, so the next download starts from nothing. For cancelling, as opposed to pausing.</summary>
    public void DiscardPartials()
    {
        if (!Directory.Exists(partialDirectory))
            return;
        foreach (string file in Directory.GetFiles(partialDirectory))
            TryDelete(file);
    }

    /// <summary>Deletes partial files nobody has touched for <paramref name="age"/>, left by a download that was paused and then overtaken by a newer release.</summary>
    public void DiscardPartialsOlderThan(TimeSpan age)
    {
        if (!Directory.Exists(partialDirectory))
            return;
        DateTime cutoff = DateTime.UtcNow - age;
        foreach (string file in Directory.GetFiles(partialDirectory))
        {
            if (File.GetLastWriteTimeUtc(file) < cutoff)
                TryDelete(file);
        }
    }

    public override async Task DownloadFile(string url, string targetFile, Action<int> progress, IDictionary<string, string>? headers, double timeout, CancellationToken cancelToken = default)
    {
        // Checked before anything touches the disk. Velopack falls back to the full package when a delta fails, even when the failure was a pause, and that call has to end here without starting anything.
        cancelToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(partialDirectory);
        string partial = PartialPathFor(url);
        string validatorFile = partial + ".etag";

        // No overall timeout: a large package on a slow line can take longer than any fixed limit, and the stall timeout catches a connection that has actually stopped.
        using HttpClient client = CreateHttpClient(headers, timeout);
        client.Timeout = Timeout.InfiniteTimeSpan;

        for (int attempt = 1; ; attempt++)
        {
            try
            {
                await DownloadOnce(client, url, partial, validatorFile, progress, BytesProgress, _stallTimeout, cancelToken).ConfigureAwait(false);
                // Moved, not copied, so the partial is gone once Velopack has the file. If Velopack then finds the checksum wrong, it deletes the file and the next try starts clean instead of resuming bad bytes.
                File.Move(partial, targetFile, overwrite: true);
                TryDelete(validatorFile);
                progress(100);
                return;
            }
            catch (OperationCanceledException) when (cancelToken.IsCancellationRequested)
            {
                // Paused or cancelled by the player. The partial stays; cancelling deletes it separately.
                throw;
            }
            catch (Exception ex) when (attempt < MaxAttempts && IsTransient(ex))
            {
                TimeSpan wait = TimeSpan.FromSeconds(Math.Min(MaxBackoff.TotalSeconds, Math.Pow(2, attempt - 1)));
                GameLog.Session.Warn($"Update download attempt {attempt} failed, retrying in {wait.TotalSeconds} seconds: {ex.Message}");
                await Task.Delay(wait, cancelToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// One request, resuming from however much of the file is already on disk. The partial's length is read fresh each time rather than carried over, so whatever the last attempt managed to write before it failed is kept.
    /// </summary>
    private static async Task DownloadOnce(HttpClient client, string url, string partial, string validatorFile, Action<int> progress, Action<string, long, long?>? bytesProgress, TimeSpan stallTimeout, CancellationToken cancelToken)
    {
        long have = File.Exists(partial) ? new FileInfo(partial).Length : 0;
        string? validator = have > 0 && File.Exists(validatorFile) ? File.ReadAllText(validatorFile) : null;

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (have > 0 && EntityTagHeaderValue.TryParse(validator, out EntityTagHeaderValue? etag))
        {
            // If-Range makes the server send the rest only if the file still has this ETag, and the whole file otherwise, so a release replaced since the pause can't be spliced onto the old one's first half.
            request.Headers.Range = new RangeHeaderValue(have, null);
            request.Headers.IfRange = new RangeConditionHeaderValue(etag);
        }
        else
        {
            // Bytes with no ETag beside them can't be proven to belong to the file the server has now, so they're thrown away rather than trusted.
            have = 0;
        }

        using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancelToken);
        stall.CancelAfter(stallTimeout);
        using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stall.Token).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
            throw Untrusted(partial, validatorFile, "The partial download runs past the end of the file on the server.");
        response.EnsureSuccessStatusCode();

        bool resuming = response.StatusCode == HttpStatusCode.PartialContent;
        if (resuming)
        {
            if (response.Content.Headers.ContentRange?.From != have)
                throw Untrusted(partial, validatorFile, "The server resumed from a different place than asked.");
            // Checked here as well as asked for with If-Range, because not every server honours If-Range: GitHub's asset storage sends the rest of whatever it has now, whatever ETag it's given.
            if (response.Headers.ETag?.ToString() != validator)
                throw Untrusted(partial, validatorFile, "The file on the server changed since the partial download was saved.");
        }
        else
        {
            have = 0;
        }
        long? total = resuming ? response.Content.Headers.ContentRange?.Length : response.Content.Headers.ContentLength;
        bytesProgress?.Invoke(url, have, total);

        // The ETag is written before any bytes, so every byte on disk has the validator it came with beside it.
        if (response.Headers.ETag is { IsWeak: false } newTag)
            File.WriteAllText(validatorFile, newTag.ToString());
        else
            TryDelete(validatorFile);

        await using (var file = new FileStream(partial, resuming ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        await using (Stream body = await response.Content.ReadAsStreamAsync(stall.Token).ConfigureAwait(false))
        {
            byte[] buffer = new byte[81920];
            int lastPercent = -1;
            while (true)
            {
                stall.CancelAfter(stallTimeout);
                int read = await body.ReadAsync(buffer, stall.Token).ConfigureAwait(false);
                if (read == 0)
                    break;
                await file.WriteAsync(buffer.AsMemory(0, read), cancelToken).ConfigureAwait(false);
                have += read;
                bytesProgress?.Invoke(url, have, total);
                if (total is long size && size > 0)
                {
                    int percent = (int)(have * 100 / size);
                    if (percent != lastPercent)
                    {
                        lastPercent = percent;
                        // 100 is only said once the file is safely in place.
                        progress(Math.Min(percent, 99));
                    }
                }
            }
        }

        if (total is long expected && have != expected)
            throw new IOException($"The download ended at {have} of {expected} bytes.");
    }

    /// <summary>
    /// True for a failure that trying again might fix: the network dropping, a stall, the server erroring or asking us to slow down, or a resume the server couldn't honour. A full disk and a missing file aren't.
    /// </summary>
    private static bool IsTransient(Exception ex) => ex switch
    {
        HttpRequestException { StatusCode: null } => true,
        HttpRequestException { StatusCode: HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests } => true,
        HttpRequestException { StatusCode: { } status } => (int)status >= 500,
        IOException io => (io.HResult & 0xFFFF) is not (ErrorDiskFull or ErrorHandleDiskFull),
        // A stall: the linked token fired while the player's didn't, which the caller has already ruled out.
        OperationCanceledException => true,
        _ => false,
    };

    /// <summary>Throws away a partial file whose bytes can't be trusted to belong to the file on the server, and gives the error that sends the next attempt to start it over.</summary>
    private static IOException Untrusted(string partial, string validatorFile, string why)
    {
        TryDelete(partial);
        TryDelete(validatorFile);
        return new IOException(why);
    }

    /// <summary>Velopack asks for each release file by a URL that's stable for that file, so a hash of it names the partial: the same file always resumes from the same place.</summary>
    private string PartialPathFor(string url)
    {
        string name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url)))[..32];
        return Path.Combine(partialDirectory, name + ".part");
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
