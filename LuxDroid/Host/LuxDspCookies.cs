// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LuxDroid.Host;

/// <summary>
/// The cookies of LuxDSP, the session among them, shared by the API requests and the live hub and kept in
/// the private storage of the app, so that the session outlives the app
/// </summary>
public sealed class LuxDspCookies
{
    #region Class fields

    /// <summary>
    /// Serializes the writes of the file
    /// </summary>
    private readonly Lock _gate = new Lock();

    /// <summary>
    /// The file of the cookies in the private storage of the app
    /// </summary>
    private readonly string _path;

    #endregion

    #region Constructor

    /// <summary>
    /// Loads the cookies kept; a file that does not read leaves none, and the login page asks for the
    /// session again
    /// </summary>
    /// <param name="fileSystem">The storage of the app</param>
    public LuxDspCookies(IFileSystem fileSystem)
    {
        this._path = Path.Combine(fileSystem.AppDataDirectory, "luxdsp-cookies.json");
        if (!File.Exists(this._path))
            return;

        try
        {
            List<KeptCookie>? kept;

            using (FileStream file = File.OpenRead(this._path))
            {
                kept = JsonSerializer.Deserialize(file, CookieJsonContext.Default.ListKeptCookie);
            }
            if (kept == null)
                return;

            foreach (KeptCookie cookie in kept)
            {
                this.Container.Add(new Cookie(cookie.Name, cookie.Value, cookie.Path, cookie.Domain)
                {
                    Expires = cookie.Expires ?? DateTime.MinValue,
                    Secure = cookie.Secure,
                    HttpOnly = cookie.HttpOnly,
                });
            }
        }
        catch (Exception error)
        {
            if (!(error is JsonException || error is IOException || error is CookieException))
                throw;
        }
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Creates the handler of the API requests: it sends the cookies and keeps those the server sets
    /// </summary>
    /// <param name="trust">Checks the certificate of LuxDSP</param>
    /// <returns>The handler</returns>
    public HttpMessageHandler CreateHandler(LuxDspTrust trust)
    {
        return new SavingHandler(this, trust);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Writes the cookies to the storage of the app
    /// </summary>
    private void Save()
    {
        // The cookies are read under the lock too, so that the last write holds the last cookies
        lock (this._gate)
        {
            List<KeptCookie> kept = new List<KeptCookie>();
            string written = this._path + ".new";

            foreach (Cookie cookie in this.Container.GetAllCookies())
            {
                if (cookie.Expired)
                    continue;
                // A cookie of the session has no expiry
                DateTime? expires = cookie.Expires == DateTime.MinValue ? null : cookie.Expires;
                kept.Add(new KeptCookie(cookie.Name, cookie.Value, cookie.Path, cookie.Domain, expires, cookie.Secure, cookie.HttpOnly));
            }
            using (FileStream file = File.Create(written))
            {
                JsonSerializer.Serialize(file, kept, CookieJsonContext.Default.ListKeptCookie);
            }
            File.Move(written, this._path, true);
        }
    }

    #endregion

    #region Properties

    /// <summary>
    /// The cookies
    /// </summary>
    public CookieContainer Container { get; } = new CookieContainer();

    #endregion

    #region Nested classes

    /// <summary>
    /// Keeps the cookies after each answer that sets one
    /// </summary>
    private sealed class SavingHandler : DelegatingHandler
    {
        /// <summary>
        /// The cookies the handler sends and keeps
        /// </summary>
        private readonly LuxDspCookies _cookies;

        /// <summary>
        /// Creates the handler over the cookies
        /// </summary>
        /// <param name="cookies">The cookies</param>
        /// <param name="trust">Checks the certificate of LuxDSP</param>
        public SavingHandler(LuxDspCookies cookies, LuxDspTrust trust)
            : base(new HttpClientHandler
            {
                CookieContainer = cookies.Container,
                UseCookies = true,
                ServerCertificateCustomValidationCallback = trust.Check,
            })
        {
            this._cookies = cookies;
        }

        /// <summary>
        /// Sends the request, then writes the cookies when the answer sets one
        /// </summary>
        /// <param name="request">The request</param>
        /// <param name="cancellationToken">Cancels the request</param>
        /// <returns>The answer</returns>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            HttpResponseMessage response = await base.SendAsync(request, cancellationToken);
            if (response.Headers.Contains("Set-Cookie"))
                this._cookies.Save();
            return response;
        }
    }

    #endregion
}

/// <summary>
/// A cookie as the storage keeps it; a cookie of the session has no expiry
/// </summary>
/// <param name="Name">The name</param>
/// <param name="Value">The value</param>
/// <param name="Path">The path</param>
/// <param name="Domain">The domain</param>
/// <param name="Expires">When it expires; null for a cookie of the session</param>
/// <param name="Secure">It goes over HTTPS only</param>
/// <param name="HttpOnly">Scripts do not see it</param>
internal sealed record KeptCookie(string Name, string Value, string Path, string Domain, DateTime? Expires, bool Secure, bool HttpOnly);

/// <summary>
/// The JSON of the cookies kept
/// </summary>
[JsonSerializable(typeof(List<KeptCookie>))]
internal sealed partial class CookieJsonContext : JsonSerializerContext;
