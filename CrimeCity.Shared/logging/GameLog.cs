using System.Diagnostics;
using System.Globalization;
using ZeroLog;
using ZeroLog.Appenders;
using ZeroLog.Configuration;
using ZeroLog.Formatting;

namespace CrimeCity.Shared.Logging;

/// <summary>
/// The game's event log: things that happen, such as maps loading and errors, one line each. Anything that happens every step belongs in a counter, not here.
/// Logging copies its arguments into a pooled message and returns; ZeroLog formats and writes on its own thread, so a call allocates nothing and never waits. If the pool runs out, the message is dropped and the drop is written to the file instead.
/// </summary>
public static class GameLog
{
    public static readonly Log Session = LogManager.GetLogger("Session");
    public static readonly Log World = LogManager.GetLogger("World");

    /// <summary>How many session files of each process are kept; older ones are deleted at start-up.</summary>
    private const int KeptSessions = 50;

    private static readonly CountingAppender _counter = new();
    private static long _startedAt;

    /// <summary>Starts logging to <c>{processName}-{yyyyMMdd-HHmmss}.log</c> in <paramref name="directory"/>, or a logs folder beside the executable, with warnings and errors also on the console. Loggers fetched before this call start writing once it runs.</summary>
    public static void Initialize(string processName, string? directory = null)
    {
        directory ??= Path.Combine(AppContext.BaseDirectory, "logs");
        DeleteOldSessions(directory, processName);
        _startedAt = Stopwatch.GetTimestamp();

        LogManager.Initialize(new ZeroLogConfiguration
        {
            LogMessageBufferSize = 512,
            RootLogger =
            {
                Level = LogLevel.Info,
                LogMessagePoolExhaustionStrategy = LogMessagePoolExhaustionStrategy.DropLogMessageAndNotifyAppenders,
                Appenders =
                {
                    new SessionFileAppender(directory, processName, DateTime.Now),
                    new AppenderConfiguration(new ConsoleAppender()) { Level = LogLevel.Warn },
                    new AppenderConfiguration(_counter) { Level = LogLevel.Warn },
                },
            },
        });

        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
    }

    /// <summary>Logs how long the session ran and how many warnings and errors it had, then writes out everything still queued and closes the file. Without it, the last lines before exit are lost.</summary>
    public static void Shutdown()
    {
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;

        LogManager.Flush();
        Session.Info($"Session ended after {Stopwatch.GetElapsedTime(_startedAt).TotalMinutes:F1} minutes. Warnings: {_counter.Warnings}, errors: {_counter.Errors}.");
        LogManager.Shutdown();
    }

    private static void OnUnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
            Session.Fatal("Unhandled exception", exception);
        LogManager.Shutdown();
    }

    private static void DeleteOldSessions(string directory, string processName)
    {
        if (!Directory.Exists(directory))
            return;

        string[] files = Directory.GetFiles(directory, $"{processName}-*.log");
        Array.Sort(files, StringComparer.Ordinal);
        for (int i = 0; i < files.Length - (KeptSessions - 1); i++)
        {
            try { File.Delete(files[i]); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>
    /// One file per session, named by when the session started rather than by date, so a session never splits at midnight. The full date is written once as a header, and each line carries only the time of day.
    /// </summary>
    private sealed class SessionFileAppender : DateAndSizeRollingFileAppender
    {
        private readonly string _processName;
        private readonly DateTime _started;
        private readonly string _stamp;

        public SessionFileAppender(string directory, string processName, DateTime started)
            : base(directory)
        {
            _processName = processName;
            _started = started;
            _stamp = started.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            Formatter = new DefaultFormatter(@"%{localTime:hh\:mm\:ss\.fff} %{level:pad} %{logger:7} ");
        }

        protected override string GetFileName(DateOnly date, int number)
            => number == 0 ? $"{_processName}-{_stamp}.log" : $"{_processName}-{_stamp}-{number}.log";

        protected override void FileOpened()
            => Stream!.Write(Encoding.GetBytes($"{_processName} session started {_started.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}{Environment.NewLine}"));
    }

    /// <summary>Counts warnings and errors for the closing summary. It runs on ZeroLog's thread, so the counts are written with interlocked increments and read after a flush.</summary>
    private sealed class CountingAppender : Appender
    {
        private int _warnings;
        private int _errors;

        public int Warnings => Volatile.Read(ref _warnings);
        public int Errors => Volatile.Read(ref _errors);

        public override void WriteMessage(LoggedMessage message)
        {
            if (message.Level == LogLevel.Warn)
                Interlocked.Increment(ref _warnings);
            else if (message.Level >= LogLevel.Error)
                Interlocked.Increment(ref _errors);
        }
    }
}
