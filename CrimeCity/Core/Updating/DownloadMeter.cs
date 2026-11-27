using System.Diagnostics;

namespace CrimeCity.Updating;

/// <summary>
/// How much of a download is done and how fast it's going, from the downloader's reports of each file's bytes on disk. Reports come from the downloading thread and readings from the game thread, so both go through one lock.
/// </summary>
public sealed class DownloadMeter
{
    /// <summary>How far back the speed is measured: long enough to smooth over the network's bursts, short enough to follow a real change.</summary>
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(4);

    /// <summary>Samples closer together than this are merged, since a report comes with every block written.</summary>
    private static readonly TimeSpan SampleSpacing = TimeSpan.FromMilliseconds(200);

    private readonly Lock _gate = new();
    private readonly Dictionary<string, long> _received = [];
    private readonly Queue<(long Timestamp, long Bytes)> _samples = new();
    private long _total;

    /// <summary>Starts measuring a download, or a resumed one, expected to come to <paramref name="totalBytes"/>. The speed starts over, so time spent paused doesn't count against it, and bytes already on disk count as downloaded once the downloader reports them.</summary>
    public void Start(long totalBytes)
    {
        lock (_gate)
        {
            _total = totalBytes;
            _received.Clear();
            _samples.Clear();
        }
    }

    /// <summary>For <see cref="ResumableDownloader.BytesProgress"/>: <paramref name="have"/> bytes of the file at <paramref name="url"/> are on disk, of <paramref name="size"/> if known.</summary>
    public void Report(string url, long have, long? size)
    {
        lock (_gate)
        {
            _received[url] = have;
            long received = ReceivedLocked();
            // A fallback from deltas to the full package, or a file bigger than planned, raises the total rather than letting the remaining go below nothing.
            long atLeast = received + Math.Max(0, (size ?? have) - have);
            if (atLeast > _total)
                _total = atLeast;

            long now = Stopwatch.GetTimestamp();
            if (_samples.Count > 0 && Stopwatch.GetElapsedTime(_samples.Last().Timestamp, now) < SampleSpacing)
                return;
            _samples.Enqueue((now, received));
        }
    }

    public long ReceivedBytes
    {
        get { lock (_gate) return ReceivedLocked(); }
    }

    public long TotalBytes
    {
        get { lock (_gate) return _total; }
    }

    public long RemainingBytes
    {
        get { lock (_gate) return Math.Max(0, _total - ReceivedLocked()); }
    }

    /// <summary>
    /// The bytes that arrived over about the last four seconds, divided by the time since the oldest of them, which runs up to now, so a download that stops slows to nothing instead of holding its last speed. Null until there's a second's worth to go on.
    /// </summary>
    public double? BytesPerSecond
    {
        get
        {
            lock (_gate)
            {
                long now = Stopwatch.GetTimestamp();
                while (_samples.Count > 1 && Stopwatch.GetElapsedTime(_samples.Peek().Timestamp, now) > Window)
                    _samples.Dequeue();
                if (_samples.Count == 0)
                    return null;
                var (oldestAt, oldestBytes) = _samples.Peek();
                double seconds = Stopwatch.GetElapsedTime(oldestAt, now).TotalSeconds;
                if (seconds < 1)
                    return null;
                return (ReceivedLocked() - oldestBytes) / seconds;
            }
        }
    }

    /// <summary>The remaining bytes at the current speed, or null while there's no speed to go on.</summary>
    public TimeSpan? TimeLeft => BytesPerSecond is > 0 and double speed ? TimeSpan.FromSeconds(RemainingBytes / speed) : null;

    private long ReceivedLocked()
    {
        long sum = 0;
        foreach (long bytes in _received.Values)
            sum += bytes;
        return sum;
    }
}
