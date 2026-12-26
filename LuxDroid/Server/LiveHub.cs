// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;
using LuxDroid.Host;
using LuxHPA.Api;
using LuxHPA.Api.Client;

namespace LuxDroid.Server;

/// <summary>
/// The live hub of LuxDSP, reached with the cookies of the API requests. Each start opens its own connection, which
/// reconnects by itself; when the server closes it in another way, a new one starts with the same delays. The events
/// of a connection count only while it is the current one, so that the close of a stopped connection reaches nobody.
/// The messages of the control plane are read whole, or for the state of the control alone, which skips the rest of
/// their JSON. The events come on the threads of the connection.
/// </summary>
public sealed class LiveHub
{
    #region Class fields

    /// <summary>
    /// The client with the address of LuxDSP
    /// </summary>
    private readonly LuxDspClient _client;

    /// <summary>
    /// The cookies of LuxDSP, the session among them
    /// </summary>
    private readonly LuxDspCookies _cookies;

    /// <summary>
    /// The log
    /// </summary>
    private readonly ILogger<LiveHub> _logger;

    /// <summary>
    /// Keeps the reading of the control plane and the current connection in step
    /// </summary>
    private readonly Lock _gate = new Lock();

    /// <summary>
    /// The current connection, the only one whose events count
    /// </summary>
    private HubConnection? _connection;

    /// <summary>
    /// The token of the last start, which <see cref="Wake"/> starts again with
    /// </summary>
    private CancellationToken _running;

    /// <summary>
    /// The messages of the control plane are read whole; otherwise for the state of the control alone
    /// </summary>
    private bool _wholeControl = true;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the hub of the LuxDSP of <paramref name="client"/>
    /// </summary>
    /// <param name="client">The client with the address of LuxDSP</param>
    /// <param name="cookies">The cookies of LuxDSP, the session among them</param>
    /// <param name="logger">The log</param>
    public LiveHub(LuxDspClient client, LuxDspCookies cookies, ILogger<LiveHub> logger)
    {
        this._client = client;
        this._cookies = cookies;
        this._logger = logger;
    }

    #endregion

    #region Events

    /// <summary>
    /// The connection opened, or opened again: the state is to be read again
    /// </summary>
    public event Action? Opened;

    /// <summary>
    /// The connection dropped and is being opened again
    /// </summary>
    public event Action? Interrupted;

    /// <summary>
    /// LuxDSP refused the session
    /// </summary>
    public event Action? Refused;

    /// <summary>
    /// The control plane changed, with its revision, while the messages are read whole
    /// </summary>
    public event Action<ControlSnapshot, ulong>? Changed;

    /// <summary>
    /// The control plane changed, with the state of its control and its revision, while the messages are read for that
    /// state alone
    /// </summary>
    public event Action<ControlState, ulong>? ControlStateSeen;

    /// <summary>
    /// The players of the music server changed, with the revision of the players
    /// </summary>
    public event Action<MusicServerPlayersLive>? PlayersChanged;

    /// <summary>
    /// The followed player changed, with the revision of the players
    /// </summary>
    public event Action<Followed?, ulong>? PlayerChanged;

    #endregion

    #region Public methods

    /// <summary>
    /// Opens a connection to the LuxDSP of the client, in place of the one so far, and retries until it opens
    /// </summary>
    /// <param name="cancellationToken">Stops the retries and the reconnections</param>
    /// <returns>A task that completes once the connection opened, was refused or was replaced</returns>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        HubConnection started;
        HubConnection? previous;

        this._running = cancellationToken;
        started = this.CreateConnection(cancellationToken);
        lock (this._gate)
        {
            this.ListenToControl(started);
            previous = this._connection;
            this._connection = started;
        }
        if (previous is not null)
            await previous.DisposeAsync();

        if (await this.OpenAsync(started, cancellationToken) && this._connection == started)
        {
            this._logger.LogInformation("live connection to LuxDSP open");
            this.Opened?.Invoke();
        }
    }

    /// <summary>
    /// Reads the messages of the control plane whole, raising <see cref="Changed"/>, or for the state of the control
    /// alone, raising <see cref="ControlStateSeen"/>
    /// </summary>
    /// <param name="whole">Whether the messages are read whole</param>
    public void ReadWholeControl(bool whole)
    {
        lock (this._gate)
        {
            if (whole == this._wholeControl)
                return;
            this._wholeControl = whole;
            if (this._connection is not null)
                this.ListenToControl(this._connection);
        }
    }

    /// <summary>
    /// Closes the connection
    /// </summary>
    /// <returns>A task that completes once it is closed</returns>
    public async Task StopAsync()
    {
        HubConnection? stopped = this._connection;
        this._connection = null;
        if (stopped is not null)
            await stopped.DisposeAsync();
    }

    /// <summary>
    /// LuxDSP may be reachable again, as the local network was granted or the app came back to the foreground: a
    /// connection that waits to open starts again now, without the rest of its delay; an open one raises
    /// <see cref="Opened"/>, as the state may have changed meanwhile
    /// </summary>
    public void Wake()
    {
        HubConnectionState? state = this._connection?.State;

        if (state == HubConnectionState.Connected)
        {
            this.Opened?.Invoke();
        }
        else if (state == HubConnectionState.Disconnected && !this._running.IsCancellationRequested)
        {
            _ = this.StartAsync(this._running);
        }
    }

    /// <summary>
    /// The control plane with its revision
    /// </summary>
    /// <param name="cancellationToken">Stops the call</param>
    /// <returns>The control plane</returns>
    public Task<LiveSnapshot> SnapshotAsync(CancellationToken cancellationToken)
    {
        return this.Current.InvokeAsync<LiveSnapshot>("Snapshot", cancellationToken);
    }

    /// <summary>
    /// Follows a player of the music server, or none, and returns its state
    /// </summary>
    /// <param name="playerId">The player to follow; null for none</param>
    /// <param name="cancellationToken">Stops the call</param>
    /// <returns>The state of the player with the revision of the players</returns>
    public Task<FollowedLive> FollowAsync(string? playerId, CancellationToken cancellationToken)
    {
        return this.Current.InvokeAsync<FollowedLive>("Follow", playerId, cancellationToken);
    }

    /// <summary>
    /// The players of the music server
    /// </summary>
    /// <param name="cancellationToken">Stops the call</param>
    /// <returns>The players with their revision</returns>
    public Task<MusicServerPlayersLive> PlayersAsync(CancellationToken cancellationToken)
    {
        return this.Current.InvokeAsync<MusicServerPlayersLive>("Players", cancellationToken);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Creates a connection to the LuxDSP of the client, whose events count while it is the current one: a close that
    /// is not a refusal starts a new connection until <paramref name="cancellationToken"/> stops
    /// </summary>
    /// <param name="cancellationToken">Stops the new connections after a close</param>
    /// <returns>The connection, still closed</returns>
    private HubConnection CreateConnection(CancellationToken cancellationToken)
    {
        Uri hub = new Uri(this._client.Address ?? throw new InvalidOperationException("No LuxDSP address is set"), "hubs/live");
        HubConnection created = new HubConnectionBuilder()
            .WithUrl(hub, options =>
            {
                options.Cookies = this._cookies.Container;
                options.HttpMessageHandlerFactory = handler =>
                {
                    if (handler is HttpClientHandler http)
                        http.ServerCertificateCustomValidationCallback = this._client.Trust.Check;
                    return handler;
                };
                options.WebSocketConfiguration = socket => socket.RemoteCertificateValidationCallback = this._client.Trust.Check;
            })
            .AddJsonProtocol(json => json.PayloadSerializerOptions = ServerJsonContext.Default.Options)
            .WithAutomaticReconnect(new LiveRetryPolicy())
            .Build();

        created.On<Followed?, ulong>("Player", (snapshot, revision) =>
        {
            if (this._connection == created)
                this.PlayerChanged?.Invoke(snapshot, revision);
        });
        created.On<List<MusicServerPlayer>, ulong>("Players", (players, revision) =>
        {
            if (this._connection == created)
                this.PlayersChanged?.Invoke(new MusicServerPlayersLive(players, revision));
        });
        created.Reconnecting += error =>
        {
            if (this._connection == created)
            {
                this._logger.LogInformation("live connection to LuxDSP interrupted, reconnecting: {Error}", error?.Message ?? "closed");
                this.Interrupted?.Invoke();
            }
            return Task.CompletedTask;
        };
        created.Reconnected += _ =>
        {
            if (this._connection == created)
            {
                this._logger.LogInformation("live connection to LuxDSP open again");
                this.Opened?.Invoke();
            }
            return Task.CompletedTask;
        };
        created.Closed += error =>
        {
            if (this._connection != created)
                return Task.CompletedTask;
            if (LiveRetry.IsRefusal(error))
            {
                this._logger.LogWarning("live connection to LuxDSP refused: {Error}", error!.Message);
                this.Refused?.Invoke();
            }
            else if (!cancellationToken.IsCancellationRequested)
            {
                this._logger.LogInformation("live connection to LuxDSP closed, opening it again: {Error}", error?.Message ?? "closed");
                this.Interrupted?.Invoke();
                _ = this.StartAsync(cancellationToken);
            }
            return Task.CompletedTask;
        };
        return created;
    }

    /// <summary>
    /// Opens <paramref name="connection"/>, retrying with the delays of <see cref="LiveRetry"/> while it is the
    /// current one; a refusal raises <see cref="Refused"/>
    /// </summary>
    /// <param name="connection">The connection</param>
    /// <param name="cancellationToken">Stops the retries</param>
    /// <returns>True once the connection opened; false when it was refused or replaced</returns>
    private async Task<bool> OpenAsync(HubConnection connection, CancellationToken cancellationToken)
    {
        for (long attempts = 0; ; attempts++)
        {
            if (this._connection != connection)
                return false;
            try
            {
                await connection.StartAsync(cancellationToken);
                return true;
            }
            catch (Exception error)
            {
                if (LiveRetry.IsRefusal(error))
                {
                    this._logger.LogWarning("live connection to LuxDSP refused: {Error}", error.Message);
                    if (this._connection == connection)
                        this.Refused?.Invoke();
                    return false;
                }
                if (cancellationToken.IsCancellationRequested)
                    throw;
                // The retries go on while LuxDSP is unreachable: the first failure says why
                if (attempts == 0)
                    this._logger.LogInformation("live connection to LuxDSP not open, retrying: {Error}", error.Message);
                await Task.Delay(LiveRetry.Delay(attempts), cancellationToken);
            }
        }
    }

    /// <summary>
    /// Has <paramref name="connection"/> read the messages of the control plane as <see cref="_wholeControl"/> says.
    /// Under <see cref="_gate"/>
    /// </summary>
    /// <param name="connection">The connection</param>
    private void ListenToControl(HubConnection connection)
    {
        connection.Remove("Changed");
        if (this._wholeControl)
        {
            connection.On<ControlSnapshot, ulong>("Changed", (snapshot, revision) =>
            {
                if (this._connection == connection)
                    this.Changed?.Invoke(snapshot, revision);
            });
        }
        else
        {
            connection.On<ControlHeader, ulong>("Changed", (header, revision) =>
            {
                if (this._connection == connection)
                    this.ControlStateSeen?.Invoke(header.Control, revision);
            });
        }
    }

    #endregion

    #region Properties

    /// <summary>
    /// The current connection, for the calls of the hub
    /// </summary>
    private HubConnection Current => this._connection ?? throw new InvalidOperationException("The live hub is not started");

    #endregion
}
