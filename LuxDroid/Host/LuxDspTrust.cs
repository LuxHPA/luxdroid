// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using LuxDroid.Settings;

namespace LuxDroid.Host;

/// <summary>
/// The certificate of LuxDSP over HTTPS: the checks of Android, or any certificate when the source accepts it, as a
/// self-signed one. The API requests, the live hub, the images, the pages of LuxDSP and the player check it here
/// </summary>
public sealed class LuxDspTrust
{
    #region Class fields

    /// <summary>
    /// The settings, with the source
    /// </summary>
    private readonly AppSettingsStore _settings;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the trust over the source of the settings
    /// </summary>
    /// <param name="settings">The settings</param>
    public LuxDspTrust(AppSettingsStore settings)
    {
        this._settings = settings;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The source accepts any certificate of LuxDSP
    /// </summary>
    public bool AnyCertificate => this._settings.Source.AnyCertificate;

    #endregion

    #region Public methods

    /// <summary>
    /// Checks a certificate for a TLS connection to LuxDSP
    /// </summary>
    /// <param name="sender">The connection</param>
    /// <param name="certificate">The certificate</param>
    /// <param name="chain">Its chain</param>
    /// <param name="errors">What the checks of the system found</param>
    /// <returns>True when the connection goes on</returns>
    public bool Check(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors errors)
    {
        return errors == SslPolicyErrors.None || this.AnyCertificate;
    }

    /// <summary>
    /// Checks a certificate for an HTTP request to LuxDSP
    /// </summary>
    /// <param name="request">The request</param>
    /// <param name="certificate">The certificate</param>
    /// <param name="chain">Its chain</param>
    /// <param name="errors">What the checks of the system found</param>
    /// <returns>True when the request goes on</returns>
    public bool Check(HttpRequestMessage request, X509Certificate2? certificate, X509Chain? chain, SslPolicyErrors errors)
    {
        return errors == SslPolicyErrors.None || this.AnyCertificate;
    }

    /// <summary>
    /// Has a connection of Java to LuxDSP accept any certificate, when the source does
    /// </summary>
    /// <param name="connection">The connection, not yet connected</param>
    public void Apply(Java.Net.HttpURLConnection connection)
    {
        if (!this.AnyCertificate || connection is not Javax.Net.Ssl.HttpsURLConnection secure)
            return;

        Javax.Net.Ssl.SSLContext context = Javax.Net.Ssl.SSLContext.GetInstance("TLS")!;
        context.Init(null, [new AnyTrustManager()], null);
        secure.SSLSocketFactory = context.SocketFactory;
        secure.HostnameVerifier = new AnyHostname();
    }

    /// <summary>
    /// Whether a page of the WebView that failed its certificate goes on: only a page of LuxDSP, when the source
    /// accepts any certificate
    /// </summary>
    /// <param name="url">The address of the page</param>
    /// <returns>True when the page goes on</returns>
    public bool Accepts(string? url)
    {
        Uri? server = this._settings.Source.Server;

        return this.AnyCertificate && server is not null && Uri.TryCreate(url, UriKind.Absolute, out Uri? page)
               && string.Equals(page.Authority, server.Authority, StringComparison.OrdinalIgnoreCase);
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// Takes any certificate of the server
    /// </summary>
    private sealed class AnyTrustManager : Java.Lang.Object, Javax.Net.Ssl.IX509TrustManager
    {
        /// <inheritdoc />
        public void CheckClientTrusted(Java.Security.Cert.X509Certificate[]? chain, string? authType)
        {
        }

        /// <inheritdoc />
        public void CheckServerTrusted(Java.Security.Cert.X509Certificate[]? chain, string? authType)
        {
        }

        /// <inheritdoc />
        public Java.Security.Cert.X509Certificate[] GetAcceptedIssuers()
        {
            return [];
        }
    }

    /// <summary>
    /// Takes any name of the server in the certificate
    /// </summary>
    private sealed class AnyHostname : Java.Lang.Object, Javax.Net.Ssl.IHostnameVerifier
    {
        /// <inheritdoc />
        public bool Verify(string? hostname, Javax.Net.Ssl.ISSLSession? session)
        {
            return true;
        }
    }

    #endregion
}
