// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Logging;
using LuxHPA.Output;
using LuxHPA.Player;
using System.Diagnostics;

namespace LuxDroid.Core;

/// <summary>
/// Where a play test is
/// </summary>
public enum PlayTestStatus
{
    /// <summary>
    /// Nothing has played yet
    /// </summary>
    Idle,

    /// <summary>
    /// The output is opening
    /// </summary>
    Opening,

    /// <summary>
    /// The file plays
    /// </summary>
    Playing,

    /// <summary>
    /// The whole file played
    /// </summary>
    Finished,

    /// <summary>
    /// The user stopped the file
    /// </summary>
    Stopped,

    /// <summary>
    /// The output did not open or failed while playing
    /// </summary>
    Failed,
}

/// <summary>
/// The state of the play test, as the app shows it
/// </summary>
/// <param name="Status">Where the test is</param>
/// <param name="FileId">The file that plays or played last</param>
/// <param name="PositionSeconds">Seconds of the file played; with repeat, within the file</param>
/// <param name="DurationSeconds">Seconds the file lasts</param>
/// <param name="Error">Why the test failed</param>
/// <param name="Verification">What the driver granted, once it is open; at the end, the last one, without the hardware
/// volume</param>
public sealed record PlayTestState(
    PlayTestStatus Status, string? FileId, double PositionSeconds, double DurationSeconds, string? Error,
    Verification? Verification)
{
    #region Properties

    /// <summary>
    /// The state before the first test
    /// </summary>
    public static PlayTestState Idle { get; } = new PlayTestState(PlayTestStatus.Idle, null, 0.0, 0.0, null, null);

    /// <summary>
    /// Times the output ran dry while the file played, in its ring or in the device, once the driver is open
    /// </summary>
    public ulong? Underruns => this.Verification?.Gaps.Underruns;

    #endregion
}

/// <summary>
/// The play test of the raw test files bundled with the app: it plays a file on an output with one of its drivers, once
/// or in a loop, through the Android drivers of the output library, and reports the progress, the underruns and what the
/// driver granted. One file plays at a time; each test runs on a thread of its own, which opens the output and reads its
/// progress, while a second thread writes the ring
/// </summary>
public sealed class PlayTest : IDisposable
{
    #region Static fields

    /// <summary>
    /// How often the fill thread writes the ring: half of the period the library writes at
    /// </summary>
    private static readonly TimeSpan s_fillPeriod = TimeSpan.FromMilliseconds(10);

    /// <summary>
    /// How often the session reads the position and what the driver granted
    /// </summary>
    private static readonly TimeSpan s_pollPeriod = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// An output whose presented frames do not advance for this long has failed
    /// </summary>
    private static readonly TimeSpan s_stallTimeout = TimeSpan.FromSeconds(3);

    #endregion

    #region Class fields

    /// <summary>
    /// Opens an asset of the app for reading
    /// </summary>
    private readonly Func<string, Stream> _openAsset;

    /// <summary>
    /// Where the test logs its sessions
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Guards the session and the state
    /// </summary>
    private readonly Lock _gate = new Lock();

    /// <summary>
    /// The latest test, while it plays or until the next one replaces it
    /// </summary>
    private Session? _session;

    /// <summary>
    /// The state of the latest test
    /// </summary>
    private PlayTestState _state = PlayTestState.Idle;

    #endregion

    #region Constructor

    /// <summary>
    /// A play test of the files that <paramref name="openAsset"/> opens by their asset path, starting from the index
    /// <see cref="TestFile.INDEX_ASSET"/>
    /// </summary>
    /// <param name="openAsset">Opens an asset of the app for reading</param>
    /// <param name="logger">Where the test logs its sessions</param>
    /// <exception cref="FormatException">The index does not parse, or lists a format the test does not read</exception>
    public PlayTest(Func<string, Stream> openAsset, ILogger<PlayTest> logger)
    {
        this._openAsset = openAsset;
        this._logger = logger;
        using (Stream index = openAsset(TestFile.INDEX_ASSET))
        using (MemoryStream content = new MemoryStream())
        {
            index.CopyTo(content);
            this.Files = TestFile.ParseIndex(content.GetBuffer().AsSpan(0, (int)content.Length));
        }
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised on the thread of a test when its output opened and the file starts
    /// </summary>
    public event Action? PlaybackStarted;

    /// <summary>
    /// Raised on the thread of a test when the file that started has stopped playing
    /// </summary>
    public event Action? PlaybackEnded;

    #endregion

    #region Public methods

    /// <summary>
    /// Starts playing <paramref name="file"/> on <paramref name="output"/> with <paramref name="driver"/>, replacing the
    /// test that plays; with <paramref name="repeat"/>, the file plays in a loop until <see cref="Stop"/>. It returns at
    /// once: the test closes the one it replaces, runs <paramref name="prepare"/>, then opens the output, and reports
    /// what fails in <see cref="State"/>.
    /// The output of a USB driver is read only while it is the chosen one of <see cref="AndroidLibrary.Configure"/>
    /// </summary>
    /// <param name="output">The output</param>
    /// <param name="driver">The driver of the output</param>
    /// <param name="file">The test file</param>
    /// <param name="repeat">The file plays in a loop</param>
    /// <param name="prepare">Prepares the output on the thread of the test; the output stays closed when it throws a
    /// <see cref="PlayerException"/></param>
    public void Start(AndroidOutputInfo output, AndroidDriverInfo driver, TestFile file, bool repeat, Action prepare)
    {
        lock (this._gate)
        {
            PlayTestState opening = PlayTestState.Idle with { Status = PlayTestStatus.Opening, FileId = file.Id, DurationSeconds = file.DurationSeconds };
            Session? previous = this._session;

            previous?.Stop();
            this._state = opening;
            this._session = new Session(this, output, driver, file, repeat, prepare, previous, opening);
        }
    }

    /// <summary>
    /// Stops the test that plays, if any. It returns at once: the test closes the output and reports the outcome in
    /// <see cref="State"/>
    /// </summary>
    public void Stop()
    {
        lock (this._gate)
            this._session?.Stop();
    }

    /// <summary>
    /// Sets the hardware volume of the USB DAC the test plays on, in dB. The test applies it, and reports what the DAC
    /// reads back in the hardware volume of <see cref="State"/>
    /// </summary>
    /// <param name="db">The level in dB</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="db"/> is not finite</exception>
    /// <exception cref="InvalidOperationException">No test plays on a USB DAC</exception>
    public void SetHardwareVolume(double db)
    {
        if (!double.IsFinite(db))
            throw new ArgumentOutOfRangeException(nameof(db), db, $"hardware volume of {db} dB");
        lock (this._gate)
        {
            if (this._session is null || !this._session.HoldsUsb)
                throw new InvalidOperationException("no USB playback session holds a device");
            this._session.RequestVolume(db);
        }
    }

    /// <summary>
    /// Mutes or unmutes the USB DAC the test plays on. The test applies it, and reports what the DAC reads back in the
    /// hardware volume of <see cref="State"/>
    /// </summary>
    /// <param name="muted">The DAC mutes</param>
    /// <exception cref="InvalidOperationException">No test plays on a USB DAC</exception>
    public void SetHardwareMute(bool muted)
    {
        lock (this._gate)
        {
            if (this._session is null || !this._session.HoldsUsb)
                throw new InvalidOperationException("no USB playback session holds a device");
            this._session.RequestMute(muted);
        }
    }

    /// <summary>
    /// Stops the test that plays and waits for it to close its output
    /// </summary>
    public void Dispose()
    {
        Session? last;

        lock (this._gate)
        {
            last = this._session;
            this._session = null;
        }
        last?.Stop();
        last?.Join();
    }

    #endregion

    #region Properties

    /// <summary>
    /// The test files
    /// </summary>
    public IReadOnlyList<TestFile> Files { get; }

    /// <summary>
    /// The state of the latest test
    /// </summary>
    public PlayTestState State
    {
        get
        {
            lock (this._gate)
                return this._state;
        }
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// One test: the thread that opens the output, has <see cref="RingFiller"/> write the ring and reads the progress
    /// </summary>
    private sealed class Session
    {
        #region Constants

        /// <summary>
        /// No request of the mute is pending
        /// </summary>
        private const int NO_MUTE = -1;

        #endregion

        #region Class fields

        /// <summary>
        /// The play test, whose state the session reports
        /// </summary>
        private readonly PlayTest _owner;

        /// <summary>
        /// The output
        /// </summary>
        private readonly AndroidOutputInfo _output;

        /// <summary>
        /// The driver of the output
        /// </summary>
        private readonly AndroidDriverInfo _driver;

        /// <summary>
        /// The test file
        /// </summary>
        private readonly TestFile _file;

        /// <summary>
        /// The file plays in a loop
        /// </summary>
        private readonly bool _repeat;

        /// <summary>
        /// Prepares the output before it opens
        /// </summary>
        private readonly Action _prepare;

        /// <summary>
        /// The test this one replaces, which closes its output first
        /// </summary>
        private readonly Session? _previous;

        /// <summary>
        /// The state while the output opens
        /// </summary>
        private readonly PlayTestState _opening;

        /// <summary>
        /// The thread of the test
        /// </summary>
        private readonly Thread _thread;

        /// <summary>
        /// The user asked the test to stop
        /// </summary>
        private volatile bool _stopping;

        /// <summary>
        /// The test plays on the USB driver, whose output is open
        /// </summary>
        private volatile bool _holdsUsb;

        /// <summary>
        /// The mute requested: 1 muted, 0 unmuted, <see cref="NO_MUTE"/> while none is pending
        /// </summary>
        private int _mute = NO_MUTE;

        /// <summary>
        /// The level requested in dB; NaN while none is pending
        /// </summary>
        private double _volume = double.NaN;

        #endregion

        #region Constructor

        /// <summary>
        /// Starts a test that plays <paramref name="file"/> once <paramref name="previous"/> has closed its output, from
        /// the state <paramref name="opening"/>
        /// </summary>
        /// <param name="owner">The play test</param>
        /// <param name="output">The output</param>
        /// <param name="driver">The driver of the output</param>
        /// <param name="file">The test file</param>
        /// <param name="repeat">The file plays in a loop</param>
        /// <param name="prepare">Prepares the output before it opens</param>
        /// <param name="previous">The test it replaces</param>
        /// <param name="opening">The state while the output opens</param>
        public Session(
            PlayTest owner, AndroidOutputInfo output, AndroidDriverInfo driver, TestFile file, bool repeat, Action prepare,
            Session? previous, PlayTestState opening)
        {
            this._owner = owner;
            this._output = output;
            this._driver = driver;
            this._file = file;
            this._repeat = repeat;
            this._prepare = prepare;
            this._previous = previous;
            this._opening = opening;
            this._thread = new Thread(this.Run) { IsBackground = true, Name = "luxdroid-session" };
            this._thread.Start();
        }

        #endregion

        #region Public methods

        /// <summary>
        /// Asks the test to stop
        /// </summary>
        public void Stop()
        {
            this._stopping = true;
        }

        /// <summary>
        /// Waits for the thread of the test
        /// </summary>
        public void Join()
        {
            this._thread.Join();
        }

        /// <summary>
        /// Asks the test to set the hardware volume to <paramref name="db"/>
        /// </summary>
        /// <param name="db">The level in dB</param>
        public void RequestVolume(double db)
        {
            Interlocked.Exchange(ref this._volume, db);
        }

        /// <summary>
        /// Asks the test to mute or unmute the DAC
        /// </summary>
        /// <param name="muted">The DAC mutes</param>
        public void RequestMute(bool muted)
        {
            Volatile.Write(ref this._mute, muted ? 1 : 0);
        }

        #endregion

        #region Private methods

        /// <summary>
        /// The body of the thread: once the test it replaces has closed its output, opens the output, plays the file
        /// until it ends, fails or the user stops it, and reports the outcome
        /// </summary>
        private void Run()
        {
            ILogger logger;
            OpenedOutput? opened;

            if (this._previous is not null)
            {
                this._previous.Join();
                lock (this._owner._gate)
                    this._owner._state = this._opening;
            }
            logger = this._owner._logger;
            try
            {
                opened = this.Open();
                if (opened is null)
                    return;
                using (opened.Output)
                {
                    if (this._stopping)
                    {
                        logger.LogInformation("playback stopped before it started");
                        lock (this._owner._gate)
                            this._owner._state = this._owner._state with { Status = PlayTestStatus.Stopped };
                        return;
                    }
                    this._holdsUsb = this._driver.Backend == Backend.AndroidUsb;
                    this._owner.PlaybackStarted?.Invoke();
                    this.Play(opened);
                }
                this._owner.PlaybackEnded?.Invoke();
            }
            catch (Exception error)
            {
                // A failure of the output while it plays ends the test like any other
                this._holdsUsb = false;
                logger.LogError("playback failed: {Error}", error.Message);
                this._owner.PlaybackEnded?.Invoke();
                lock (this._owner._gate)
                {
                    Verification? last = this._owner._state.Verification;
                    this._owner._state = this._owner._state with
                    {
                        Status = PlayTestStatus.Failed,
                        Error = error is OutputException ? error.Message : $"internal error: {error.Message}",
                        Verification = last is null ? null : last with { HardwareVolume = null },
                    };
                }
            }
        }

        /// <summary>
        /// Prepares the output and opens it in the format that carries the file unchanged, once the driver plays the file
        /// and its asset holds what the index declares. A failure to prepare or to open it fails the test with its reason
        /// </summary>
        /// <returns>The open output, or null when the test failed</returns>
        private OpenedOutput? Open()
        {
            ILogger logger = this._owner._logger;
            bool usb = this._driver.Backend == Backend.AndroidUsb;
            bool builtInDac = this._driver.Backend == Backend.AndroidBuiltInDac;
            AndroidOutput? output = null;
            RingFormat? format = null;
            long openedAt;
            byte[] content;
            OutputConfig config;
            List<RingFormat> candidates;
            List<string> failures;

            logger.LogInformation("play {File} ({Format}) on {Output} with {Driver}", this._file.Id, this._file.Format(), this._output.Id, this._driver.Id);
            openedAt = Stopwatch.GetTimestamp();
            try
            {
                this._prepare();
                // The output library carries stereo frames
                if (this._file.Channels != 2)
                    throw new PlayTestException($"{this._driver.Id} plays stereo only");
                if (!usb && !builtInDac && this._file.Encoding == TestFileEncoding.Dsd)
                    throw new PlayTestException($"DSD is not playable on {this._driver.Id}: it carries PCM only");
                using (Stream asset = this._owner._openAsset(this._file.Asset))
                using (MemoryStream read = new MemoryStream())
                {
                    asset.CopyTo(read);
                    content = read.ToArray();
                }
                this._file.Check(content);
                // The hardware control of a USB DAC holds the volume of a test file: it starts from its lowest step,
                // and the close puts the playback path back as found
                config = new OutputConfig
                {
                    Backend = this._driver.Backend,
                    Device = this._output.Id,
                    Volume = usb ? VolumeMode.Hardware : VolumeMode.Software,
                    AndroidTestFile = usb,
                };
                candidates = RingFormat.Candidates(this._driver, this._file, NativeOutput.Query(config).Supports);
                // USB and the built-in DAC open their one format; the other drivers take the first carrier they open
                failures = new List<string>();
                foreach (RingFormat candidate in candidates)
                {
                    try
                    {
                        output = (AndroidOutput)NativeOutput.Open(config, new OutputRequest(candidate.Rate, candidate.Kind, candidate.Format, 0));
                        format = candidate;
                        break;
                    }
                    catch (OutputException error)
                    {
                        if (usb || builtInDac)
                            throw;
                        failures.Add($"{candidate.Name}: {error.Message}");
                    }
                }
                if (output is null || format is null)
                    throw new PlayTestException($"{this._driver.Id} refused every format: {string.Join("; ", failures)}");
            }
            catch (Exception error)
            {
                if (error is not (OutputException or PlayTestException or PlayerException or FormatException or IOException))
                    throw;
                logger.LogError("play {File} on {Output} failed: {Error}", this._file.Id, this._output.Id, error.Message);
                lock (this._owner._gate)
                    this._owner._state = this._owner._state with { Status = PlayTestStatus.Failed, Error = error.Message };
                return null;
            }
            logger.LogInformation("opened in {Milliseconds} ms", (long)Stopwatch.GetElapsedTime(openedAt).TotalMilliseconds);
            return new OpenedOutput(output, format, content);
        }

        /// <summary>
        /// Plays the file on the open output: fills its ring, starts it, follows the progress until the file ends, fails
        /// or the user stops it, then reports the outcome. The output closes only once nothing writes its ring
        /// </summary>
        /// <param name="opened">The open output</param>
        private void Play(OpenedOutput opened)
        {
            Packing packing = opened.Format.Packing(this._file);
            RingFiller filler = new RingFiller(new FileSource(opened.Content, this._repeat, packing), opened.Output.Ring);
            long startedAt;
            PlayOutcome outcome;

            opened.Output.SetPlaying(true);
            startedAt = Stopwatch.GetTimestamp();
            lock (this._owner._gate)
                this._owner._state = this._owner._state with { Status = PlayTestStatus.Playing };
            filler.Start();
            try
            {
                outcome = this.Follow(opened.Output, packing, filler, startedAt);
            }
            finally
            {
                filler.Stop();
            }
            this._holdsUsb = false;
            this._owner._logger.LogInformation(
                "playback {Status} after {Seconds:F2} s, xruns {Xruns}", outcome.Status,
                Stopwatch.GetElapsedTime(startedAt).TotalSeconds, outcome.Verification?.Gaps.Underruns);
            lock (this._owner._gate)
            {
                this._owner._state = this._owner._state with
                {
                    Status = outcome.Status,
                    Verification = outcome.Verification is null ? null : outcome.Verification with { HardwareVolume = null },
                };
            }
        }

        /// <summary>
        /// Follows the progress of the output that plays: the position, the underruns and what the driver granted go to
        /// the state, the pending hardware volume and mute to the DAC. Once the file has ended the output drains, and the
        /// empty ring ends the test: the output counts underruns only while the file plays
        /// </summary>
        /// <param name="output">The output that plays</param>
        /// <param name="packing">How the file becomes the frames of the ring</param>
        /// <param name="filler">The writer of the ring</param>
        /// <param name="startedAt">When the output started</param>
        /// <returns>How the test ended</returns>
        private PlayOutcome Follow(AndroidOutput output, Packing packing, RingFiller filler, long startedAt)
        {
            ILogger logger = this._owner._logger;
            bool draining = false;
            bool firstFrames = false;
            ulong underruns = 0;
            ulong progressPlayed = 0;
            long progressAt = startedAt;
            Verification? verification = null;

            while (true)
            {
                Thread.Sleep(s_pollPeriod);
                if (filler.FileEnded && !draining)
                {
                    output.SetPlaying(false);
                    draining = true;
                }
                long now = Stopwatch.GetTimestamp();
                OutputState position = output.State;
                // The file is what the output presented beyond the silence the library wrote while the ring was empty
                ulong presented = position.Presented ?? 0;
                ulong played = presented - Math.Min(position.SilencePresented, presented);
                ulong units = played * (ulong)packing.UnitsPerFrame;
                double seconds = this._file.Seconds(units);
                // A USB DAC opens at the first frames, so its failures to open arrive here too
                if (position.Lost != OutputStatus.Ok)
                {
                    string lost = LostReason(output, position.Lost);
                    logger.LogError("playback failed at {Seconds:F2} s: {Error}", seconds, lost);
                    lock (this._owner._gate)
                        this._owner._state = this._owner._state with { Error = lost };
                    return new PlayOutcome(PlayTestStatus.Failed, verification);
                }
                if (played > 0 && !firstFrames)
                {
                    firstFrames = true;
                    logger.LogInformation("first frames played {Milliseconds} ms after start", (long)Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
                }
                this.ApplyHardwareRequests(output);
                // What a USB DAC granted follows its open at the first frames
                try
                {
                    verification = Verification.Parse(output.Verify());
                }
                catch (OutputException error)
                {
                    // A USB DAC that has not opened yet has granted nothing: the verification stays the one read last
                    if (error.Status != OutputStatus.Invalid)
                        throw;
                }
                if (verification?.Gaps.Underruns > underruns)
                {
                    logger.LogWarning(
                        "xruns: {Count} (+{Added}) at {Seconds:F2} s", verification.Gaps.Underruns,
                        verification.Gaps.Underruns - underruns, seconds);
                    underruns = verification.Gaps.Underruns;
                }
                lock (this._owner._gate)
                {
                    this._owner._state = this._owner._state with
                    {
                        PositionSeconds = this._repeat ? seconds % this._file.DurationSeconds : seconds,
                        Verification = verification,
                    };
                }
                if (draining && output.Drained())
                    return new PlayOutcome(PlayTestStatus.Finished, verification);
                if (played != progressPlayed)
                {
                    progressPlayed = played;
                    progressAt = now;
                }
                else if ((this._repeat || units < this._file.Frames) && Stopwatch.GetElapsedTime(progressAt) >= s_stallTimeout)
                {
                    string stalled = $"the output played no frames for {s_stallTimeout.TotalSeconds} s";
                    logger.LogError("playback failed at {Seconds:F2} s: {Error}", seconds, stalled);
                    lock (this._owner._gate)
                        this._owner._state = this._owner._state with { Error = stalled };
                    return new PlayOutcome(PlayTestStatus.Failed, verification);
                }
                if (this._stopping)
                    return new PlayOutcome(PlayTestStatus.Stopped, verification);
            }
        }

        /// <summary>
        /// Applies the hardware volume and the mute the user asked for since the last poll, if any; a DAC that refuses
        /// one is logged and keeps playing
        /// </summary>
        /// <param name="output">The output that plays</param>
        private void ApplyHardwareRequests(AndroidOutput output)
        {
            double level;
            int muted;

            level = Interlocked.Exchange(ref this._volume, double.NaN);
            if (!double.IsNaN(level))
            {
                try
                {
                    output.SetVolumeDb(level);
                }
                catch (OutputException error)
                {
                    this._owner._logger.LogError("hardware volume not set to {Db:F2} dB: {Error}", level, error.Message);
                }
            }
            muted = Interlocked.Exchange(ref this._mute, NO_MUTE);
            if (muted != NO_MUTE)
            {
                try
                {
                    output.SetMute(muted == 1);
                }
                catch (OutputException error)
                {
                    this._owner._logger.LogError("hardware mute not set to {Muted}: {Error}", muted == 1, error.Message);
                }
            }
        }

        /// <summary>
        /// Why the output was lost: the reason the library gives, or else the status
        /// </summary>
        /// <param name="output">The output that was lost</param>
        /// <param name="lost">The status the output was lost with</param>
        /// <returns>The reason</returns>
        private static string LostReason(AndroidOutput output, OutputStatus lost)
        {
            try
            {
                output.ThrowIfLost();
                return lost.ToString();
            }
            catch (OutputException error)
            {
                return error.Message;
            }
        }

        #endregion

        #region Properties

        /// <summary>
        /// The test plays on the USB driver, whose output is open
        /// </summary>
        public bool HoldsUsb => this._holdsUsb;

        #endregion
    }

    /// <summary>
    /// The writer of the ring of an output that plays a test file: a first fill of the whole free ring, then a thread
    /// that does nothing else and allocates nothing, which tops it up until the file ends or the test stops it
    /// </summary>
    private sealed class RingFiller
    {
        #region Class fields

        /// <summary>
        /// The file, packed into frames of the ring
        /// </summary>
        private readonly FileSource _source;

        /// <summary>
        /// The ring of the output
        /// </summary>
        private readonly OutputRing _ring;

        /// <summary>
        /// Bytes of one frame of the ring
        /// </summary>
        private readonly int _frameBytes;

        /// <summary>
        /// The frames packed for the ring, as large as the whole ring
        /// </summary>
        private readonly byte[] _scratch;

        /// <summary>
        /// The thread that tops the ring up
        /// </summary>
        private readonly Thread _thread;

        /// <summary>
        /// The thread stops writing
        /// </summary>
        private volatile bool _over;

        /// <summary>
        /// The whole file is written
        /// </summary>
        private volatile bool _fileEnded;

        #endregion

        #region Constructor

        /// <summary>
        /// A writer of <paramref name="source"/> into <paramref name="ring"/>, which fills the free ring at once
        /// </summary>
        /// <param name="source">The file, packed into frames of the ring</param>
        /// <param name="ring">The ring of the output</param>
        public RingFiller(FileSource source, OutputRing ring)
        {
            Fill written;

            this._source = source;
            this._ring = ring;
            this._frameBytes = (int)ring.FrameBytes;
            this._scratch = new byte[(int)ring.Capacity * this._frameBytes];
            written = this._source.Fill(this._scratch.AsSpan(0, (int)this._ring.Free * this._frameBytes));
            this._ring.Write(this._scratch.AsSpan(0, written.Bytes));
            this._fileEnded = written.End;
            this._thread = new Thread(this.Run) { IsBackground = true, Name = "luxdroid-fill" };
        }

        #endregion

        #region Public methods

        /// <summary>
        /// Starts the thread that tops the ring up
        /// </summary>
        public void Start()
        {
            this._thread.Start();
        }

        /// <summary>
        /// Stops the thread and waits for it: once it returns, nothing writes the ring
        /// </summary>
        public void Stop()
        {
            this._over = true;
            this._thread.Join();
        }

        #endregion

        #region Private methods

        /// <summary>
        /// The body of the thread: tops the ring up every <see cref="s_fillPeriod"/>
        /// </summary>
        private void Run()
        {
            Fill written;

            while (!this._over && !this._fileEnded)
            {
                Thread.Sleep(s_fillPeriod);
                written = this._source.Fill(this._scratch.AsSpan(0, (int)this._ring.Free * this._frameBytes));
                this._ring.Write(this._scratch.AsSpan(0, written.Bytes));
                this._fileEnded = written.End;
            }
        }

        #endregion

        #region Properties

        /// <summary>
        /// The whole file is written
        /// </summary>
        public bool FileEnded => this._fileEnded;

        #endregion
    }

    /// <summary>
    /// The output a test opened, in the format of its ring, with the content of the file
    /// </summary>
    /// <param name="Output">The open output</param>
    /// <param name="Format">What its ring holds</param>
    /// <param name="Content">The content of the file</param>
    private sealed record OpenedOutput(AndroidOutput Output, RingFormat Format, byte[] Content);

    /// <summary>
    /// How a test ended
    /// </summary>
    /// <param name="Status">Finished, stopped or failed</param>
    /// <param name="Verification">What the driver granted, read last</param>
    private sealed record PlayOutcome(PlayTestStatus Status, Verification? Verification);

    #endregion
}
