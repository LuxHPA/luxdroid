// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Logging;
using LuxDroid.Host;
using LuxDroid.Settings;
using LuxHPA.Api;
using LuxHPA.Api.Client;
using System.Net;
using System.Text.Json;

namespace LuxDroid.Server;

/// <summary>
/// How the opening of the session went
/// </summary>
public enum SessionOutcome
{
    /// <summary>
    /// The session is open
    /// </summary>
    Open,

    /// <summary>
    /// LuxDSP asks for the sign-in of the user: through the proxy, without a refresh token it takes
    /// </summary>
    LoginNeeded,

    /// <summary>
    /// LuxDSP did not answer
    /// </summary>
    Unreachable,
}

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
/// the WebView, so one session serves all of them; one opening at a time replaces it. Requests that change state carry
/// the CSRF token of the session. A new address of the settings takes a new client.
/// </summary>
public sealed class LuxDspClient : MusicClient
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

    /// <summary>
    /// Lets one opening of the session at a time, by the requests, the hub, the player, the WebView and the sign-in
    /// alike, so that a refresh token is never used twice; nobody waits on the user while it is held
    /// </summary>
    private readonly SemaphoreSlim _opening = new SemaphoreSlim(1, 1);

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
        : base(new HttpClient(cookies.CreateHandler(trust)) { BaseAddress = settings.Source.Server }, ServerJsonContext.Default.Options)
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
    /// Opens the session: the one in the cookies when LuxDSP still knows it, otherwise a new one, without a password
    /// on the home network and with the refresh token through the proxy
    /// </summary>
    /// <param name="cancellationToken">Stops the opening</param>
    /// <returns>How it went</returns>
    public async Task<SessionOutcome> OpenSessionAsync(CancellationToken cancellationToken)
    {
        await this._opening.WaitAsync(cancellationToken);
        try
        {
            return await this.OpenCoreAsync(cancellationToken);
        }
        finally
        {
            this._opening.Release();
        }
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
        AuthSession opened;

        if (address is null)
            return LoginOutcome.Unreachable;
        await this._opening.WaitAsync(cancellationToken);
        try
        {
            opened = await this.RequestSessionAsync(
                "api/auth/login", new LoginRequest(password, code, Microsoft.Maui.Devices.DeviceInfo.Current.Model), cancellationToken);
            // The token is kept before its session is used
            if (opened.RefreshToken is not null)
                await this._secureStorage.SetAsync(REFRESH_KEY, address.AbsoluteUri + " " + opened.RefreshToken);
            this.Session = opened;
            return LoginOutcome.Open;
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
            bool unanswered = error is HttpRequestException || error is JsonException || error is TaskCanceledException;
            if (!unanswered || cancellationToken.IsCancellationRequested)
                throw;
            this._logger.LogDebug("LuxDSP sign-in not done: {Error}", error.Message);
            return LoginOutcome.Unreachable;
        }
        finally
        {
            this._opening.Release();
        }
    }

    /// <summary>
    /// The <c>Cookie</c> header of a session LuxDSP takes, for the player and the WebView: the session in the cookies
    /// is checked and, when LuxDSP no longer takes it, opened again without asking the user. A LuxDSP that does not
    /// answer leaves the cookies as they are, and the connection that follows tells it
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
        try
        {
            session = this.Session;
            using HttpResponseMessage check = await this.Http.GetAsync("api/auth/session", cancellationToken);
            if (check.StatusCode == HttpStatusCode.Unauthorized)
                await this.RenewAsync(session, cancellationToken);
        }
        catch (Exception error)
        {
            if (!(error is HttpRequestException || error is TaskCanceledException) || cancellationToken.IsCancellationRequested)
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
    /// Opens the session again in place of the one LuxDSP refused; the first of the requests refused together opens it,
    /// and the others find it open
    /// </summary>
    /// <param name="refused">The session of the request; null when none was open</param>
    /// <param name="cancellationToken">Stops the opening</param>
    /// <returns>True when another session is open</returns>
    protected override async Task<bool> RenewAsync(AuthSession? refused, CancellationToken cancellationToken)
    {
        await this._opening.WaitAsync(cancellationToken);
        try
        {
            return (this.Session is not null && !ReferenceEquals(this.Session, refused)) || await this.OpenCoreAsync(cancellationToken) == SessionOutcome.Open;
        }
        finally
        {
            this._opening.Release();
        }
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Opens the session, with <see cref="_opening"/> held: the one in the cookies when LuxDSP still knows it,
    /// otherwise a local one on the home network, or one of the refresh token through the proxy. Only a refusal of the
    /// refresh token deletes it and asks for the sign-in; a LuxDSP that does not answer keeps it
    /// </summary>
    /// <param name="cancellationToken">Stops the opening</param>
    /// <returns>How it went</returns>
    private async Task<SessionOutcome> OpenCoreAsync(CancellationToken cancellationToken)
    {
        Uri? address = this.Http.BaseAddress;
        SetupState setup;
        HttpResponseMessage session;
        AuthSession opened;
        string? kept;
        string prefix;

        if (address is null)
            return SessionOutcome.Unreachable;
        try
        {
            setup = await this.ReadAsync(await this.Http.GetAsync("api/setup", cancellationToken), ServerJsonContext.Default.SetupState, cancellationToken);
            // The session in the cookies, when LuxDSP still knows it
            session = await this.Http.GetAsync("api/auth/session", cancellationToken);
            if (session.IsSuccessStatusCode)
            {
                opened = await this.ReadAsync(session, ServerJsonContext.Default.AuthSession, cancellationToken);
            }
            else if (!setup.LoginRequired)
            {
                // On the home network LuxDSP opens a session without a password
                session.Dispose();
                opened = await this.RequestSessionAsync("api/auth/login", new LoginRequest(string.Empty), cancellationToken);
            }
            else
            {
                session.Dispose();
                kept = await this._secureStorage.GetAsync(REFRESH_KEY);
                prefix = address.AbsoluteUri + " ";
                if (kept is null || !kept.StartsWith(prefix, StringComparison.Ordinal))
                    return SessionOutcome.LoginNeeded;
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
                    return SessionOutcome.LoginNeeded;
                }
                // The new token is kept before its session is used
                await this._secureStorage.SetAsync(
                    REFRESH_KEY, prefix + (opened.RefreshToken ?? throw new ApiException(HttpStatusCode.OK, "LuxDSP refreshed without a token")));
            }
            this.Session = opened;
            return SessionOutcome.Open;
        }
        catch (Exception error)
        {
            bool unanswered = error is HttpRequestException || error is ApiException || error is JsonException || error is TaskCanceledException;
            if (!unanswered || cancellationToken.IsCancellationRequested)
                throw;
            this._logger.LogDebug("LuxDSP session not opened: {Error}", error.Message);
            return SessionOutcome.Unreachable;
        }
    }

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
