// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.OS;
using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxDroid.Platform;
using LuxDroid.Playback;
using LuxDroid.Settings;
using LuxHPA.Api;
using LuxHPA.Api.Client;
using LuxHPA.Api.Live;
using SourceSettings = LuxDroid.Settings.SourceSettings;

namespace LuxDroid.Server;

/// <summary>
/// How the app reaches the LuxDSP of the settings
/// </summary>
public enum ServerLink
{
    /// <summary>
    /// No LuxDSP is set: the first run is ahead
    /// </summary>
    NoSource,

    /// <summary>
    /// The session and the hub are opening
    /// </summary>
    Connecting,

    /// <summary>
    /// LuxDSP does not answer; the app retries
    /// </summary>
    Unreachable,

    /// <summary>
    /// LuxDSP does not answer and is on the local network, which the app may not reach without its permission; the app
    /// retries
    /// </summary>
    LocalNetworkNeeded,

    /// <summary>
    /// LuxDSP asks for the sign-in of the user, through the proxy
    /// </summary>
    LoginNeeded,

    /// <summary>
    /// The hub is open
    /// </summary>
    Live,

    /// <summary>
    /// The hub dropped and is opening again
    /// </summary>
    Reconnecting,
}

/// <summary>
/// LuxDSP as the phone sees it: one session and one hub for the whole app, the control plane with the LuxDSP players,
/// the control of the music server and the player of the music server the app controls, followed on the hub: the one
/// LuxDSP names with the id of the target, on LMS and on Roon alike. The target is the player of the phone, or the
/// player of the settings while the user stopped the player of the phone and Android Auto does not project it. The
/// state changes on the main thread only. The pages follow <see cref="Changed"/>, raised once per change while a page is on the screen;
/// the media session follows <see cref="NowPlayingChanged"/>, raised also off the screen. Off the screen the hub reads
/// the control plane for the state of its control alone, and the whole state is read again once a page is back.
/// </summary>
public sealed class PhoneServer
{
    #region Constants

    /// <summary>
    /// The shortest time between two takings of the messages of the hub, in milliseconds
    /// </summary>
    private const long HUB_PERIOD_MS = 250;

    #endregion

    #region Class fields

    /// <summary>
    /// The settings, with the LuxDSP to reach
    /// </summary>
    private readonly AppSettingsStore _settings;

    /// <summary>
    /// The HTTP API of LuxDSP
    /// </summary>
    private readonly LuxDspClient _client;

    /// <summary>
    /// The live hub of LuxDSP
    /// </summary>
    private readonly LiveHub _hub;

    /// <summary>
    /// The player of the music server the hub follows, used on the main thread
    /// </summary>
    private readonly FollowedPlayer _followed;

    /// <summary>
    /// The LuxDSP player of the phone
    /// </summary>
    private readonly LuxDroidPlayer _player;

    /// <summary>
    /// The host of the player, which starts it again after a sign-in, asks for the local network and checks again the
    /// start that waited for it
    /// </summary>
    private readonly LuxDroidHost _host;

    /// <summary>
    /// Tells when a page of the app is on the screen
    /// </summary>
    private readonly AppVisibility _visibility;

    /// <summary>
    /// The log
    /// </summary>
    private readonly ILogger<PhoneServer> _logger;

    /// <summary>
    /// The handler of the main thread, where the messages of the hub are taken
    /// </summary>
    private readonly Handler _main = new Handler(Looper.MainLooper!);

    /// <summary>
    /// Takes the messages of the hub kept so far, on the main thread
    /// </summary>
    private readonly Java.Lang.Runnable _takeHub;

    /// <summary>
    /// Guards the messages of the hub not taken yet
    /// </summary>
    private readonly Lock _hubGate = new Lock();

    /// <summary>
    /// Stops the session, the hub and the readings of the current source
    /// </summary>
    private CancellationTokenSource _run = new CancellationTokenSource();

    /// <summary>
    /// The source the state belongs to
    /// </summary>
    private SourceSettings _source;

    /// <summary>
    /// The revision of the control plane taken last
    /// </summary>
    private ulong _seenControl;

    /// <summary>
    /// Counts the readings of the state: a reading overtaken by another one, or by a hub that dropped, ends
    /// </summary>
    private int _readings;

    /// <summary>
    /// Counts the readings of the control of the music server: a reading overtaken by another one ends
    /// </summary>
    private int _infoReadings;

    /// <summary>
    /// The LuxDSP player <see cref="MusicServerPlayerId"/> was looked for last
    /// </summary>
    private string? _followedTarget;

    /// <summary>
    /// The latest control plane of the hub not taken yet; of a burst only the last one
    /// </summary>
    private HubControl? _hubControl;

    /// <summary>
    /// The latest state of the control of the hub not taken yet, while the hub reads the control plane for it alone
    /// </summary>
    private HubControlState? _hubControlState;

    /// <summary>
    /// The latest players of the hub not taken yet
    /// </summary>
    private PlayerListLive? _hubPlayers;

    /// <summary>
    /// The latest state of the followed player not taken yet, with the time it arrived
    /// </summary>
    private HubFollowed? _hubFollowed;

    /// <summary>
    /// A taking of the messages of the hub is on its way to the main thread
    /// </summary>
    private bool _hubQueued;

    /// <summary>
    /// The state changed while no page was on the screen: <see cref="Changed"/> is raised once a page is back
    /// </summary>
    private bool _changedOffScreen;

    /// <summary>
    /// <see cref="SignInNeeded"/> was raised since the session last opened
    /// </summary>
    private bool _signInAsked;

    /// <summary>
    /// The sessions in a row LuxDSP refused right after they opened: each one waits the delay of
    /// <see cref="LiveRetry"/> before the session opens again
    /// </summary>
    private long _refusals;

    /// <summary>
    /// <see cref="NowPlaying"/> as <see cref="NowPlayingChanged"/> last told it
    /// </summary>
    private PlayerSnapshot? _nowPlaying;

    /// <summary>
    /// <see cref="ReceivedAt"/> of <see cref="_nowPlaying"/>, the time its position is measured from
    /// </summary>
    private long _nowPlayingAt;

    /// <summary>
    /// <see cref="Link"/>, <see cref="Ready"/> and <see cref="Info"/> as <see cref="LinkChanged"/> last told them
    /// </summary>
    private (ServerLink Link, bool Ready, ControlInfo? Info) _toldLink;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the state of the LuxDSP of the settings; <see cref="Start"/> opens it
    /// </summary>
    /// <param name="settings">The settings, with the LuxDSP to reach</param>
    /// <param name="client">The HTTP API of LuxDSP</param>
    /// <param name="hub">The live hub of LuxDSP</param>
    /// <param name="player">The LuxDSP player of the phone</param>
    /// <param name="host">The host, which tells when the local network was granted, asks for it, checks again the start
    /// that waited for it and starts the player after a sign-in</param>
    /// <param name="visibility">Tells when a page of the app is on the screen</param>
    /// <param name="logger">The log</param>
    public PhoneServer(
        AppSettingsStore settings, LuxDspClient client, LiveHub hub, LuxDroidPlayer player, LuxDroidHost host, AppVisibility visibility,
        ILogger<PhoneServer> logger)
    {
        this._settings = settings;
        this._client = client;
        this._hub = hub;
        this._player = player;
        this._host = host;
        this._visibility = visibility;
        this._logger = logger;
        this._source = settings.Source;
        this._takeHub = new Java.Lang.Runnable(this.TakeHub);
        this._followed = new FollowedPlayer(hub, MainThread.BeginInvokeOnMainThread, SystemClock.ElapsedRealtime, logger);
        this._followed.Answered += this.Raise;
        this._followed.TrackFailed += title =>
        {
            if (this._visibility.Visible)
                this.TrackFailed?.Invoke(title);
        };
        hub.ReadWholeControl(visibility.Visible);
        hub.Opened += () => MainThread.BeginInvokeOnMainThread(() =>
        {
            this.Read();
            this._host.RecheckLocalNetwork();
        });
        hub.Interrupted += () => MainThread.BeginInvokeOnMainThread(() =>
        {
            this._readings++;
            if (this.Link != ServerLink.Live)
                return;
            this.Link = ServerLink.Reconnecting;
            this.Raise();
        });
        hub.Refused += () => MainThread.BeginInvokeOnMainThread(() =>
        {
            this._refusals++;
            this.Restart();
        });
        hub.Changed += this.KeepControl;
        hub.ControlStateSeen += this.KeepControlState;
        hub.PlayersChanged += this.KeepPlayers;
        hub.PlayerChanged += this.KeepFollowed;
        settings.Changed += () => MainThread.BeginInvokeOnMainThread(() =>
        {
            if (this._settings.Source == this._source)
            {
                this.Retarget();
                return;
            }
            this._source = this._settings.Source;
            this._client.TakeAddress();
            this._refusals = 0;
            this.Restart();
        });
        host.StateChanged += () => MainThread.BeginInvokeOnMainThread(this.Retarget);
        host.OutputsChanged += () => MainThread.BeginInvokeOnMainThread(this.Retarget);
        host.LocalNetworkGranted += this.Wake;
        visibility.Changed += this.OnVisibilityChanged;
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised on the main thread when anything of the state changed while a page is on the screen, and once a page is
    /// back after changes made off the screen
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Raised on the main thread once each time LuxDSP starts asking for the sign-in of the user, as soon as a page is on
    /// the screen; after that the user signs in from the state of the phone
    /// </summary>
    public event Action? SignInNeeded;

    /// <summary>
    /// Raised on the main thread when the target could not play a track while a page is on the screen, with the title of
    /// the track
    /// </summary>
    public event Action<string>? TrackFailed;

    /// <summary>
    /// Raised on the main thread when <see cref="NowPlaying"/> changed, also off the screen; a state that only moves
    /// the playback on, which <see cref="ReceivedAt"/> lets the position follow, raises nothing
    /// </summary>
    public event Action? NowPlayingChanged;

    /// <summary>
    /// Raised on the main thread when <see cref="Link"/>, <see cref="Ready"/> or <see cref="Info"/> changed, also off the
    /// screen: the control of the music server arrives after the link, and without a player of the phone nothing else tells it
    /// </summary>
    public event Action? LinkChanged;

    #endregion

    #region Public methods

    /// <summary>
    /// Opens the session and the hub of the LuxDSP of the settings
    /// </summary>
    public void Start()
    {
        if (this._settings.Source.Chosen)
        {
            this.Link = ServerLink.Connecting;
            _ = this.RunAsync(this._run.Token);
        }
    }

    /// <summary>
    /// LuxDSP may be reachable now: an unreachable one, or one that waited for the local network now granted, is tried
    /// again at once, an open hub reads the state again; the player that waited for the local network checks the wait
    /// again
    /// </summary>
    public void Wake()
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (this.Link == ServerLink.Unreachable
                || (this.Link == ServerLink.LocalNetworkNeeded
                    && Android.App.Application.Context.CheckSelfPermission(LuxDroidHost.LOCAL_NETWORK) == Android.Content.PM.Permission.Granted))
            {
                this.Restart();
            }
            else
            {
                this._hub.Wake();
            }
            this._host.RecheckLocalNetwork();
        });
    }

    /// <summary>
    /// Signs the user in through the proxy; once LuxDSP takes the sign-in, everything opens again on the new session,
    /// the player too when it ended on the refusal of the old one
    /// </summary>
    /// <param name="password">The password of LuxDSP</param>
    /// <param name="code">The code of the second factor</param>
    /// <returns>How it went</returns>
    public async Task<LoginOutcome> SignInAsync(string password, string code)
    {
        LoginOutcome outcome = await this._client.LoginAsync(password, code, this._run.Token);

        if (outcome == LoginOutcome.Open)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                this.Restart();
                this._host.SignedIn();
            });
        }
        return outcome;
    }

    /// <summary>
    /// Sends a command to the player of the music server the app controls
    /// </summary>
    /// <param name="command">The command</param>
    /// <returns>A task that fails when the command was not carried out</returns>
    public Task SendAsync(PlayerCommand command)
    {
        string playerId = this.MusicServerPlayerId ?? throw new InvalidOperationException("The music server does not list the target");
        this._logger.LogDebug("command {Command}", command);
        return this._client.CommandAsync(playerId, command, this._run.Token);
    }

    /// <summary>
    /// Whether a request about the music failed because LuxDSP does not answer it, or because the music server does not
    /// list the target
    /// </summary>
    /// <param name="error">The failure</param>
    /// <returns>True for a failure the page tells; a request the page stopped looks the same</returns>
    public static bool IsUnavailable(Exception error) => SessionClient.IsUnanswered(error) || error is InvalidOperationException;

    #endregion

    #region Private methods

    /// <summary>
    /// Keeps a control plane of the hub in place of the one not taken yet. A thread of the hub
    /// </summary>
    /// <param name="snapshot">The control plane</param>
    /// <param name="revision">Its revision</param>
    private void KeepControl(ControlSnapshot snapshot, ulong revision)
    {
        lock (this._hubGate)
            this._hubControl = new HubControl(snapshot, revision);
        this.QueueHub();
    }

    /// <summary>
    /// Keeps a state of the control of the hub in place of the one not taken yet. A thread of the hub
    /// </summary>
    /// <param name="header">The state of the control with the revision of the settings</param>
    /// <param name="revision">The revision of its control plane</param>
    private void KeepControlState(ControlHeader header, ulong revision)
    {
        lock (this._hubGate)
            this._hubControlState = new HubControlState(header, revision);
        this.QueueHub();
    }

    /// <summary>
    /// Keeps the players of the hub in place of those not taken yet. A thread of the hub
    /// </summary>
    /// <param name="players">The players with their revision</param>
    private void KeepPlayers(PlayerListLive players)
    {
        lock (this._hubGate)
            this._hubPlayers = players;
        this.QueueHub();
    }

    /// <summary>
    /// Keeps a state of the followed player of the hub in place of the one not taken yet, with the time it arrived. A
    /// thread of the hub
    /// </summary>
    /// <param name="live">The state with the revision of the players</param>
    private void KeepFollowed(PlayerLive live)
    {
        long at = SystemClock.ElapsedRealtime();
        lock (this._hubGate)
            this._hubFollowed = new HubFollowed(live, at);
        this.QueueHub();
    }

    /// <summary>
    /// Has the messages kept taken on the main thread after <see cref="HUB_PERIOD_MS"/>, unless a taking is already on
    /// its way
    /// </summary>
    private void QueueHub()
    {
        lock (this._hubGate)
        {
            if (this._hubQueued)
                return;
            this._hubQueued = true;
        }
        this._main.PostDelayed(this._takeHub, HUB_PERIOD_MS);
    }

    /// <summary>
    /// Takes the messages of the hub kept so far: the control plane, then the player and the players in the order of
    /// their revisions. A state of the control or a revision of the settings other than those of the control plane
    /// taken last has the whole state read again.
    /// </summary>
    private void TakeHub()
    {
        HubControl? control;
        HubControlState? controlState;
        PlayerListLive? players;
        HubFollowed? followed;
        bool changed = false;

        lock (this._hubGate)
        {
            control = this._hubControl;
            controlState = this._hubControlState;
            players = this._hubPlayers;
            followed = this._hubFollowed;
            this._hubControl = null;
            this._hubControlState = null;
            this._hubPlayers = null;
            this._hubFollowed = null;
            this._hubQueued = false;
        }
        if (control.HasValue)
            changed |= this.TakeControl(control.Value.Snapshot, control.Value.Revision);
        // Before the first control plane, the reading of the hub just opened brings the state
        if (controlState.HasValue && this.Control is not null && controlState.Value.Revision > this._seenControl
            && (controlState.Value.Header.Control != this.Control.Control
                || controlState.Value.Header.Settings.Revision != this.Control.Settings.Revision))
            this.Read();
        if (followed.HasValue && players is not null && followed.Value.Live.Revision < players.Revision)
        {
            changed |= this._followed.Take(followed.Value.Live, followed.Value.At);
            followed = null;
        }
        if (players is not null)
            changed |= this.TakePlayers(players);
        if (followed.HasValue)
            changed |= this._followed.Take(followed.Value.Live, followed.Value.At);
        if (changed)
            this.Raise();
    }

    /// <summary>
    /// Tells the change of the state: to the media session when <see cref="NowPlaying"/> changed other than by the
    /// progress of the playback since it was last told, as <see cref="TrackProgress.MovedOn"/> measures it, and when the
    /// link changed; to the pages while one is on the screen, and once a page is back otherwise
    /// </summary>
    private void Raise()
    {
        PlayerSnapshot? nowPlaying = this.NowPlaying;

        if (!ReferenceEquals(nowPlaying, this._nowPlaying)
            && (nowPlaying is null || this._nowPlaying is null || !TrackProgress.MovedOn(this._nowPlaying, (this.ReceivedAt - this._nowPlayingAt) / 1000.0, nowPlaying)))
        {
            this._nowPlaying = nowPlaying;
            this._nowPlayingAt = this.ReceivedAt;
            this.NowPlayingChanged?.Invoke();
        }
        if (this._toldLink != (this.Link, this.Ready, this.Info))
        {
            this._toldLink = (this.Link, this.Ready, this.Info);
            this.LinkChanged?.Invoke();
        }
        if (this._visibility.Visible)
        {
            this.Changed?.Invoke();
        }
        else
        {
            this._changedOffScreen = true;
        }
    }

    /// <summary>
    /// A page came on the screen or the last one left it: on the screen the hub reads the control plane whole and the
    /// state is read again, and the pages see the changes made meanwhile
    /// </summary>
    private void OnVisibilityChanged()
    {
        bool visible = this._visibility.Visible;

        this._hub.ReadWholeControl(visible);
        if (!visible)
            return;
        if (this.Link == ServerLink.LoginNeeded && !this._signInAsked)
        {
            this._signInAsked = true;
            this.SignInNeeded?.Invoke();
        }
        this.Wake();
        if (this._changedOffScreen)
        {
            this._changedOffScreen = false;
            this.Changed?.Invoke();
        }
    }

    /// <summary>
    /// Opens everything again, from the session
    /// </summary>
    private void Restart()
    {
        this._run.Cancel();
        this._run = new CancellationTokenSource();
        this._readings++;
        this._infoReadings++;
        this.Control = null;
        this.Info = null;
        this._followed.Clear();
        this.Link = this._settings.Source.Chosen ? ServerLink.Connecting : ServerLink.NoSource;
        this.Raise();
        _ = this._hub.StopAsync();
        this.Start();
    }

    /// <summary>
    /// Opens the session with the delays of the hub until LuxDSP answers, then the hub; after <see cref="_refusals"/>
    /// sessions refused in a row, it first waits the delay of as many attempts. From Android 17, a LuxDSP that
    /// does not answer and is on the local network without its permission waits for it, which the host asks for. At each
    /// attempt the player that waited for the local network checks the wait again
    /// </summary>
    /// <param name="cancellationToken">Stops the attempts</param>
    /// <returns>A task that completes once the hub started, the password was refused or the source changed</returns>
    private async Task RunAsync(CancellationToken cancellationToken)
    {
        Uri server = this._source.Server!;

        try
        {
            await Task.Delay(LiveRetry.Delay(this._refusals), cancellationToken);
        }
        catch (TaskCanceledException)
        {
            return;
        }
        for (long attempts = 0; !cancellationToken.IsCancellationRequested; attempts++)
        {
            SessionOutcome outcome = await this._client.OpenSessionAsync(cancellationToken);
            bool localNetwork = false;

            try
            {
                localNetwork = outcome == SessionOutcome.Unreachable && OperatingSystem.IsAndroidVersionAtLeast(37)
                    && Android.App.Application.Context.CheckSelfPermission(LuxDroidHost.LOCAL_NETWORK) != Android.Content.PM.Permission.Granted
                    && await Task.Run(() => LocalAddress.Is(server, System.Net.Dns.GetHostAddresses));
            }
            catch (Exception error)
            {
                // LuxDSP is then unreachable, and tried again
                this._logger.LogWarning(error, "LuxDSP not checked against the local network");
            }
            if (cancellationToken.IsCancellationRequested)
                return;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                ServerLink previous = this.Link;

                if (cancellationToken.IsCancellationRequested)
                    return;
                if (outcome == SessionOutcome.Open)
                    this._signInAsked = false;
                this.Link = outcome switch
                {
                    SessionOutcome.Open => ServerLink.Connecting,
                    SessionOutcome.LoginNeeded => ServerLink.LoginNeeded,
                    _ => localNetwork ? ServerLink.LocalNetworkNeeded : ServerLink.Unreachable,
                };
                this.Raise();
                // Asked once as the wait starts: a refusal is not asked again at each attempt
                if (this.Link == ServerLink.LocalNetworkNeeded && previous != ServerLink.LocalNetworkNeeded)
                {
                    this._logger.LogInformation("LuxDSP is on the local network: the app waits for its permission");
                    this._host.AskLocalNetwork();
                }
                this._host.RecheckLocalNetwork();
            });
            if (outcome == SessionOutcome.Open)
            {
                await this._hub.StartAsync(cancellationToken);
                return;
            }
            if (outcome == SessionOutcome.LoginNeeded)
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (cancellationToken.IsCancellationRequested || !this._visibility.Visible || this._signInAsked)
                        return;
                    this._signInAsked = true;
                    this.SignInNeeded?.Invoke();
                });
                return;
            }
            try
            {
                await Task.Delay(LiveRetry.Delay(attempts), cancellationToken);
            }
            catch (TaskCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>
    /// Reads the whole state on the hub just opened: the control plane, the control of the music server, its players
    /// and the target, again after a failure while the hub is open. A connection opened again follows the target again,
    /// as LuxDSP follows a player for each connection
    /// </summary>
    private void Read()
    {
        int reading = ++this._readings;
        CancellationToken token = this._run.Token;

        this._followed.ReadAgain(reopened: this.Link != ServerLink.Live);
        this._seenControl = 0;
        this.ReadUntilAnswered("state of LuxDSP", () => reading == Volatile.Read(ref this._readings), async () =>
        {
            LiveSnapshot snapshot = await this._hub.SnapshotAsync(token);
            PlayerListLive players = await this._hub.PlayersAsync(token);
            return () =>
            {
                this.Link = ServerLink.Live;
                this._refusals = 0;
                this.TakeControl(snapshot.Snapshot, snapshot.Revision);
                this.TakePlayers(players);
            };
        });
    }

    /// <summary>
    /// Reads a part of the state off the main thread, again after each failure with the delays of the hub, and takes it
    /// on the main thread while <paramref name="wanted"/>
    /// </summary>
    /// <param name="what">What is read, for the log</param>
    /// <param name="wanted">Whether the reading was not overtaken</param>
    /// <param name="read">Reads the part and returns what takes it</param>
    private void ReadUntilAnswered(string what, Func<bool> wanted, Func<Task<Action>> read)
    {
        CancellationToken token = this._run.Token;

        _ = Task.Run(() => RepeatedReading.RunAsync(
            async () =>
            {
                Action take = await read();
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (!wanted())
                        return;
                    take();
                    this.Raise();
                });
            },
            wanted, LiveRetry.Delay, error => this._logger.LogWarning(error, "{What} not read", what), token), token);
    }

    /// <summary>
    /// Takes a control plane newer than the one seen; a control that connected or went, or that new settings may have
    /// named, reads its capabilities again
    /// </summary>
    /// <param name="snapshot">The control plane</param>
    /// <param name="revision">Its revision</param>
    /// <returns>True when the state changed</returns>
    private bool TakeControl(ControlSnapshot snapshot, ulong revision)
    {
        if (revision <= this._seenControl)
            return false;
        this._seenControl = revision;
        ControlSnapshot? before = this.Control;
        this.Control = snapshot;
        if (snapshot.Control != before?.Control || snapshot.Settings.Revision != before.Settings.Revision
            || (snapshot.Control == ControlState.Connected && this.Info is null))
            this.ReadInfo();
        return true;
    }

    /// <summary>
    /// Reads the control of the music server, again after a failure
    /// </summary>
    private void ReadInfo()
    {
        int reading = ++this._infoReadings;
        CancellationToken token = this._run.Token;

        if (this.Control?.Control != ControlState.Connected)
        {
            this.Info = null;
            return;
        }
        Func<bool> wanted = () => reading == Volatile.Read(ref this._infoReadings);

        this.ReadUntilAnswered("control of the music server", wanted, async () =>
        {
            ControlInfo info = await this._client.InfoAsync(token);
            return () => this.Info = info;
        });
    }

    /// <summary>
    /// Takes the players of the music server when newer than those seen, and follows the target among them
    /// </summary>
    /// <param name="players">The players with their revision</param>
    /// <returns>True when the state changed</returns>
    private bool TakePlayers(PlayerListLive players)
    {
        if (!this._followed.See(players))
            return false;
        this.Players = players.Players;
        return this.Follow();
    }

    /// <summary>
    /// Follows the target again once it changed, as the player of the phone is turned on or off, Android Auto projects
    /// the phone or stops, or the settings choose another player. While the hub is not open the app follows no player,
    /// so that no command reaches the target before, and the reading of the state follows the new one
    /// </summary>
    private void Retarget()
    {
        if (this.Target == this._followedTarget)
            return;
        if (this.Link == ServerLink.Live)
        {
            this.Follow();
        }
        else
        {
            this._followedTarget = this.Target;
            this._followed.Clear();
        }
        this.Raise();
    }

    /// <summary>
    /// Follows the player of the music server that is the target
    /// </summary>
    /// <returns>True when the state changed</returns>
    private bool Follow()
    {
        string target = this.Target;
        string? followed = null;

        this._followedTarget = target;
        foreach (PlayerEntry entry in this.Players)
        {
            if (entry.LuxDspPlayerId == target)
            {
                followed = entry.Id;
                break;
            }
        }
        return this._followed.Follow(followed, this._run.Token);
    }

    #endregion

    #region Properties

    /// <summary>
    /// How the app reaches LuxDSP
    /// </summary>
    public ServerLink Link { get; private set; } = ServerLink.NoSource;

    /// <summary>
    /// The control plane of LuxDSP, while the hub is or was open
    /// </summary>
    public ControlSnapshot? Control { get; private set; }

    /// <summary>
    /// The app controls the player of the settings: the user stopped the player of the phone, Android Auto does not
    /// project the phone and the settings choose a player
    /// </summary>
    public bool Remote => this._host.StoppedByUser && !this._host.OutputList.Car && this._settings.Remote.Chosen;

    /// <summary>
    /// The LuxDSP player the app controls: the player of the settings while <see cref="Remote"/>, the player of the
    /// phone otherwise
    /// </summary>
    public string Target => this.Remote ? this._settings.Remote.PlayerId! : this.PhonePlayerId;

    /// <summary>
    /// The LuxDSP player of the phone
    /// </summary>
    public string PhonePlayerId => this._player.PlayerId;

    /// <summary>
    /// The LuxDSP player of <see cref="Target"/>, while LuxDSP lists it
    /// </summary>
    public PlayerStatus? TargetStatus
    {
        get
        {
            string target = this.Target;

            if (this.Control is null)
                return null;
            foreach (PlayerStatus status in this.Control.Players)
            {
                if (status.Id == target)
                    return status;
            }
            return null;
        }
    }

    /// <summary>
    /// The LuxDSP players the music server lists, as the hub told them last
    /// </summary>
    public List<PlayerEntry> Players { get; private set; } = new List<PlayerEntry>();

    /// <summary>
    /// The control of the music server and what it offers, while one is connected
    /// </summary>
    public ControlInfo? Info { get; private set; }

    /// <summary>
    /// The player of the music server that is <see cref="Target"/>, while the music server lists it
    /// </summary>
    public string? MusicServerPlayerId => this._followed.Id;

    /// <summary>
    /// The state of <see cref="MusicServerPlayerId"/>, once the music server told it
    /// </summary>
    public PlayerSnapshot? Current => this._followed.Current;

    /// <summary>
    /// <c>SystemClock.ElapsedRealtime</c> when <see cref="Current"/> arrived, the time of its position
    /// </summary>
    public long ReceivedAt => this._followed.ReceivedAt;

    /// <summary>
    /// The music server can be browsed and played: the hub is open, the control connected and the music server lists
    /// the target
    /// </summary>
    public bool Ready =>
        (this.Link == ServerLink.Live || this.Link == ServerLink.Reconnecting) && this.Info is not null
        && this.Control?.Control == ControlState.Connected && this.MusicServerPlayerId is not null;

    /// <summary>
    /// The state of the target, while the music server can be browsed and played
    /// </summary>
    public PlayerSnapshot? NowPlaying => this.Ready ? this.Current : null;

    #endregion

    #region Nested types

    /// <summary>
    /// A control plane of the hub not taken yet
    /// </summary>
    /// <param name="Snapshot">The control plane</param>
    /// <param name="Revision">Its revision</param>
    private readonly record struct HubControl(ControlSnapshot Snapshot, ulong Revision);

    /// <summary>
    /// A state of the control of the hub not taken yet
    /// </summary>
    /// <param name="Header">The state of the control with the revision of the settings</param>
    /// <param name="Revision">The revision of its control plane</param>
    private readonly record struct HubControlState(ControlHeader Header, ulong Revision);

    /// <summary>
    /// A state of the followed player of the hub not taken yet
    /// </summary>
    /// <param name="Live">The state with the revision of the players</param>
    /// <param name="At"><c>SystemClock.ElapsedRealtime</c> when it arrived</param>
    private readonly record struct HubFollowed(PlayerLive Live, long At);

    #endregion
}
