using Microsoft.Extensions.Logging;
using LuxDroid.Host;
using LuxDroid.Settings;
using LuxHPA.Api;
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
    /// LuxDSP refused the password of the settings
    /// </summary>
    WrongPassword,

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
/// The HTTP API of the LuxDSP of the settings, with the session the app opens by itself with the password of the
/// settings. The cookies are those of the hub and of the WebView, so one session serves all of them; requests that
/// change state carry the CSRF token of the session. A new address of the settings takes a new client.
/// </summary>
public sealed class LuxDspClient
{
    #region Constants

    /// <summary>
    /// The milliseconds an image may take to connect, and then between its bytes
    /// </summary>
    private const int IMAGE_TIMEOUT = 5000;

    #endregion

    #region Class fields

    /// <summary>
    /// The settings, with the address and the password of LuxDSP
    /// </summary>
    private readonly AppSettingsStore _settings;

    /// <summary>
    /// The cookies of LuxDSP, the session among them
    /// </summary>
    private readonly LuxDspCookies _cookies;

    /// <summary>
    /// The log
    /// </summary>
    private readonly ILogger<LuxDspClient> _logger;

    /// <summary>
    /// Lets one request at a time open the session again after LuxDSP refused it
    /// </summary>
    private readonly SemaphoreSlim _reopening = new SemaphoreSlim(1, 1);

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
    /// <param name="settings">The settings, with the address and the password of LuxDSP</param>
    /// <param name="cookies">The cookies of LuxDSP, the session among them</param>
    /// <param name="logger">The log</param>
    public LuxDspClient(AppSettingsStore settings, LuxDspCookies cookies, ILogger<LuxDspClient> logger)
    {
        this._settings = settings;
        this._cookies = cookies;
        this._logger = logger;
        this._http = new HttpClient(cookies.CreateHandler()) { BaseAddress = settings.Source.WebAddress };
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Takes the address of the settings, when it changed: the session of the old address ends
    /// </summary>
    /// <returns>True when the address changed</returns>
    public bool TakeAddress()
    {
        if (this._settings.Source.WebAddress == this._http.BaseAddress)
            return false;
        this._http = new HttpClient(this._cookies.CreateHandler()) { BaseAddress = this._settings.Source.WebAddress };
        this._csrfToken = null;
        return true;
    }

    /// <summary>
    /// Opens the session: the one in the cookies when LuxDSP still knows it, otherwise a new one with the password of
    /// the settings
    /// </summary>
    /// <param name="cancellationToken">Stops the opening</param>
    /// <returns>How it went</returns>
    public async Task<SessionOutcome> OpenSessionAsync(CancellationToken cancellationToken)
    {
        if (this._http.BaseAddress is null)
            return SessionOutcome.Unreachable;
        try
        {
            SetupState setup = await ReadAsync(await this._http.GetAsync("api/setup", cancellationToken), ServerJsonContext.Default.SetupState, cancellationToken);
            HttpResponseMessage session;

            this.LoginRequired = setup.LoginRequired;
            // The session in the cookies, when LuxDSP still knows it; otherwise a new one
            session = await this._http.GetAsync("api/auth/session", cancellationToken);
            if (!session.IsSuccessStatusCode)
            {
                session.Dispose();
                session = await this._http.PostAsJsonAsync(
                    "api/auth/login", new LoginRequest(this._settings.Source.Password), ServerJsonContext.Default.LoginRequest, cancellationToken);
            }
            this._csrfToken = (await ReadAsync(session, ServerJsonContext.Default.AuthSession, cancellationToken)).CsrfToken;
            Interlocked.Increment(ref this._sessions);
            return SessionOutcome.Open;
        }
        catch (Exception error)
        {
            bool unanswered;

            if (error is ServerException refused && refused.Status == HttpStatusCode.Unauthorized)
                return SessionOutcome.WrongPassword;
            unanswered = error is HttpRequestException || error is ServerException || error is JsonException || error is TaskCanceledException;
            if (!unanswered || cancellationToken.IsCancellationRequested)
                throw;
            this._logger.LogDebug("LuxDSP session not opened: {Error}", error.Message);
            return SessionOutcome.Unreachable;
        }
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
    /// <returns>The list or the item</returns>
    public Task<T> LibraryAsync<T>(
        string kind, string? itemRef, int offset, int count, JsonTypeInfo<T> type, CancellationToken cancellationToken, LibrarySort? sort = null)
    {
        string item = itemRef is null ? "" : "/" + Uri.EscapeDataString(itemRef);
        string order = sort is null ? "" : "&sort=" + sort.Value.ToString().ToLowerInvariant();
        return this.GetAsync(FormattableString.Invariant($"api/library/{kind}{item}?offset={offset}&count={count}{order}"), type, cancellationToken);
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
    /// Where each initial letter starts in a list of the library: <paramref name="kind"/> is <c>artists</c>,
    /// <c>albums</c> or <c>genres</c>
    /// </summary>
    /// <param name="kind">The list</param>
    /// <param name="sort">The order of the list, as for its pages; null for its own</param>
    /// <param name="cancellationToken">Stops the request</param>
    /// <returns>The letters with items, in the order of the list</returns>
    public Task<List<IndexLetter>> IndexAsync(string kind, LibrarySort? sort, CancellationToken cancellationToken)
    {
        string order = sort is null ? "" : "?sort=" + sort.Value.ToString().ToLowerInvariant();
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
    /// pass through .NET; it returns once the file is written
    /// </summary>
    /// <param name="key">The key of the image</param>
    /// <param name="pixels">The side in pixels of the square the image is scaled to fit</param>
    /// <param name="file">The file, replaced when it exists</param>
    public void WriteImage(string key, int pixels, string file)
    {
        using Java.Net.HttpURLConnection connection = this.OpenImage(key, pixels);
        using Stream image = connection.InputStream!;

        Java.Nio.FileNio.Files.Copy(image, Java.Nio.FileNio.Paths.Get(file)!, Java.Nio.FileNio.StandardCopyOption.ReplaceExisting!);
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
            await this._reopening.WaitAsync(cancellationToken);
            try
            {
                reopened = Volatile.Read(ref this._sessions) != session || await this.OpenSessionAsync(cancellationToken) == SessionOutcome.Open;
            }
            finally
            {
                this._reopening.Release();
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
    /// Whether LuxDSP asks for a password, as it said at the last opening of the session
    /// </summary>
    public bool LoginRequired { get; private set; }

    #endregion
}
