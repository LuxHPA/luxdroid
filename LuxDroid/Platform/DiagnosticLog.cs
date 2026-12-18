// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Logging;
using LuxHPA.Output;
using LuxHPA.Player.App;
using LuxHPA.Player.Diagnostics;
using System.Collections.Concurrent;
using System.Diagnostics;
using AndroidLog = Android.Util.Log;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;
using LogPriority = Android.Util.LogPriority;

namespace LuxDroid.Platform;

/// <summary>
/// The log of the app: every line of the app and of the player goes to logcat with the tag <c>LuxDroid</c>, and every
/// line of the app and of the output library goes to the player, which sends it to LuxDSP with its own lines under the
/// component <c>droid</c>. While no player runs, the last 512 of these lines wait in memory and reach the next player
/// first, with the time they were written. The lines of the app are written down to debug until the player connects,
/// then down to the level LuxDSP sets. A thread of its own writes the lines, so that logging never waits for logcat or
/// the player.
/// </summary>
public sealed class DiagnosticLog : ILoggerProvider
{
    #region Constants

    /// <summary>
    /// The tag of the lines in logcat
    /// </summary>
    private const string TAG = "LuxDroid";

    /// <summary>
    /// The component of the lines of the app in the log of the player
    /// </summary>
    public const string COMPONENT = "droid";

    /// <summary>
    /// The file an earlier version of the app recorded the log in, deleted at the start with its previous part
    /// </summary>
    private const string OLD_FILE_NAME = "luxdroid-diagnostics.log";

    /// <summary>
    /// Lines waiting for the writer; past them the newest lines are dropped and counted
    /// </summary>
    private const int QUEUE_LINES = 4096;

    /// <summary>
    /// Lines kept for the next player while none runs; past them the oldest go
    /// </summary>
    private const int BACKLOG_LINES = 512;

    #endregion

    #region Class fields

    /// <summary>
    /// The lines waiting for the writer
    /// </summary>
    private readonly BlockingCollection<Entry> _queue = new BlockingCollection<Entry>(QUEUE_LINES);

    /// <summary>
    /// The lines for the player that no player took yet, the oldest first; the writer thread only
    /// </summary>
    private readonly Queue<LogRecord> _backlog = new Queue<LogRecord>(BACKLOG_LINES);

    /// <summary>
    /// The player that runs, which takes the lines
    /// </summary>
    private volatile EmbeddedPlayer? _player;

    /// <summary>
    /// The least important level of the lines of the app, as the integer of its <see cref="LogLevel"/>
    /// </summary>
    private volatile int _level = (int)LogLevel.Debug;

    /// <summary>
    /// The lines dropped since the writer last reported them
    /// </summary>
    private long _dropped;

    #endregion

    #region Constructor

    /// <summary>
    /// Starts the writer thread and takes the lines of the output library
    /// </summary>
    public DiagnosticLog()
    {
        string old = Path.Combine(Android.App.Application.Context.FilesDir!.AbsolutePath, OLD_FILE_NAME);

        File.Delete(old);
        File.Delete(old + ".1");
        new Thread(this.RunWriter) { IsBackground = true, Name = "luxdroid-log" }.Start();
        this.FollowOutputLibrary();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Logs <paramref name="text"/> of <paramref name="target"/> at <paramref name="level"/>, to logcat and to the
    /// player, when the level is written. Any thread; it never waits
    /// </summary>
    /// <param name="target">Who wrote the line</param>
    /// <param name="level">How important the line is</param>
    /// <param name="text">The line</param>
    public void Write(string target, LogLevel level, string text)
    {
        if (this.Enabled(level))
            this.Queue(new Entry(DateTimeOffset.UtcNow, Stopwatch.GetTimestamp(), level, target, text, true, true));
    }

    /// <summary>
    /// Logs a line of the player to logcat only: the player keeps its lines itself. Any thread; it never waits
    /// </summary>
    /// <param name="target">Who wrote the line</param>
    /// <param name="level">How important the line is</param>
    /// <param name="text">The line</param>
    public void WriteLogcat(string target, LogLevel level, string text)
    {
        this.Queue(new Entry(DateTimeOffset.UtcNow, Stopwatch.GetTimestamp(), level, target, text, true, false));
    }

    /// <summary>
    /// Makes <paramref name="player"/> the player that takes the lines, or none with null
    /// </summary>
    /// <param name="player">The player that runs; null once it stops</param>
    public void Attach(EmbeddedPlayer? player)
    {
        this._player = player;
    }

    /// <summary>
    /// Writes the lines of the app down to <paramref name="level"/>, the level LuxDSP set for the player. Any thread;
    /// it never waits
    /// </summary>
    /// <param name="level">The level of the player</param>
    public void SetLevel(LuxHPA.Output.LogLevel level)
    {
        this._level = (int)Level(level);
    }

    /// <summary>
    /// Takes the lines of the output library up to debug, for the player. The library writes its lines to logcat
    /// itself, with the same tag. The library has one handler for the process, which a running player takes for
    /// itself: once it stops, the app takes it back with this call
    /// </summary>
    public void FollowOutputLibrary()
    {
        NativeOutput.SetEventHandler(
            outputEvent =>
            {
                if (outputEvent is not LogLine line)
                    return;
                // The line names its module, as the target of the line: the log shows it once
                string prefix = line.Function + ": ";
                this.Queue(new Entry(
                    line.Time, Stopwatch.GetTimestamp(), Level(line.Level), line.Function,
                    line.Message.StartsWith(prefix, StringComparison.Ordinal) ? line.Message.Substring(prefix.Length) : line.Message,
                    false, true));
            },
            LuxHPA.Output.LogLevel.Debug);
    }

    /// <summary>
    /// The level of the log of the app for a level of the output library or of the player
    /// </summary>
    /// <param name="level">The level of the library</param>
    /// <returns>The level of the app</returns>
    public static LogLevel Level(LuxHPA.Output.LogLevel level)
    {
        return level switch
        {
            LuxHPA.Output.LogLevel.Error => LogLevel.Error,
            LuxHPA.Output.LogLevel.Warn => LogLevel.Warning,
            LuxHPA.Output.LogLevel.Info => LogLevel.Information,
            _ => LogLevel.Debug,
        };
    }

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName)
    {
        return new Logger(this, categoryName.Substring(categoryName.LastIndexOf('.') + 1));
    }

    /// <summary>
    /// Stops the writer once it has written every line
    /// </summary>
    public void Dispose()
    {
        this._queue.CompleteAdding();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Whether lines of the app at <paramref name="level"/> are written
    /// </summary>
    /// <param name="level">How important the line is</param>
    /// <returns>True when the line is written</returns>
    private bool Enabled(LogLevel level)
    {
        return level != LogLevel.None && (int)level >= this._level;
    }

    /// <summary>
    /// Hands <paramref name="entry"/> to the writer, or counts it when the queue is full
    /// </summary>
    /// <param name="entry">The line</param>
    private void Queue(Entry entry)
    {
        if (!this._queue.TryAdd(entry))
            Interlocked.Increment(ref this._dropped);
    }

    /// <summary>
    /// The body of the writer thread
    /// </summary>
    private void RunWriter()
    {
        foreach (Entry entry in this._queue.GetConsumingEnumerable())
        {
            long lost = Interlocked.Exchange(ref this._dropped, 0);

            if (lost > 0)
                this.Emit(entry with { Level = LogLevel.Warning, Target = "luxdroid", Text = $"{lost} log lines dropped", ToLogcat = true, ToPlayer = true });
            this.Emit(entry);
        }
    }

    /// <summary>
    /// Writes <paramref name="entry"/> to logcat and hands it to the player, or keeps it for the next player
    /// </summary>
    /// <param name="entry">The line</param>
    private void Emit(Entry entry)
    {
        if (entry.ToLogcat)
        {
            LogPriority priority = entry.Level switch
            {
                LogLevel.Trace => LogPriority.Verbose,
                LogLevel.Debug => LogPriority.Debug,
                LogLevel.Information => LogPriority.Info,
                LogLevel.Warning => LogPriority.Warn,
                _ => LogPriority.Error,
            };
            AndroidLog.WriteLine(priority, TAG, $"{entry.Target}: {entry.Text}");
        }
        if (!entry.ToPlayer)
            return;

        LogRecord record = new LogRecord(
            entry.Time.LocalDateTime,
            entry.Timestamp,
            COMPONENT,
            entry.Level switch
            {
                LogLevel.Trace or LogLevel.Debug => LuxHPA.Output.LogLevel.Debug,
                LogLevel.Information => LuxHPA.Output.LogLevel.Info,
                LogLevel.Warning => LuxHPA.Output.LogLevel.Warn,
                _ => LuxHPA.Output.LogLevel.Error,
            },
            string.Empty,
            0,
            $"{entry.Target}: {entry.Text}");
        EmbeddedPlayer? player = this._player;

        // The lines kept go first, in order; the player waits while its log is full, which only this thread can bear
        while (player is not null && this._backlog.Count > 0 && player.Write(this._backlog.Peek()))
            this._backlog.Dequeue();
        if (player is not null && this._backlog.Count == 0 && player.Write(record))
            return;
        if (this._backlog.Count == BACKLOG_LINES)
            this._backlog.Dequeue();
        this._backlog.Enqueue(record);
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// A line waiting for the writer
    /// </summary>
    /// <param name="Time">When the line was logged</param>
    /// <param name="Timestamp">The same moment as a <see cref="Stopwatch"/> timestamp, from which the player times it</param>
    /// <param name="Level">How important the line is</param>
    /// <param name="Target">Who wrote the line</param>
    /// <param name="Text">The line</param>
    /// <param name="ToLogcat">The line goes to logcat</param>
    /// <param name="ToPlayer">The line goes to the player</param>
    private readonly record struct Entry(
        DateTimeOffset Time, long Timestamp, LogLevel Level, string Target, string Text, bool ToLogcat, bool ToPlayer);

    /// <summary>
    /// The logger of a category of the app, named by the last part of the category
    /// </summary>
    private sealed class Logger : ILogger
    {
        /// <summary>
        /// The diagnostic log the lines go to
        /// </summary>
        private readonly DiagnosticLog _log;

        /// <summary>
        /// The name of the category, which the lines carry as their target
        /// </summary>
        private readonly string _target;

        /// <summary>
        /// Writes the lines of <paramref name="target"/> to <paramref name="log"/>
        /// </summary>
        /// <param name="log">The diagnostic log</param>
        /// <param name="target">The name of the category</param>
        public Logger(DiagnosticLog log, string target)
        {
            this._log = log;
            this._target = target;
        }

        /// <inheritdoc />
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        /// <inheritdoc />
        public bool IsEnabled(LogLevel logLevel)
        {
            return this._log.Enabled(logLevel);
        }

        /// <inheritdoc />
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            string text;

            if (!this.IsEnabled(logLevel))
                return;
            text = formatter(state, exception);
            this._log.Write(this._target, logLevel, exception is null ? text : $"{text}: {exception}");
        }
    }

    #endregion
}
