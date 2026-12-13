using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxHPA.Output;
using System.Collections.Concurrent;
using System.Text;
using AndroidLog = Android.Util.Log;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;
using LogPriority = Android.Util.LogPriority;

namespace LuxDroid.Platform;

/// <summary>
/// The log of the app: every line of the app, of the player and of the output library goes to logcat with the tag
/// <c>LuxDroid</c> and, while the diagnostic log is recorded, to a file the user can export to report how the phone
/// behaves. A thread of its own writes the lines, so that logging never waits for logcat or the file. The file takes
/// at most 10 MB: past half of it, the file becomes the previous part, replacing the one before, and a new file starts,
/// so the oldest lines go.
/// </summary>
public sealed class DiagnosticLog : ILoggerProvider
{
    #region Constants

    /// <summary>
    /// The tag of the lines in logcat
    /// </summary>
    private const string TAG = "LuxDroid";

    /// <summary>
    /// The name of the file of the diagnostic log in the private storage of the app
    /// </summary>
    private const string FILE_NAME = "luxdroid-diagnostics.log";

    /// <summary>
    /// The most the diagnostic log takes on the phone, its previous part included
    /// </summary>
    private const long MAX_BYTES = 10 * 1024 * 1024;

    /// <summary>
    /// Lines waiting for the writer; past them the newest lines are dropped and counted
    /// </summary>
    private const int QUEUE_LINES = 4096;

    #endregion

    #region Static fields

    /// <summary>
    /// The longest a stop or an export waits for the lines logged before it
    /// </summary>
    private static readonly TimeSpan s_flushTimeout = TimeSpan.FromSeconds(2);

    #endregion

    #region Class fields

    /// <summary>
    /// The file of the diagnostic log; its previous part has the suffix <c>.1</c>
    /// </summary>
    private readonly string _path = Path.Combine(Android.App.Application.Context.FilesDir!.AbsolutePath, FILE_NAME);

    /// <summary>
    /// The lines waiting for the writer
    /// </summary>
    private readonly BlockingCollection<Entry> _queue = new BlockingCollection<Entry>(QUEUE_LINES);

    /// <summary>
    /// Guards <see cref="_file"/> and <see cref="_fileBytes"/>
    /// </summary>
    private readonly Lock _fileGate = new Lock();

    /// <summary>
    /// The file, while recording
    /// </summary>
    private StreamWriter? _file;

    /// <summary>
    /// The bytes written to <see cref="_file"/>
    /// </summary>
    private long _fileBytes;

    /// <summary>
    /// The lines logged now go to the file
    /// </summary>
    private volatile bool _recording;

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
        new Thread(this.RunWriter) { IsBackground = true, Name = "luxdroid-log" }.Start();
        this.FollowOutputLibrary();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Starts a new diagnostic log, replacing the previous one and its previous part, and writes to it the whole state
    /// of the output library: the device, every output with its specifications and the drivers that reach it, and the
    /// audio policy
    /// </summary>
    /// <exception cref="IOException">The file could not be created</exception>
    public void Start()
    {
        lock (this._fileGate)
        {
            File.Delete(this._path + ".1");
            this._file = new StreamWriter(this._path, false, new UTF8Encoding(false));
            this._fileBytes = 0;
            this._recording = true;
        }
        this.Write("luxdroid", LogLevel.Information, $"diagnostic log started: {AndroidLibrary.Version()}");
        AndroidLibrary.Dump();
    }

    /// <summary>
    /// Stops recording, after every line logged so far has reached the file, which stays available for export
    /// </summary>
    public void Stop()
    {
        this.Write("luxdroid", LogLevel.Information, "diagnostic log stopped");
        this.Flush();
        this._recording = false;
        lock (this._fileGate)
        {
            this._file?.Dispose();
            this._file = null;
        }
    }

    /// <summary>
    /// Copies the diagnostic log, with every line logged so far, to <paramref name="output"/>: the previous part, then
    /// the file
    /// </summary>
    /// <param name="output">Where the log goes</param>
    public void Export(Stream output)
    {
        string[] parts = new string[] { this._path + ".1", this._path };
        FileStream?[] inputs = new FileStream?[parts.Length];
        long[] lengths = new long[parts.Length];
        byte[] buffer = new byte[81920];

        this.Flush();
        try
        {
            // The parts are opened and measured together, so that they are the same log: an open part keeps its lines
            // also when the writer replaces it, and the copy leaves the writer free
            lock (this._fileGate)
            {
                this._file?.Flush();
                for (int index = 0; index < parts.Length; index++)
                {
                    if (!File.Exists(parts[index]))
                        continue;
                    inputs[index] = File.OpenRead(parts[index]);
                    lengths[index] = inputs[index]!.Length;
                }
            }
            for (int index = 0; index < parts.Length; index++)
            {
                long left = lengths[index];
                int read = 1;
                while (left > 0 && read > 0)
                {
                    read = inputs[index]!.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
                    output.Write(buffer, 0, read);
                    left -= read;
                }
            }
        }
        finally
        {
            foreach (FileStream? input in inputs)
                input?.Dispose();
        }
    }

    /// <summary>
    /// Logs <paramref name="text"/> of <paramref name="target"/> at <paramref name="level"/>. Any thread; it never
    /// waits
    /// </summary>
    /// <param name="target">Who wrote the line</param>
    /// <param name="level">How important the line is</param>
    /// <param name="text">The line</param>
    public void Write(string target, LogLevel level, string text)
    {
        if (!this._queue.TryAdd(new Entry(DateTimeOffset.UtcNow, level, target, text, true, this._recording, null)))
            Interlocked.Increment(ref this._dropped);
    }

    /// <summary>
    /// Logs a line of the output library, <paramref name="text"/> of <paramref name="target"/> at
    /// <paramref name="level"/>, to the file only, while recording: the library writes its lines to logcat itself,
    /// with the same tag. Any thread; it never waits
    /// </summary>
    /// <param name="target">Who wrote the line</param>
    /// <param name="level">How important the line is</param>
    /// <param name="text">The line</param>
    public void WriteOutputLibrary(string target, LogLevel level, string text)
    {
        if (!this._recording)
            return;
        if (!this._queue.TryAdd(new Entry(DateTimeOffset.UtcNow, level, target, text, false, true, null)))
            Interlocked.Increment(ref this._dropped);
    }

    /// <summary>
    /// Takes the lines of the output library up to debug. The library has one handler for the process, which a running
    /// player takes for itself: once it stops, the app takes it back with this call
    /// </summary>
    public void FollowOutputLibrary()
    {
        NativeOutput.SetEventHandler(
            outputEvent =>
            {
                string prefix;

                if (!this._recording || outputEvent is not LogLine line)
                    return;
                // The line names its module, as the target of the line: the file shows it once
                prefix = line.Function + ": ";
                this.WriteOutputLibrary(
                    line.Function, Level(line.Level), line.Message.StartsWith(prefix, StringComparison.Ordinal) ? line.Message.Substring(prefix.Length) : line.Message);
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
            LuxHPA.Output.LogLevel.Warn => LogLevel.Warning,
            LuxHPA.Output.LogLevel.Info => LogLevel.Information,
            LuxHPA.Output.LogLevel.Debug => LogLevel.Debug,
            _ => LogLevel.Trace,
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
    /// Waits until the writer has handled every line logged so far, for at most <see cref="s_flushTimeout"/>: the
    /// callers run on the main thread
    /// </summary>
    private void Flush()
    {
        // Left undisposed: the writer sets it also after a wait that timed out
        ManualResetEventSlim handled = new ManualResetEventSlim();
        if (this._queue.TryAdd(new Entry(default, LogLevel.None, "", "", false, false, handled), s_flushTimeout))
            handled.Wait(s_flushTimeout);
    }

    /// <summary>
    /// The body of the writer thread
    /// </summary>
    private void RunWriter()
    {
        foreach (Entry entry in this._queue.GetConsumingEnumerable())
        {
            long lost;

            if (entry.Handled is not null)
            {
                entry.Handled.Set();
                continue;
            }
            lost = Interlocked.Exchange(ref this._dropped, 0);
            if (lost > 0)
                this.Emit(new Entry(entry.Time, LogLevel.Warning, "luxdroid", $"{lost} log lines dropped", true, entry.ToFile, null));
            this.Emit(entry);
        }
    }

    /// <summary>
    /// Writes <paramref name="entry"/> to logcat and, when it was logged while recording, to the file
    /// </summary>
    /// <param name="entry">The line</param>
    private void Emit(Entry entry)
    {
        LogPriority priority;
        string name;
        string text = $"{entry.Target}: {entry.Text}";

        switch (entry.Level)
        {
            case LogLevel.Trace:
                priority = LogPriority.Verbose;
                name = "TRACE";
                break;
            case LogLevel.Debug:
                priority = LogPriority.Debug;
                name = "DEBUG";
                break;
            case LogLevel.Information:
                priority = LogPriority.Info;
                name = "INFO";
                break;
            case LogLevel.Warning:
                priority = LogPriority.Warn;
                name = "WARN";
                break;
            default:
                priority = LogPriority.Error;
                name = "ERROR";
                break;
        }
        if (entry.ToLogcat)
            AndroidLog.WriteLine(priority, TAG, text);
        if (entry.ToFile)
            this.Append($"{entry.Time.ToUnixTimeSeconds()}.{entry.Time.Millisecond:000} {name,-5} {text}\n");
    }

    /// <summary>
    /// Appends <paramref name="line"/> to the file, while recording: past half of <see cref="MAX_BYTES"/> the file
    /// becomes the previous part and a new file starts. A write that fails stops the recording, and the lines go on to
    /// logcat only.
    /// </summary>
    /// <param name="line">The line, with its end</param>
    private void Append(string line)
    {
        lock (this._fileGate)
        {
            if (this._file is null)
                return;
            try
            {
                if (this._fileBytes >= MAX_BYTES / 2)
                {
                    // The file becomes the previous part and a new file starts
                    this._file.Dispose();
                    File.Move(this._path, this._path + ".1", true);
                    this._file = new StreamWriter(this._path, false, new UTF8Encoding(false));
                    this._fileBytes = 0;
                }
                this._fileBytes += Encoding.UTF8.GetByteCount(line);
                this._file.Write(line);
            }
            catch (Exception error)
            {
                StreamWriter? failed;

                if (error is not IOException && error is not UnauthorizedAccessException)
                    throw;
                // A file that missed a line is not complete: the recording stops, and the writer goes on with logcat
                AndroidLog.WriteLine(LogPriority.Error, TAG, $"luxdroid: diagnostic log stopped: {error.Message}");
                this._recording = false;
                failed = this._file;
                this._file = null;
                try
                {
                    failed?.Dispose();
                }
                catch (IOException)
                {
                    // The file is given up: the lines it still buffered fail as the one before did
                }
            }
        }
    }

    #endregion

    #region Properties

    /// <summary>
    /// Whether the diagnostic log is being recorded
    /// </summary>
    public bool IsRecording => this._recording;

    /// <summary>
    /// Whether there is a diagnostic log to export
    /// </summary>
    public bool HasLog => File.Exists(this._path);

    #endregion

    #region Nested classes

    /// <summary>
    /// A line waiting for the writer, or with <paramref name="Handled"/> a mark that the writer sets once it reaches it
    /// </summary>
    /// <param name="Time">When the line was logged</param>
    /// <param name="Level">How important the line is</param>
    /// <param name="Target">Who wrote the line</param>
    /// <param name="Text">The line</param>
    /// <param name="ToLogcat">The line goes to logcat</param>
    /// <param name="ToFile">The line was logged while recording</param>
    /// <param name="Handled">The mark of a flush; null for a line</param>
    private readonly record struct Entry(
        DateTimeOffset Time, LogLevel Level, string Target, string Text, bool ToLogcat, bool ToFile, ManualResetEventSlim? Handled);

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
            return logLevel != LogLevel.None;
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
