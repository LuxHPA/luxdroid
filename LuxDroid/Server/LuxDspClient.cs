// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Logging;
using LuxDroid.Host;
using LuxDroid.Settings;
using LuxHPA.Api;
using LuxHPA.Api.Client;
using LuxHPA.Api.Json;
using System.Net;

namespace LuxDroid.Server;

/// <summary>
/// How the sign-in of the user went
/// </summary>
public enum LoginOutcome
{
    /// <summary>
    /// The session is open
    /// </summary>
    Open,

    /// <summary>
    /// LuxDSP refused the password and the code of the second factor together: one of them is wrong, or the code is
    /// missing or already used
    /// </summary>
    WrongCredentials,

    /// <summary>
    /// LuxDSP takes no sign-in through the proxy: its password and its second factor are not set, or the sign-in closed
    /// after too many wrong attempts and is reopened from home
    /// </summary>
    Unavailable,

    /// <summary>
    /// LuxDSP refuses sign-ins for a while after too many failures
    /// </summary>
    Throttled,

    /// <summary>
    /// LuxDSP did not answer
    /// </summary>
    Unreachable,
}

/// <summary>
/// The HTTP API of the LuxDSP of the settings, with its session. On the home network LuxDSP opens a session without a
/// password; through the proxy the app opens it with its refresh token, kept in the secure storage of the phone, and
/// the user signs in only when LuxDSP takes no refresh token. The cookies are those of the hub, of the player and of
/// the WebView, so one session serves all of them; one opening at a time replaces it, so that a refresh token is never
/// used twice. Requests that change state carry the CSRF token of the session. A new address of the settings takes a new
/// client.
/// </summary>
public sealed class LuxDspClient : SessionClient
{
    #region Constants

    /// <summary>
    /// The milliseconds an image may take to connect, and then between its bytes
    /// </summary>
    private const int IMAGE_TIMEOUT = 5000;

    /// <summary>
    /// The key of the refresh token in the secure storage, kept with the address of LuxDSP it belongs to
    /// </summary>
    private const string REFRESH_KEY = "luxdspRefresh";

    #endregion

    #region Static fields

    /// <summary>
    /// How long LuxDSP has to answer the check of the session: after the network dropped the check may go out on a
    /// connection that is dead, and the connection that follows it opens a new one
    /// </summary>
    private static readonly TimeSpan s_checkTimeout = TimeSpan.FromSeconds(3);

    #endregion

    #region Class fields

    /// <summary>
    /// The settings, with the address of LuxDSP
    /// </summary>
    private readonly AppSettingsStore _settings;

    /// <summary>
    /// The secure storage of the phone, with the refresh token
    /// </summary>
    private readonly ISecureStorage _secureStorage;

    /// <summary>
    /// The cookies of LuxDSP, the session among them
    /// </summary>
    private readonly LuxDspCookies _cookies;

    /// <summary>
    /// The log
    /// </summary>
    private readonly ILogger<LuxDspClient> _logger;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the client of the LuxDSP of the settings
    /// </summary>
    /// <param name="settings">The settings, with the address of LuxDSP</param>
    /// <param name="secureStorage">The secure storage of the phone, with the refresh token</param>
    /// <param name="cookies">The cookies of LuxDSP, the session among them</param>
    /// <param name="trust">Checks the certificate of LuxDSP</param>
    /// <param name="logger">The log</param>
    public LuxDspClient(AppSettingsStore settings, ISecureStorage secureStorage, LuxDspCookies cookies, LuxDspTrust trust, ILogger<LuxDspClient> logger)
        : base(new HttpClient(cookies.CreateHandler(trust)) { BaseAddress = settings.Source.Server }, ApiJsonContext.Tolerant.Options, logger)
    {
        this._settings = settings;
        this._secureStorage = secureStorage;
        this._cookies = cookies;
        this.Trust = trust;
        this._logger = logger;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Takes the address of the settings, when it changed: the session and the refresh token of the old address end
    /// </summary>
    /// <returns>True when the address changed</returns>
    public bool TakeAddress()
    {
        if (this._settings.Source.Server == this.Http.BaseAddress)
            return false;
        this.Http = new HttpClient(this._cookies.CreateHandler(this.Trust)) { BaseAddress = this._settings.Source.Server };
        this.Session = null;
        this._secureStorage.Remove(REFRESH_KEY);
        return true;
    }

    /// <summary>
    /// Signs the user in through the proxy with the password and the code of the second factor, naming the device with
    /// the model of the phone; the refresh token LuxDSP gives is kept before the session is used
    /// </summary>
    /// <param name="password">The password of LuxDSP</param>
    /// <param name="code">The code of the second factor</param>
    /// <param name="cancellationToken">Stops the sign-in</param>
    /// <returns>How it went</returns>
    public async Task<LoginOutcome> LoginAsync(string password, string code, CancellationToken cancellationToken)
    {
        Uri? address = this.Http.BaseAddress;

        if (address is null)
            return LoginOutcome.Unreachable;
        try
        {
            return await this.OpenAloneAsync(async () =>
            {
                AuthSession opened = await this.RequestSessionAsync(
                    "api/auth/login", new LoginRequest(password, code, Microsoft.Maui.Devices.DeviceInfo.Current.Model), cancellationToken);
                // The token is kept before its session is used
                if (opened.RefreshToken is not null)
                    await this._secureStorage.SetAsync(REFRESH_KEY, address.AbsoluteUri + " " + opened.RefreshToken);
                this.Session = opened;
                return LoginOutcome.Open;
            }, cancellationToken);
        }
        catch (ApiException refused)
        {
            return refused switch
            {
                { Status: HttpStatusCode.TooManyRequests } => LoginOutcome.Throttled,
                { Status: HttpStatusCode.Forbidden, Code: "wrong_credentials" } => LoginOutcome.WrongCredentials,
                { Status: HttpStatusCode.Forbidden, Code: "remote_login_unavailable" } => LoginOutcome.Unavailable,
                _ => LoginOutcome.Unreachable,
            };
        }
        catch (Exception error)
        {
            if (!IsUnanswered(error) || cancellationToken.IsCancellationRequested)
                throw;
            this._logger.LogDebug("LuxDSP sign-in not done: {Error}", error.Message);
            return LoginOutcome.Unreachable;
        }
    }

    /// <summary>
    /// The <c>Cookie</c> header of a session LuxDSP takes, for the player and the WebView: the session in the cookies
    /// is checked and, when LuxDSP no longer takes it, opened again without asking the user. A LuxDSP that does not
    /// answer within <see cref="s_checkTimeout"/> leaves the cookies as they are, and the connection that follows
    /// tells it
    /// </summary>
    /// <param name="cancellationToken">Stops the check</param>
    /// <returns>The header; null without an address or without cookies</returns>
    public async ValueTask<string?> SessionCookieAsync(CancellationToken cancellationToken)
    {
        Uri? address = this.Http.BaseAddress;
        AuthSession? session;
        string header;

        if (address is null)
            return null;
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            session = this.Session;
            limit.CancelAfter(s_checkTimeout);
            using HttpResponseMessage check = await this.Http.GetAsync("api/auth/session", limit.Token);
            if (check.StatusCode == HttpStatusCode.Unauthorized)
                await this.RenewAsync(session, cancellationToken);
        }
        catch (Exception error)
        {
            // A request the limit cancels may end with the exception of Java for its connection
            if (!(limit.IsCancellationRequested || IsUnanswered(error)) || cancellationToken.IsCancellationRequested)
                throw;
            this._logger.LogDebug("LuxDSP session not checked: {Error}", error.Message);
        }
        header = this._cookies.Container.GetCookieHeader(address);
        return string.IsNullOrEmpty(header) ? null : header;
    }

    /// <summary>
    /// Writes an image of the music server into <paramref name="file"/> on the side of Java, so that its bytes never
    /// pass through .NET; it returns once the file holds the whole image: at least one byte, and as many as the answer
    /// declares when it declares them
    /// </summary>
    /// <param name="key">The key of the image</param>
    /// <param name="pixels">The side in pixels of the square the image is scaled to fit</param>
    /// <param name="file">The file, replaced when it exists</param>
    /// <exception cref="IOException">LuxDSP does not give the image, or gives it empty or cut</exception>
    public void WriteImage(string key, int pixels, string file)
    {
        using Java.Net.HttpURLConnection connection = this.OpenImage(key, pixels);
        using Stream image = connection.InputStream!;
        long declared = connection.ContentLengthLong;
        long written = Java.Nio.FileNio.Files.Copy(image, Java.Nio.FileNio.Paths.Get(file)!, Java.Nio.FileNio.StandardCopyOption.ReplaceExisting!);

        if (written == 0 || (declared >= 0 && written != declared))
            throw new IOException($"image {key}: {written} bytes of {declared}");
    }

    /// <summary>
    /// Decodes an image of the music server on the side of Java, so that its bytes never pass through .NET; it returns
    /// once the image is decoded
    /// </summary>
    /// <param name="key">The key of the image</param>
    /// <param name="pixels">The side in pixels of the square the image is scaled to fit</param>
    /// <returns>The bitmap; null when the answer is not an image</returns>
    public Android.Graphics.Bitmap? DecodeImage(string key, int pixels)
    {
        using Java.Net.HttpURLConnection connection = this.OpenImage(key, pixels);
        using Stream image = connection.InputStream!;

        return Android.Graphics.BitmapFactory.DecodeStream(image);
    }

    #endregion

    #region Protected methods

    /// <summary>
    /// The session in the cookies, when LuxDSP still knows it
    /// </summary>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>The session, or null</returns>
    protected override async Task<AuthSession?> KnownSessionAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage session = await this.Http.GetAsync("api/auth/session", cancellationToken);
        return session.IsSuccessStatusCode ? await this.ReadAsync(session, ApiJsonContext.Tolerant.AuthSession, cancellationToken) : null;
    }

    /// <summary>
    /// Opens a session with the refresh token. Only a refusal of the token deletes it and asks for the sign-in; a LuxDSP
    /// that does not answer keeps it
    /// </summary>
    /// <param name="address">The address of LuxDSP the token belongs to</param>
    /// <param name="cancellationToken">Stops the opening</param>
    /// <returns>The session; null without a refresh token LuxDSP takes</returns>
    protected override async Task<AuthSession?> OpenRemoteAsync(Uri address, CancellationToken cancellationToken)
    {
        string prefix = address.AbsoluteUri + " ";
        string? kept = await this._secureStorage.GetAsync(REFRESH_KEY);
        AuthSession opened;

        if (kept is null || !kept.StartsWith(prefix, StringComparison.Ordinal))
            return null;
        try
        {
            opened = await this.RequestSessionAsync("api/auth/refresh", new RefreshRequest(kept.Substring(prefix.Length)), cancellationToken);
        }
        catch (ApiException refused)
        {
            if (refused.Status != HttpStatusCode.Unauthorized)
                throw;
            this._secureStorage.Remove(REFRESH_KEY);
            this._logger.LogInformation("LuxDSP no longer takes the refresh token: the user signs in");
            return null;
        }
        // The new token is kept before its session is used
        await this._secureStorage.SetAsync(
            REFRESH_KEY, prefix + (opened.RefreshToken ?? throw new ApiException(HttpStatusCode.OK, "LuxDSP refreshed without a token")));
        return opened;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Asks LuxDSP for an image with the cookies of the session, through the connection of Java
    /// </summary>
    /// <param name="key">The key of the image</param>
    /// <param name="pixels">The side in pixels of the square the image is scaled to fit</param>
    /// <returns>The connection, with the image to read</returns>
    /// <exception cref="IOException">LuxDSP does not give the image</exception>
    private Java.Net.HttpURLConnection OpenImage(string key, int pixels)
    {
        Uri uri = new Uri(this.Http.BaseAddress!, $"api/images/{Uri.EscapeDataString(key)}?size={pixels}");
        using Java.Net.URL url = new Java.Net.URL(uri.AbsoluteUri);
        Java.Net.HttpURLConnection connection = (Java.Net.HttpURLConnection)url.OpenConnection()!;
        Java.Net.HttpStatus status;

        this.Trust.Apply(connection);
        connection.ConnectTimeout = IMAGE_TIMEOUT;
        connection.ReadTimeout = IMAGE_TIMEOUT;
        connection.SetRequestProperty("Cookie", this._cookies.Container.GetCookieHeader(uri));
        status = connection.ResponseCode;
        if (status == Java.Net.HttpStatus.Ok)
            return connection;

        connection.Disconnect();
        connection.Dispose();
        throw new IOException($"image {key}: HTTP {(int)status}");
    }

    #endregion

    #region Properties

    /// <summary>
    /// The address of LuxDSP; null before the first run
    /// </summary>
    public Uri? Address => this.Http.BaseAddress;

    /// <summary>
    /// Checks the certificate of LuxDSP, for every connection to it
    /// </summary>
    public LuxDspTrust Trust { get; }

    #endregion
}
