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
using System.Runtime.InteropServices;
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

    /// <summary>
    /// How far, in seconds, the position of the track can be from the one the previous state moves on to, for the new
    /// state to be the same playback going on
    /// </summary>
    private const double PROGRESS_TOLERANCE_SECONDS = 1.0;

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
    /// The revision of the players taken last
    /// </summary>
    private ulong _seenPlayers;

    /// <summary>
    /// Counts the readings of the state: the answer of a reading overtaken by another one is dropped
    /// </summary>
    private int _readings;

    /// <summary>
    /// The hub opened again since the target was last followed: LuxDSP follows a player for each connection, so the
    /// player is followed again also when it is the same, and its state stays until the answer
    /// </summary>
    private bool _followAgain;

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
    private MusicServerPlayersLive? _hubPlayers;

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
    /// <see cref="LiveRetryPolicy"/> before the session opens again
    /// </summary>
    private long _refusals;

    /// <summary>
    /// <see cref="NowPlaying"/> as <see cref="NowPlayingChanged"/> last told it
    /// </summary>
    private Followed? _nowPlaying;

    /// <summary>
    /// <see cref="ReceivedAt"/> of <see cref="_nowPlaying"/>, the time its position is measured from
    /// </summary>
    private long _nowPlayingAt;

    /// <summary>
    /// <see cref="Link"/> and <see cref="Ready"/> as <see cref="LinkChanged"/> last told them
    /// </summary>
    private (ServerLink Link, bool Ready) _toldLink;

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
        hub.ReadWholeControl(visibility.Visible);
        hub.Opened += () => MainThread.BeginInvokeOnMainThread(() =>
        {
            this.Read();
            this._host.RecheckLocalNetwork();
        });
        hub.Interrupted += () => MainThread.BeginInvokeOnMainThread(() =>
        {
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
    /// Raised on the main thread when <see cref="NowPlaying"/> changed, also off the screen; a state that only moves
    /// the playback on, which <see cref="ReceivedAt"/> lets the position follow, raises nothing
    /// </summary>
    public event Action? NowPlayingChanged;

    /// <summary>
    /// Raised on the main thread when <see cref="Link"/> or <see cref="Ready"/> changed, also off the screen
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
    /// <param name="state">The state of the control</param>
    /// <param name="revision">The revision of its control plane</param>
    private void KeepControlState(ControlState state, ulong revision)
    {
        lock (this._hubGate)
            this._hubControlState = new HubControlState(state, revision);
        this.QueueHub();
    }

    /// <summary>
    /// Keeps the players of the hub in place of those not taken yet. A thread of the hub
    /// </summary>
    /// <param name="players">The players with their revision</param>
    private void KeepPlayers(MusicServerPlayersLive players)
    {
        lock (this._hubGate)
            this._hubPlayers = players;
        this.QueueHub();
    }

    /// <summary>
    /// Keeps a state of the followed player of the hub in place of the one not taken yet, with the time it arrived. A
    /// thread of the hub
    /// </summary>
    /// <param name="snapshot">The state; null when the player is not followed</param>
    /// <param name="revision">The revision of the players</param>
    private void KeepFollowed(Followed? snapshot, ulong revision)
    {
        long at = SystemClock.ElapsedRealtime();
        lock (this._hubGate)
            this._hubFollowed = new HubFollowed(snapshot, revision, at);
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
    /// their revisions. A state of the control other than the one of the control plane taken last has the whole state
    /// read again.
    /// </summary>
    private void TakeHub()
    {
        HubControl? control;
        HubControlState? controlState;
        MusicServerPlayersLive? players;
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
            && controlState.Value.State != this.Control.Control)
            this.Read();
        if (followed.HasValue && players is not null && followed.Value.Revision < players.Revision)
        {
            changed |= this.TakeFollowed(followed.Value.Snapshot, followed.Value.Revision, followed.Value.At);
            followed = null;
        }
        if (players is not null)
            changed |= this.TakePlayers(players);
        if (followed.HasValue)
            changed |= this.TakeFollowed(followed.Value.Snapshot, followed.Value.Revision, followed.Value.At);
        if (changed)
            this.Raise();
    }

    /// <summary>
    /// Tells the change of the state: to the media session when <see cref="NowPlaying"/> changed other than by the
    /// progress of the playback since it was last told, as <see cref="Progressed"/> measures it, and when the link
    /// changed; to the pages while one is on the screen, and once a page is back otherwise
    /// </summary>
    private void Raise()
    {
        Followed? nowPlaying = this.NowPlaying;

        if (!ReferenceEquals(nowPlaying, this._nowPlaying)
            && (nowPlaying is null || this._nowPlaying is null || !Progressed(this._nowPlaying, (this.ReceivedAt - this._nowPlayingAt) / 1000.0, nowPlaying)))
        {
            this._nowPlaying = nowPlaying;
            this._nowPlayingAt = this.ReceivedAt;
            this.NowPlayingChanged?.Invoke();
        }
        if (this._toldLink != (this.Link, this.Ready))
        {
            this._toldLink = (this.Link, this.Ready);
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
        this.Control = null;
        this.Info = null;
        this.MusicServerPlayerId = null;
        this.Current = null;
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
    /// and the target; a failure waits for the next opening. A connection opened again follows the target again, as
    /// LuxDSP follows a player for each connection
    /// </summary>
    private void Read()
    {
        int reading = ++this._readings;
        CancellationToken token = this._run.Token;

        if (this.Link != ServerLink.Live)
            this._followAgain = true;
        this._seenControl = 0;
        this._seenPlayers = 0;
        _ = Task.Run(async () =>
        {
            try
            {
                LiveSnapshot snapshot = await this._hub.SnapshotAsync(token);
                MusicServerPlayersLive players = await this._hub.PlayersAsync(token);
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (reading != this._readings)
                        return;
                    this.Link = ServerLink.Live;
                    this._refusals = 0;
                    this.TakeControl(snapshot.Snapshot, snapshot.Revision);
                    this.TakePlayers(players);
                    this.Raise();
                });
            }
            catch (Exception error)
            {
                if (token.IsCancellationRequested)
                    throw;
                this._logger.LogWarning(error, "state of LuxDSP not read");
            }
        }, token);
    }

    /// <summary>
    /// Takes a control plane newer than the one seen; a control that connected or went reads its capabilities again
    /// </summary>
    /// <param name="snapshot">The control plane</param>
    /// <param name="revision">Its revision</param>
    /// <returns>True when the state changed</returns>
    private bool TakeControl(ControlSnapshot snapshot, ulong revision)
    {
        if (revision <= this._seenControl)
            return false;
        this._seenControl = revision;
        ControlState? before = this.Control?.Control;
        this.Control = snapshot;
        if (snapshot.Control != before || (snapshot.Control == ControlState.Connected && this.Info is null))
            this.ReadInfo();
        return true;
    }

    /// <summary>
    /// Reads the control of the music server
    /// </summary>
    private void ReadInfo()
    {
        int reading = this._readings;
        CancellationToken token = this._run.Token;

        if (this.Control?.Control != ControlState.Connected)
        {
            this.Info = null;
            return;
        }
        _ = Task.Run(async () =>
        {
            try
            {
                ControlInfo info = await this._client.InfoAsync(token);
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (reading != this._readings)
                        return;
                    this.Info = info;
                    this.Raise();
                });
            }
            catch (Exception error)
            {
                if (token.IsCancellationRequested)
                    throw;
                this._logger.LogWarning(error, "control of the music server not read");
            }
        }, token);
    }

    /// <summary>
    /// Takes the players of the music server when newer than those seen, and follows the target among them
    /// </summary>
    /// <param name="players">The players with their revision</param>
    /// <returns>True when the state changed</returns>
    private bool TakePlayers(MusicServerPlayersLive players)
    {
        if (players.Revision <= this._seenPlayers)
            return false;
        this._seenPlayers = players.Revision;
        this.Players = players.Players;
        return this.Follow();
    }

    /// <summary>
    /// Follows the target again once it changed, as the player of the phone is turned on or off, Android Auto projects
    /// the phone or stops, or the settings choose another player; on the hub just opened the reading of the state
    /// follows it
    /// </summary>
    private void Retarget()
    {
        if (this.Link != ServerLink.Live || this.Target == this._followedTarget)
            return;
        this.Follow();
        this.Raise();
    }

    /// <summary>
    /// Follows the player of the music server that is the target, also when it is the same, as
    /// <see cref="_followAgain"/> says
    /// </summary>
    /// <returns>True when the state changed</returns>
    private bool Follow()
    {
        string target = this.Target;
        string? followed = null;
        int reading;
        CancellationToken token;

        this._followedTarget = target;
        foreach (MusicServerPlayer entry in this.Players)
        {
            if (entry.LuxDspPlayerId == target)
            {
                followed = entry.Id;
                break;
            }
        }
        if (followed == this.MusicServerPlayerId && this.Current is not null && !this._followAgain)
            return false;
        if (followed != this.MusicServerPlayerId)
            this.Current = null;
        this.MusicServerPlayerId = followed;
        reading = this._readings;
        token = this._run.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                FollowedLive live = await this._hub.FollowAsync(followed, token);
                long at = SystemClock.ElapsedRealtime();
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (reading != this._readings || followed != this.MusicServerPlayerId)
                        return;
                    this._followAgain = false;
                    if (this.TakeFollowed(live.Snapshot, live.Revision, at))
                        this.Raise();
                });
            }
            catch (Exception error)
            {
                if (token.IsCancellationRequested)
                    throw;
                this._logger.LogWarning(error, "target not followed");
            }
        }, token);
        return true;
    }

    /// <summary>
    /// Takes a state of the followed player newer than the one seen
    /// </summary>
    /// <param name="snapshot">The state; null when the player is not followed</param>
    /// <param name="revision">The revision of the players</param>
    /// <param name="at"><c>SystemClock.ElapsedRealtime</c> when it arrived</param>
    /// <returns>True when the state changed</returns>
    private bool TakeFollowed(Followed? snapshot, ulong revision, long at)
    {
        if ((revision <= this._seenPlayers && this.Current is not null)
            || this.MusicServerPlayerId is null
            || (snapshot is not null && snapshot.Player.Id != this.MusicServerPlayerId))
            return false;
        this._seenPlayers = Math.Max(this._seenPlayers, revision);
        this.Current = snapshot;
        this.ReceivedAt = at;
        return true;
    }

    /// <summary>
    /// Whether <paramref name="next"/> is <paramref name="previous"/> with the playback moved on by
    /// <paramref name="elapsed"/>: the same player, track and queue, the position where the previous one leads within
    /// <see cref="PROGRESS_TOLERANCE_SECONDS"/>, and the remaining time of the queue whatever it is
    /// </summary>
    /// <param name="previous">The state the playback moved on from</param>
    /// <param name="elapsed">The seconds between the arrivals of the two states</param>
    /// <param name="next">The state taken now</param>
    /// <returns>True when only the playback moved on</returns>
    private static bool Progressed(Followed previous, double elapsed, Followed next)
    {
        ControlPlayer before = previous.Player;
        ControlPlayer after = next.Player;
        CurrentTrack? track = previous.NowPlaying;
        CurrentTrack? nextTrack = next.NowPlaying;
        double expected;

        if (before.Id != after.Id || before.Name != after.Name || before.State != after.State || before.Shuffle != after.Shuffle
            || before.Repeat != after.Repeat || before.Radio != after.Radio || !SameItems(before.Commands, after.Commands)
            || before.Volume.Kind != after.Volume.Kind || before.Volume.Value != after.Volume.Value || before.Volume.Muted != after.Volume.Muted
            || !SameItems(before.Volume.Scale, after.Volume.Scale))
            return false;
        if (previous.Queue.Count != next.Queue.Count || previous.Queue.CurrentIndex != next.Queue.CurrentIndex
            || previous.Queue.Version != next.Queue.Version)
            return false;
        if (track is null || nextTrack is null)
            return track is null && nextTrack is null;
        if (track.Line1 != nextTrack.Line1 || track.Line2 != nextTrack.Line2 || track.Line3 != nextTrack.Line3
            || track.Duration != nextTrack.Duration || track.ImageKey != nextTrack.ImageKey || track.Favorite != nextTrack.Favorite
            || track.Ref != nextTrack.Ref || track.AlbumRef != nextTrack.AlbumRef || track.ArtistRef != nextTrack.ArtistRef
            || track.StartsRadio != nextTrack.StartsRadio)
            return false;
        if (track.Position is null || nextTrack.Position is null)
            return track.Position is null && nextTrack.Position is null;
        expected = track.Position.Value + (before.State == PlayState.Playing ? elapsed : 0);
        return Math.Abs(nextTrack.Position.Value - expected) <= PROGRESS_TOLERANCE_SECONDS;
    }

    /// <summary>
    /// Whether two lists hold the same items in the same order
    /// </summary>
    /// <typeparam name="T">The type of the items</typeparam>
    /// <param name="first">The first list</param>
    /// <param name="second">The second list</param>
    /// <returns>True when they hold the same items, or are both null</returns>
    private static bool SameItems<T>(List<T>? first, List<T>? second)
    {
        if (first is null || second is null)
            return first is null && second is null;
        return CollectionsMarshal.AsSpan(first).SequenceEqual(CollectionsMarshal.AsSpan(second), null);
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
    public List<MusicServerPlayer> Players { get; private set; } = new List<MusicServerPlayer>();

    /// <summary>
    /// The control of the music server and what it offers, while one is connected
    /// </summary>
    public ControlInfo? Info { get; private set; }

    /// <summary>
    /// The player of the music server that is <see cref="Target"/>, while the music server lists it
    /// </summary>
    public string? MusicServerPlayerId { get; private set; }

    /// <summary>
    /// The state of <see cref="MusicServerPlayerId"/>, once the music server told it
    /// </summary>
    public Followed? Current { get; private set; }

    /// <summary>
    /// <c>SystemClock.ElapsedRealtime</c> when <see cref="Current"/> arrived, the time of its position
    /// </summary>
    public long ReceivedAt { get; private set; }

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
    public Followed? NowPlaying => this.Ready ? this.Current : null;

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
    /// <param name="State">The state of the control</param>
    /// <param name="Revision">The revision of its control plane</param>
    private readonly record struct HubControlState(ControlState State, ulong Revision);

    /// <summary>
    /// A state of the followed player of the hub not taken yet
    /// </summary>
    /// <param name="Snapshot">The state; null when the player is not followed</param>
    /// <param name="Revision">The revision of the players</param>
    /// <param name="At"><c>SystemClock.ElapsedRealtime</c> when it arrived</param>
    private readonly record struct HubFollowed(Followed? Snapshot, ulong Revision, long At);

    #endregion
}
