// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Platform;
using LuxDroid.Server;
using LuxHPA.Output;
using LuxHPA.Player;
using LuxHPA.Player.App;
using LuxHPA.Player.Configuration;
using LuxHPA.Player.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using PlayerPaths = LuxHPA.Protocol.PlayerPaths;
using RejectCode = LuxHPA.Protocol.Messages.RejectCode;

namespace LuxDroid.Playback;

/// <summary>
/// Why the player gave its USB DAC to Android and the other apps
/// </summary>
public enum DacRelease
{
    /// <summary>
    /// A call, or another transient loss of the audio focus
    /// </summary>
    Call,

    /// <summary>
    /// Another app took the audio focus
    /// </summary>
    OtherApp,

    /// <summary>
    /// The user left the app with Home
    /// </summary>
    Home,
}

/// <summary>
/// The LuxDSP player inside the app: the embedded player of LuxHPA.Player on an output of the Android drivers of the
/// output library, with the volume of the phone, the remote whose buttons reach LMS and the release of the USB DAC. One
/// player runs at a time; the lines of the player reach the log of the app.
/// </summary>
public sealed class LuxDroidPlayer
{
    #region Constants

    /// <summary>
    /// The pause button of the Slim Devices remote, <c>768920df</c> in <c>IR/Slim_Devices_Remote.ir</c> of LMS: in the
    /// modes that play, LMS pauses while it plays and resumes while it is paused
    /// </summary>
    private const uint PAUSE_BUTTON = 0x7689_20df;

    /// <summary>
    /// The preferences that keep the identity of the player
    /// </summary>
    private const string IDENTITY_PREFERENCES = "luxdroid-player";

    /// <summary>
    /// The key of the identity of the player in <see cref="IDENTITY_PREFERENCES"/>
    /// </summary>
    private const string IDENTITY_KEY = "playerId";

    #endregion

    #region Class fields

    /// <summary>
    /// The log of the app, which takes the lines of the player
    /// </summary>
    private readonly DiagnosticLog _log;

    /// <summary>
    /// The API of LuxDSP, which gives the session of the connections of the player
    /// </summary>
    private readonly LuxDspClient _client;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// Where the player logs its starts and stops
    /// </summary>
    private readonly ILogger<LuxDroidPlayer> _logger;

    /// <summary>
    /// Where the volume logs its changes
    /// </summary>
    private readonly ILogger<PlayerVolume> _volumeLogger;

    /// <summary>
    /// Serializes the starts, the stops, the releases of the DAC and its returns
    /// </summary>
    private readonly Lock _lifecycle = new Lock();

    /// <summary>
    /// Guards the order of the releases of the DAC and its returns
    /// </summary>
    private readonly Lock _releaseOrder = new Lock();

    /// <summary>
    /// The player that runs or ended on its own, until it is stopped
    /// </summary>
    private EmbeddedPlayer? _player;

    /// <summary>
    /// The remote of <see cref="_player"/>
    /// </summary>
    private EmbedderRemote? _remote;

    /// <summary>
    /// The release of the output of <see cref="_player"/>
    /// </summary>
    private OutputRelease? _release;

    /// <summary>
    /// Why the player gave its USB DAC to Android, until it takes it back; under <see cref="_lifecycle"/>
    /// </summary>
    private DacRelease? _released;

    /// <summary>
    /// The releases of the DAC and its returns, run in order off the caller, since a start or a stop holds
    /// <see cref="_lifecycle"/> while it waits for the threads of the player
    /// </summary>
    private Task _releases = Task.CompletedTask;

    /// <summary>
    /// The output of <see cref="_player"/> is open, as its last change of the stream told; on the output thread of the
    /// player
    /// </summary>
    private bool _outputOpen;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the player, stopped
    /// </summary>
    /// <param name="log">The log of the app, which takes the lines of the player</param>
    /// <param name="client">The API of LuxDSP, which gives the session of the connections of the player</param>
    /// <param name="texts">The texts of the app, which name the driver to LuxDSP</param>
    /// <param name="logger">Where the player logs its starts and stops</param>
    /// <param name="volumeLogger">Where the volume logs its changes</param>
    public LuxDroidPlayer(
        DiagnosticLog log, LuxDspClient client, IStringLocalizer<AppTexts> texts, ILogger<LuxDroidPlayer> logger, ILogger<PlayerVolume> volumeLogger)
    {
        string? identity = Preferences.Default.Get<string?>(IDENTITY_KEY, null, IDENTITY_PREFERENCES);

        this._log = log;
        this._client = client;
        this._texts = texts;
        this._logger = logger;
        this._volumeLogger = volumeLogger;
        if (identity is null)
        {
            // The identity LuxDSP knows the player by: the phone gives apps no stable identity of its own
            identity = "luxdroid-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8));
            Preferences.Default.Set(IDENTITY_KEY, identity, IDENTITY_PREFERENCES);
        }
        this.PlayerId = identity;
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised when the output of the running player opened or closed, and when the player started: <see cref="Stream"/>
    /// tells which. It comes on a thread of the player, which the handler must leave at once.
    /// </summary>
    public event Action? OutputOpenChanged;

    #endregion

    #region Public methods

    /// <summary>
    /// Starts the player of <paramref name="setup"/>. On a driver of Android the output is where Android plays media:
    /// its music volume, which the app lowered to the minimum, attenuates and the player stays at full scale.
    /// </summary>
    /// <param name="setup">What the player runs with</param>
    /// <exception cref="PlayerException">The setup is not valid, or the player did not start</exception>
    public void Start(PlayerSetup setup)
    {
        lock (this._lifecycle)
        {
            VolumePlan plan;
            VolumeSteps steps;
            PlayerVolume volume;
            AppConfig config;
            EmbeddedPlayer started;

            if (this.Running)
                throw new PlayerException("the player is already running");
            if (this._player is not null)
                this._logger.LogInformation("the player had ended: {Ended}", this.Close());
            if (string.IsNullOrWhiteSpace(setup.Name))
                throw new PlayerException("the player needs a name");

            plan = VolumePlan.Of(setup.Driver.Backend, () =>
            {
                try
                {
                    return NativeOutput.Query(new OutputConfig { Backend = Backend.AndroidUsb, Device = setup.Output.Id });
                }
                catch (OutputException error)
                {
                    this._logger.LogWarning("USB DAC {Output} not read: {Error}", setup.Output.Id, error.Message);
                    return null;
                }
            }, setup.HardwareVolume, setup.Output.Id, this._logger);
            steps = new VolumeSteps(setup.VolumeSteps, setup.VolumeMin, setup.VolumeMax, plan.Scale);
            if (plan.Owner == VolumeOwner.Steps)
                this._logger.LogInformation(
                    "volume keys: {Count} steps from volume {Min} to {Max}, on the device scale from {Bottom:F2} dB to {Top:F2} dB",
                    steps.Count, steps.MinVolume, steps.MaxVolume, steps.BottomDb, steps.TopDb);
            this._logger.LogInformation("volume aligned to LMS: {Aligned}", setup.AlignVolume ? "yes" : "no");
            volume = new PlayerVolume(steps, plan, setup.AlignVolume, this._volumeLogger);
            config = this.Configure(setup, plan, volume);
            started = this.Launch(config);

            this._outputOpen = false;
            started.StreamChanged += stream =>
            {
                // The underruns change the stream at the pace of the device: only the open and the close go on
                bool open = stream is not null;

                if (open == this._outputOpen)
                    return;
                this._outputOpen = open;
                this.OutputOpenChanged?.Invoke();
            };
            this._player = started;
            this._log.Attach(started);
            this._remote = config.EmbedderRemote;
            this._release = config.OutputRelease;
            this.Volume = volume;
            this.Setup = setup;
            // The output may have opened before the subscription: the listeners read the stream once more
            this.OutputOpenChanged?.Invoke();
        }
    }

    /// <summary>
    /// Stops the player, if it runs
    /// </summary>
    /// <returns>Why its run failed, if it did; null when it ended cleanly or did not run</returns>
    public string? Stop()
    {
        lock (this._lifecycle)
        {
            string? ended;

            this._released = null;
            this.Setup = null;
            if (this._player is null)
                return null;
            ended = this.Close();
            this._logger.LogInformation("player stopped: {Ended}", ended ?? "ok");
            return ended;
        }
    }

    /// <summary>
    /// Has the running player give its connection to LuxDSP up and resume its session on a new one at once, as after
    /// a change of network
    /// </summary>
    public void Reconnect()
    {
        EmbeddedPlayer? player = this._player;

        if (player is null || player.Finished)
            return;
        this._logger.LogInformation("the network changed: the player reconnects");
        player.Reconnect();
    }

    /// <summary>
    /// Presses the pause button of the remote of the player, which LMS takes without its web interface: it pauses LMS
    /// while it plays and resumes it while it is paused
    /// </summary>
    public void PressPause()
    {
        this._remote?.Press(PAUSE_BUTTON);
    }

    /// <summary>
    /// Releases the output of the player on the USB driver, which gives its DAC to Android, for
    /// <paramref name="reason"/>: the output closes as soon as LMS holds playback, while the player stays connected and
    /// LMS keeps its pause. It returns at once; the releases and the returns run in order.
    /// </summary>
    /// <param name="reason">Why the DAC goes</param>
    public void ReleaseDac(DacRelease reason)
    {
        this.InOrder(() =>
        {
            OutputRelease? output = this._release;

            if (this._released is not null || this.Setup?.Driver.Backend != Backend.AndroidUsb || !this.Running || output is null)
                return;
            this._released = reason;
            this._logger.LogInformation("the player closes its output and gives its USB DAC to Android: {Reason}", reason.ToString().ToLowerInvariant());
            output.Set(true);
        });
    }

    /// <summary>
    /// Takes back the USB DAC the player gave to Android for one of <paramref name="reasons"/>: the output opens again
    /// when LMS plays. It returns at once; the releases and the returns run in order.
    /// </summary>
    /// <param name="reasons">The releases that are over</param>
    public void ReacquireDac(params DacRelease[] reasons)
    {
        this.InOrder(() =>
        {
            DacRelease? released = this._released;

            if (released is null || Array.IndexOf(reasons, released.Value) < 0)
                return;
            this._released = null;
            this._logger.LogInformation("the player takes its USB DAC back: {Reason} over", released.Value.ToString().ToLowerInvariant());
            this._release?.Set(false);
        });
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The configuration of the embedded player of <paramref name="setup"/>, on the Android output of its driver with
    /// <paramref name="volume"/>
    /// </summary>
    /// <param name="setup">What the player runs with</param>
    /// <param name="plan">How the player sets its volume</param>
    /// <param name="volume">The volume of the player</param>
    /// <returns>The configuration</returns>
    private AppConfig Configure(PlayerSetup setup, VolumePlan plan, PlayerVolume volume)
    {
        AppConfig config = new AppConfig
        {
            Output = OutputTarget.Android,
            Access = LuxHPA.Output.Access.Shared,
            RateDelayMs = setup.RateDelayMs,
            OutputBytes = setup.OutputBufferBytes,
            IdleSeconds = setup.IdleSeconds,
            Name = setup.Name,
            // The lanes go to the host and the port of LuxDSP, over TLS when its address is https
            Middleware = new UriBuilder(setup.Server)
            {
                Scheme = setup.Server.Scheme == Uri.UriSchemeHttps ? "wss" : "ws",
                Path = PlayerPaths.Control,
            }.Uri.AbsoluteUri,
            Cookie = this._client.SessionCookieAsync,
            CertificateCheck = this._client.Trust.Check,
            PlayerId = this.PlayerId,
            EmbedderVolume = volume.Embedder,
            DeviceVolumeChanged = volume.DeviceChanged,
            FollowsMusicServer = setup.AlignVolume,
            EmbedderRemote = new EmbedderRemote(),
            OutputRelease = new OutputRelease(),
            OpusDecoders = () => new OpusMediaDecoder(),
        };

        config.Android.Driver = setup.Driver.Backend;
        config.Android.OutputId = setup.Output.Id;
        config.Android.Name = $"LuxDroid · {this._texts.Driver(setup.Driver)}";
        config.Android.MaxRate = setup.MaxRate;
        plan.Configure(config, setup.Dsd, setup.DsdDelayMs);
        // The player and the app log at debug until LuxDSP sets the level of the player
        foreach (LogComponent component in Enum.GetValues<LogComponent>())
            config.Logs[component] = LuxHPA.Output.LogLevel.Debug;
        this._log.SetLevel(LuxHPA.Output.LogLevel.Debug);
        config.LogLevelChanged = this._log.SetLevel;
        this._logger.LogInformation(
            "player {Id} ({Name}) on {Output} with {Driver}, LuxDSP {Address}, audio buffer {Bytes} bytes", this.PlayerId,
            setup.Name, setup.Output.Id, setup.Driver.Id, config.Middleware, setup.OutputBufferBytes);
        return config;
    }

    /// <summary>
    /// Starts the embedded player of <paramref name="config"/> on a thread with the priority of audio, which every
    /// thread of the player inherits, so that a busy phone leaves neither the decoder nor the output without time. Any
    /// failure of the start comes back to the caller, which keeps the process running.
    /// </summary>
    /// <param name="config">The configuration of the player</param>
    /// <returns>The player that runs</returns>
    /// <exception cref="PlayerException">The player did not start</exception>
    private EmbeddedPlayer Launch(AppConfig config)
    {
        EmbeddedPlayer? started = null;
        ExceptionDispatchInfo? failure = null;
        Thread starter = new Thread(() =>
        {
            try
            {
                Android.OS.Process.SetThreadPriority(Android.OS.ThreadPriority.Audio);
            }
            catch (Java.Lang.SecurityException error)
            {
                this._logger.LogWarning("the player keeps the default priority: {Error}", error.Message);
            }
            try
            {
                started = EmbeddedPlayer.Start(config, this.Forward);
            }
            catch (Exception error)
            {
                failure = ExceptionDispatchInfo.Capture(error);
            }
        }) { Name = "luxdroid-player-start" };

        starter.Start();
        starter.Join();
        if (started is null)
        {
            this._log.FollowOutputLibrary();
            failure?.Throw();
            throw new PlayerException("the player did not start");
        }
        return started;
    }

    /// <summary>
    /// Writes a line of the player to logcat. The lines of the app and of the output library come back from the
    /// player too: the app and the library wrote them to logcat already.
    /// </summary>
    /// <param name="record">The line</param>
    private void Forward(LogRecord record)
    {
        if (record.Component == LogRecord.OutputLibrary || record.Component == DiagnosticLog.COMPONENT)
            return;
        this._log.WriteLogcat(
            "luxplayer",
            DiagnosticLog.Level(record.Level),
            string.IsNullOrEmpty(record.Function)
                ? $"{record.Component}: {record.Message}"
                : $"{record.Component}: {record.Function}:{record.Line} {record.Message}");
    }

    /// <summary>
    /// Runs <paramref name="change"/> of the release of the DAC after those queued before it, under
    /// <see cref="_lifecycle"/>, so that it sees the player and its release as one start or stop left them
    /// </summary>
    /// <param name="change">The release or the return</param>
    private void InOrder(Action change)
    {
        lock (this._releaseOrder)
        {
            this._releases = this._releases.ContinueWith(
                _ =>
                {
                    lock (this._lifecycle)
                        change();
                },
                CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }
    }

    /// <summary>
    /// Stops the player that ran, which gives the log of the output library back to the app; under
    /// <see cref="_lifecycle"/>
    /// </summary>
    /// <returns>Why its run failed; null when it ended cleanly</returns>
    private string? Close()
    {
        string? ended = this._player!.Stop();

        this.Rejection = this._player.Rejection;
        this._player = null;
        this._log.Attach(null);
        this._log.SetLevel(LuxHPA.Output.LogLevel.Debug);
        this._remote = null;
        this._release = null;
        this.Volume = null;
        this._log.FollowOutputLibrary();
        return ended;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The identity of the player in LuxDSP, generated at the first run and kept by the app
    /// </summary>
    public string PlayerId { get; }

    /// <summary>
    /// Why LuxDSP refused the player whose run was closed last, when its refusal ended that run
    /// </summary>
    public RejectCode? Rejection { get; private set; }

    /// <summary>
    /// What the player was started with, until <see cref="Stop"/>
    /// </summary>
    public PlayerSetup? Setup { get; private set; }

    /// <summary>
    /// The volume of the player that runs, until <see cref="Stop"/>
    /// </summary>
    public PlayerVolume? Volume { get; private set; }

    /// <summary>
    /// Whether the player runs; it can end on its own, for example when LuxDSP refuses it
    /// </summary>
    public bool Running
    {
        get
        {
            EmbeddedPlayer? player = this._player;
            return player is not null && !player.Finished;
        }
    }

    /// <summary>
    /// Whether the player ended on its own and was not stopped since: <see cref="Stop"/> tells why
    /// </summary>
    public bool Ended
    {
        get
        {
            EmbeddedPlayer? player = this._player;
            return player is not null && player.Finished;
        }
    }

    /// <summary>
    /// What the open output of the running player plays, with its underruns; null while no output is open
    /// </summary>
    public PlayerStream? Stream
    {
        get
        {
            EmbeddedPlayer? player = this._player;
            return player is not null && !player.Finished ? player.Stream : null;
        }
    }

    /// <summary>
    /// What the output library opened the open output with, while the player runs
    /// </summary>
    public OpenedOutput? Output
    {
        get
        {
            EmbeddedPlayer? player = this._player;
            return player is not null && !player.Finished ? player.Output : null;
        }
    }

    /// <summary>
    /// Whether the running player is connected to LuxDSP
    /// </summary>
    public bool Connected => this._remote?.Connected == true;

    /// <summary>
    /// The playback of LMS from the commands it sent the player; unknown while no player runs, and on a connection
    /// until LMS sends one
    /// </summary>
    public RemotePlayback Playback => this._remote?.Playback ?? RemotePlayback.Unknown;

    #endregion
}
