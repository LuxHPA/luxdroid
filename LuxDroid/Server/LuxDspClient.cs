// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Logging;
using LuxDroid.Host;
using LuxDroid.Settings;
using LuxHPA.Api;
using LuxHPA.Api.Json;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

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
/// An answer of LuxDSP that is not a success
/// </summary>
public sealed class ServerException : Exception
{
    #region Constructor

    /// <summary>
    /// Creates the failure of an answer
    /// </summary>
    /// <param name="status">The HTTP status</param>
    /// <param name="message">The code of the failure, for the log; the app shows the failure in its own words</param>
    public ServerException(HttpStatusCode status, string message) : base(message)
    {
        this.Status = status;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The HTTP status
    /// </summary>
    public HttpStatusCode Status { get; }

    #endregion
}

/// <summary>
/// The HTTP API of the LuxDSP of the settings, with its session. On the home network LuxDSP opens a session without a
/// password; through the proxy the app opens it with its refresh token, kept in the secure storage of the phone, and
/// the user signs in only when LuxDSP takes no refresh token. The cookies are those of the hub, of the player and of
/// the WebView, so one session serves all of them; one opening at a time replaces it. Requests that change state carry
/// the CSRF token of the session. A new address of the settings takes a new client.
/// </summary>
public sealed class LuxDspClient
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

    /// <summary>
    /// The client of the address of the settings
    /// </summary>
    private HttpClient _http;

    /// <summary>
    /// The CSRF token of the open session
    /// </summary>
    private string? _csrfToken;

    /// <summary>
    /// Counts the sessions opened: a request refused by a session that another one replaced since is sent again on it
    /// </summary>
    private int _sessions;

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
    {
        this._settings = settings;
        this._secureStorage = secureStorage;
        this._cookies = cookies;
        this.Trust = trust;
        this._logger = logger;
        this._http = new HttpClient(cookies.CreateHandler(trust)) { BaseAddress = settings.Source.Server };
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Takes the address of the settings, when it changed: the session and the refresh token of the old address end
    /// </summary>
    /// <returns>True when the address changed</returns>
    public bool TakeAddress()
    {
        if (this._settings.Source.Server == this._http.BaseAddress)
            return false;
        this._http = new HttpClient(this._cookies.CreateHandler(this.Trust)) { BaseAddress = this._settings.Source.Server };
        this._csrfToken = null;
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
        Uri? address = this._http.BaseAddress;
        ErrorEnvelope? envelope;

        if (address is null)
            return LoginOutcome.Unreachable;
        await this._opening.WaitAsync(cancellationToken);
        try
        {
            using HttpResponseMessage response = await this._http.PostAsJsonAsync(
                "api/auth/login", new LoginRequest(password, code, Microsoft.Maui.Devices.DeviceInfo.Current.Model), ServerJsonContext.Default.LoginRequest, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                AuthSession opened = await ReadAsync(response, ServerJsonContext.Default.AuthSession, cancellationToken);
                // The token is kept before its session is used
                if (opened.RefreshToken is not null)
                    await this._secureStorage.SetAsync(REFRESH_KEY, address.AbsoluteUri + " " + opened.RefreshToken);
                this._csrfToken = opened.CsrfToken;
                Interlocked.Increment(ref this._sessions);
                return LoginOutcome.Open;
            }
            try
            {
                envelope = await response.Content.ReadFromJsonAsync(ServerJsonContext.Default.ErrorEnvelope, cancellationToken);
            }
            catch (JsonException)
            {
                // A proxy can answer without the error body of the API
                envelope = null;
            }
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                return LoginOutcome.Throttled;
            if (response.StatusCode != HttpStatusCode.Forbidden)
                return LoginOutcome.Unreachable;
            switch (envelope?.Error.Code)
            {
                case "wrong_credentials":
                    return LoginOutcome.WrongCredentials;
                case "remote_login_unavailable":
                    return LoginOutcome.Unavailable;
                default:
                    return LoginOutcome.Unreachable;
            }
        }
        catch (Exception error)
        {
            bool unanswered = error is HttpRequestException || error is ServerException || error is JsonException || error is TaskCanceledException;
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
        Uri? address = this._http.BaseAddress;
        int session;
        string header;

        if (address is null)
            return null;
        try
        {
            session = Volatile.Read(ref this._sessions);
            using HttpResponseMessage check = await this._http.GetAsync("api/auth/session", cancellationToken);
            if (check.StatusCode == HttpStatusCode.Unauthorized)
            {
                await this._opening.WaitAsync(cancellationToken);
                try
                {
                    if (Volatile.Read(ref this._sessions) == session)
                        await this.OpenCoreAsync(cancellationToken);
                }
                finally
                {
                    this._opening.Release();
                }
            }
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
    /// The control of the music server and what it offers
    /// </summary>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>The control of the music server</returns>
    public Task<ControlInfo> InfoAsync(CancellationToken cancellationToken)
    {
        return this.GetAsync("api/player", ServerJsonContext.Default.ControlInfo, cancellationToken);
    }

    /// <summary>
    /// A page of the queue of a player of the music server
    /// </summary>
    /// <param name="playerId">The player of the music server</param>
    /// <param name="offset">The first item of the page</param>
    /// <param name="count">The items of the page</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>The page</returns>
    public Task<QueueEntries> QueueAsync(string playerId, int offset, int count, CancellationToken cancellationToken)
    {
        string uri = FormattableString.Invariant($"api/player/{Uri.EscapeDataString(playerId)}/queue?offset={offset}&count={count}");
        return this.GetAsync(uri, ServerJsonContext.Default.QueueEntries, cancellationToken);
    }

    /// <summary>
    /// Sends a command to a player of the music server
    /// </summary>
    /// <param name="playerId">The player of the music server</param>
    /// <param name="command">The command</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>A task that fails when the command was not carried out</returns>
    public Task CommandAsync(string playerId, PlayerCommand command, CancellationToken cancellationToken)
    {
        return this.SendAsync(
            HttpMethod.Post, $"api/player/{Uri.EscapeDataString(playerId)}/command", JsonContent.Create(command, ServerJsonContext.Default.PlayerCommand), cancellationToken);
    }

    /// <summary>
    /// Plays an item on a player of the music server
    /// </summary>
    /// <param name="playerId">The player of the music server</param>
    /// <param name="play">The item and how it plays</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>What the music server did</returns>
    public async Task<ItemPlayResult> PlayAsync(string playerId, ItemPlay play, CancellationToken cancellationToken)
    {
        HttpResponseMessage response = await this.SendCoreAsync(
            HttpMethod.Post, $"api/player/{Uri.EscapeDataString(playerId)}/play", JsonContent.Create(play, ServerJsonContext.Default.ItemPlay), cancellationToken);
        return await ReadAsync(response, ServerJsonContext.Default.ItemPlayResult, cancellationToken);
    }

    /// <summary>
    /// Creates an empty saved playlist
    /// </summary>
    /// <param name="name">The name, which no other playlist has</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>The new playlist</returns>
    public async Task<Playlist> CreatePlaylistAsync(string name, CancellationToken cancellationToken)
    {
        HttpResponseMessage response = await this.SendCoreAsync(
            HttpMethod.Post, "api/playlists", JsonContent.Create(new NewPlaylist(name), ServerJsonContext.Default.NewPlaylist), cancellationToken);
        return await ReadAsync(response, ServerJsonContext.Default.Playlist, cancellationToken);
    }

    /// <summary>
    /// Changes a saved playlist
    /// </summary>
    /// <param name="playlistRef">The reference of the playlist</param>
    /// <param name="edit">The change</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>A task that fails when the playlist did not change</returns>
    public Task EditPlaylistAsync(string playlistRef, PlaylistEdit edit, CancellationToken cancellationToken)
    {
        return this.SendAsync(
            HttpMethod.Post, $"api/playlists/{Uri.EscapeDataString(playlistRef)}/edit", JsonContent.Create(edit, ServerJsonContext.Default.PlaylistEdit), cancellationToken);
    }

    /// <summary>
    /// A list of the library, or one of its items: <paramref name="kind"/> is <c>artists</c>, <c>albums</c>,
    /// <c>tracks</c>, <c>genres</c>, <c>playlists</c>, <c>new-music</c> or <c>recently-played</c>
    /// </summary>
    /// <param name="kind">The list</param>
    /// <param name="itemRef">The item of the list; null for the list itself</param>
    /// <param name="offset">The first entry of the page</param>
    /// <param name="count">The entries of the page</param>
    /// <param name="type">The JSON of the answer</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <param name="sort">The order of a list, one of those the music server offers for it; null for its own</param>
    /// <param name="filter">The text the music server filters a list by, for a list it filters; null for the whole
    /// list</param>
    /// <returns>The list or the item</returns>
    public Task<T> LibraryAsync<T>(
        string kind, string? itemRef, int offset, int count, JsonTypeInfo<T> type, CancellationToken cancellationToken, LibrarySort? sort = null,
        string? filter = null)
    {
        string item = itemRef is null ? "" : "/" + Uri.EscapeDataString(itemRef);
        string order = sort is null ? "" : "&sort=" + SnakeCaseEnumConverter<LibrarySort>.Name(sort.Value);
        string filtered = filter is null ? "" : "&filter=" + Uri.EscapeDataString(filter);
        return this.GetAsync(FormattableString.Invariant($"api/library/{kind}{item}?offset={offset}&count={count}{order}{filtered}"), type, cancellationToken);
    }

    /// <summary>
    /// A page of a list about an album of the library: <paramref name="list"/> is <c>artist-albums</c>, its artist with
    /// its other albums, or <c>similar</c>, the albums similar to it
    /// </summary>
    /// <param name="albumRef">The album</param>
    /// <param name="list">The list</param>
    /// <param name="offset">The index of the first album of the page</param>
    /// <param name="count">The albums at most</param>
    /// <param name="type">The JSON of the answer</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>The list</returns>
    public Task<T> AlbumListAsync<T>(string albumRef, string list, int offset, int count, JsonTypeInfo<T> type, CancellationToken cancellationToken)
    {
        return this.GetAsync(FormattableString.Invariant($"api/library/albums/{Uri.EscapeDataString(albumRef)}/{list}?offset={offset}&count={count}"), type, cancellationToken);
    }

    /// <summary>
    /// What the music server knows of an album of the library, for its sheet of information
    /// </summary>
    /// <param name="albumRef">The album</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>The information</returns>
    public Task<AlbumInfo> AlbumInfoAsync(string albumRef, CancellationToken cancellationToken)
    {
        return this.GetAsync($"api/library/albums/{Uri.EscapeDataString(albumRef)}/info", ServerJsonContext.Default.AlbumInfo, cancellationToken);
    }

    /// <summary>
    /// The formats of albums of the library whose page carried none, in the order of <paramref name="albumRefs"/>
    /// </summary>
    /// <param name="albumRefs">The albums, at most 200</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>The formats</returns>
    public Task<List<AlbumFormat>> AlbumFormatsAsync(IEnumerable<string> albumRefs, CancellationToken cancellationToken)
    {
        string refs = string.Join(",", albumRefs.Select(Uri.EscapeDataString));
        return this.GetAsync($"api/library/albums/formats?refs={refs}", ServerJsonContext.Default.ListAlbumFormat, cancellationToken);
    }

    /// <summary>
    /// Where each initial letter starts in a list of the library: <paramref name="kind"/> is <c>artists</c>,
    /// <c>albums</c> or <c>genres</c>
    /// </summary>
    /// <param name="kind">The list</param>
    /// <param name="sort">The order of the list, as for its pages; null for its own</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>The letters with items, in the order of the list</returns>
    public Task<List<IndexLetter>> IndexAsync(string kind, LibrarySort? sort, CancellationToken cancellationToken)
    {
        string order = sort is null ? "" : "?sort=" + SnakeCaseEnumConverter<LibrarySort>.Name(sort.Value);
        return this.GetAsync($"api/library/{kind}/index{order}", ServerJsonContext.Default.ListIndexLetter, cancellationToken);
    }

    /// <summary>
    /// A list of a player of the music server: <paramref name="path"/> is <c>favorites</c>, <c>services</c>,
    /// <c>services/{ref}</c>, <c>folders/{ref}</c>, <c>radio</c> or
    /// <c>search/{kind}</c>, with the references escaped
    /// </summary>
    /// <param name="playerId">The player of the music server</param>
    /// <param name="path">The list</param>
    /// <param name="text">The text searched; null outside a search</param>
    /// <param name="offset">The first entry of the page</param>
    /// <param name="count">The entries of the page</param>
    /// <param name="type">The JSON of the answer</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>The list</returns>
    public Task<T> BrowseAsync<T>(
        string playerId, string path, string? text, int offset, int count, JsonTypeInfo<T> type, CancellationToken cancellationToken)
    {
        string search = text is null ? "" : "text=" + Uri.EscapeDataString(text) + "&";
        string uri = FormattableString.Invariant($"api/player/{Uri.EscapeDataString(playerId)}/{path}?{search}offset={offset}&count={count}");
        return this.GetAsync(uri, type, cancellationToken);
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
        Uri? address = this._http.BaseAddress;
        SetupState setup;
        HttpResponseMessage session;
        AuthSession opened;
        string? kept;
        string prefix;

        if (address is null)
            return SessionOutcome.Unreachable;
        try
        {
            setup = await ReadAsync(await this._http.GetAsync("api/setup", cancellationToken), ServerJsonContext.Default.SetupState, cancellationToken);
            // The session in the cookies, when LuxDSP still knows it
            session = await this._http.GetAsync("api/auth/session", cancellationToken);
            if (session.IsSuccessStatusCode)
            {
                opened = await ReadAsync(session, ServerJsonContext.Default.AuthSession, cancellationToken);
            }
            else if (!setup.LoginRequired)
            {
                // On the home network LuxDSP opens a session without a password
                session.Dispose();
                session = await this._http.PostAsJsonAsync(
                    "api/auth/login", new LoginRequest(string.Empty), ServerJsonContext.Default.LoginRequest, cancellationToken);
                opened = await ReadAsync(session, ServerJsonContext.Default.AuthSession, cancellationToken);
            }
            else
            {
                session.Dispose();
                kept = await this._secureStorage.GetAsync(REFRESH_KEY);
                prefix = address.AbsoluteUri + " ";
                if (kept is null || !kept.StartsWith(prefix, StringComparison.Ordinal))
                    return SessionOutcome.LoginNeeded;
                session = await this._http.PostAsJsonAsync(
                    "api/auth/refresh", new RefreshRequest(kept.Substring(prefix.Length)), ServerJsonContext.Default.RefreshRequest, cancellationToken);
                if (session.StatusCode == HttpStatusCode.Unauthorized)
                {
                    session.Dispose();
                    this._secureStorage.Remove(REFRESH_KEY);
                    this._logger.LogInformation("LuxDSP no longer takes the refresh token: the user signs in");
                    return SessionOutcome.LoginNeeded;
                }
                opened = await ReadAsync(session, ServerJsonContext.Default.AuthSession, cancellationToken);
                // The new token is kept before its session is used
                await this._secureStorage.SetAsync(
                    REFRESH_KEY, prefix + (opened.RefreshToken ?? throw new ServerException(HttpStatusCode.OK, "LuxDSP refreshed without a token")));
            }
            this._csrfToken = opened.CsrfToken;
            Interlocked.Increment(ref this._sessions);
            return SessionOutcome.Open;
        }
        catch (Exception error)
        {
            bool unanswered = error is HttpRequestException || error is ServerException || error is JsonException || error is TaskCanceledException;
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
        Uri uri = new Uri(this._http.BaseAddress!, $"api/images/{Uri.EscapeDataString(key)}?size={pixels}");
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

    /// <summary>
    /// Reads the answer of a GET request
    /// </summary>
    /// <param name="uri">The address of the request, from the address of LuxDSP</param>
    /// <param name="type">The JSON of the answer</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>The answer</returns>
    private async Task<T> GetAsync<T>(string uri, JsonTypeInfo<T> type, CancellationToken cancellationToken)
    {
        HttpResponseMessage response = await this.SendCoreAsync(HttpMethod.Get, uri, null, cancellationToken);
        return await ReadAsync(response, type, cancellationToken);
    }

    /// <summary>
    /// Sends a request whose answer has no body
    /// </summary>
    /// <param name="method">The method</param>
    /// <param name="uri">The address of the request, from the address of LuxDSP</param>
    /// <param name="content">The body</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>A task that fails when the answer is not a success</returns>
    private async Task SendAsync(HttpMethod method, string uri, HttpContent content, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await this.SendCoreAsync(method, uri, content, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    /// <summary>
    /// Sends a request, with the CSRF token when it changes state; a session that LuxDSP has dropped is opened
    /// again once, by the first of the requests it refused, and the others are sent again on the new one
    /// </summary>
    /// <param name="method">The method</param>
    /// <param name="uri">The address of the request, from the address of LuxDSP</param>
    /// <param name="content">The body; null for none</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>The answer, which the caller disposes</returns>
    private async Task<HttpResponseMessage> SendCoreAsync(HttpMethod method, string uri, HttpContent? content, CancellationToken cancellationToken)
    {
        for (int attempt = 0; ; attempt++)
        {
            // The request stays undisposed: disposing it disposes the content, which the second attempt sends again
            HttpRequestMessage request = new HttpRequestMessage(method, uri) { Content = content };
            string? csrfToken = this._csrfToken;
            int session = Volatile.Read(ref this._sessions);
            bool reopened;
            if (method != HttpMethod.Get && csrfToken is not null)
                request.Headers.Add("X-CSRF-Token", csrfToken);
            HttpResponseMessage response = await this._http.SendAsync(request, cancellationToken);
            if (response.StatusCode != HttpStatusCode.Unauthorized || attempt > 0)
                return response;
            await this._opening.WaitAsync(cancellationToken);
            try
            {
                reopened = Volatile.Read(ref this._sessions) != session || await this.OpenCoreAsync(cancellationToken) == SessionOutcome.Open;
            }
            finally
            {
                this._opening.Release();
            }
            if (!reopened)
                return response;
            response.Dispose();
        }
    }

    /// <summary>
    /// Reads the JSON of a successful answer, which it disposes
    /// </summary>
    /// <param name="response">The answer</param>
    /// <param name="type">The JSON of the answer</param>
    /// <param name="cancellationToken">Stops the reading</param>
    /// <returns>The answer read</returns>
    /// <exception cref="ServerException">The answer is not a success, or is null</exception>
    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, JsonTypeInfo<T> type, CancellationToken cancellationToken)
    {
        using (response)
        {
            await EnsureSuccessAsync(response, cancellationToken);
            return await response.Content.ReadFromJsonAsync(type, cancellationToken)
                ?? throw new ServerException(response.StatusCode, $"LuxDSP answered null for {typeof(T).Name}");
        }
    }

    /// <summary>
    /// Fails with the message of the error body of an answer that is not a success
    /// </summary>
    /// <param name="response">The answer</param>
    /// <param name="cancellationToken">Stops the reading</param>
    /// <returns>A task that fails when the answer is not a success</returns>
    /// <exception cref="ServerException">The answer is not a success</exception>
    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;
        ErrorEnvelope? envelope;
        try
        {
            envelope = await response.Content.ReadFromJsonAsync(ServerJsonContext.Default.ErrorEnvelope, cancellationToken);
        }
        catch (JsonException)
        {
            // A proxy can answer without the error body of the API
            envelope = null;
        }
        throw new ServerException(response.StatusCode, envelope?.Error.Code ?? $"LuxDSP answered {(int)response.StatusCode}");
    }

    #endregion

    #region Properties

    /// <summary>
    /// The address of LuxDSP; null before the first run
    /// </summary>
    public Uri? Address => this._http.BaseAddress;

    /// <summary>
    /// Checks the certificate of LuxDSP, for every connection to it
    /// </summary>
    public LuxDspTrust Trust { get; }

    #endregion
}
