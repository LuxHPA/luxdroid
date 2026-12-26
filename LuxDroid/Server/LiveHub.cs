// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;
using LuxDroid.Host;
using LuxHPA.Api;
using LuxHPA.Api.Live;

namespace LuxDroid.Server;

/// <summary>
/// The live hub of LuxDSP, reached with the cookies of the API requests. The messages of the control plane are read
/// whole, or for the state of the control alone, which skips the rest of their JSON.
/// </summary>
public sealed class LiveHub : LiveConnection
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
        : base(ServerJsonContext.Default.Options, logger)
    {
        this._client = client;
        this._cookies = cookies;
    }

    #endregion

    #region Events

    /// <summary>
    /// The control plane changed, with the state of its control and its revision, while the messages are read for that
    /// state alone
    /// </summary>
    public event Action<ControlState, ulong>? ControlStateSeen;

    #endregion

    #region Public methods

    /// <summary>
    /// Reads the messages of the control plane whole, raising <see cref="LiveConnection.Changed"/>, or for the state of
    /// the control alone, raising <see cref="ControlStateSeen"/>
    /// </summary>
    /// <param name="whole">Whether the messages are read whole</param>
    public void ReadWholeControl(bool whole)
    {
        if (whole == this._wholeControl)
            return;
        this._wholeControl = whole;
        this.ListenToControlAgain();
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override ValueTask<Action<HttpConnectionOptions>> AccessAsync()
    {
        return ValueTask.FromResult<Action<HttpConnectionOptions>>(options =>
        {
            options.Cookies = this._cookies.Container;
            options.HttpMessageHandlerFactory = handler =>
            {
                if (handler is HttpClientHandler http)
                    http.ServerCertificateCustomValidationCallback = this._client.Trust.Check;
                return handler;
            };
            options.WebSocketConfiguration = socket => socket.RemoteCertificateValidationCallback = this._client.Trust.Check;
        });
    }

    /// <summary>
    /// Has <paramref name="connection"/> read the messages of the control plane as <see cref="_wholeControl"/> says
    /// </summary>
    /// <param name="connection">The connection</param>
    protected override void ListenToControl(HubConnection connection)
    {
        if (this._wholeControl)
        {
            base.ListenToControl(connection);
        }
        else
        {
            this.Listen<ControlHeader>(connection, "Changed", (header, revision) => this.ControlStateSeen?.Invoke(header.Control, revision));
        }
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override Uri? Address => this._client.Address;

    #endregion
}
