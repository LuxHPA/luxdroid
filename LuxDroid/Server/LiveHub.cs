// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.Extensions.Logging;
using LuxDroid.Host;
using LuxHPA.Api.Live;

namespace LuxDroid.Server;

/// <summary>
/// The live hub of LuxDSP, reached with the cookies of the API requests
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

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the hub of the LuxDSP of <paramref name="client"/>
    /// </summary>
    /// <param name="client">The client with the address of LuxDSP</param>
    /// <param name="cookies">The cookies of LuxDSP, the session among them</param>
    /// <param name="logger">The log</param>
    public LiveHub(LuxDspClient client, LuxDspCookies cookies, ILogger<LiveHub> logger)
        : base(LiveJsonContext.Messages, logger)
    {
        this._client = client;
        this._cookies = cookies;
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

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override Uri? Address => this._client.Address;

    #endregion
}
