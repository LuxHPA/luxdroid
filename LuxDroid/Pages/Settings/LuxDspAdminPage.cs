using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Host;
using LuxDroid.Localization;
using LuxDroid.Server;
using LuxDroid.Settings;
using System.Globalization;
using System.Text.RegularExpressions;
using LuxDroid.Design;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// The administration of LuxDSP, the tab DSP: the pages of the LuxDSP of the settings with their own navigation, on the
/// session of the app, checked and whose cookies go to the WebView each time the tab shows; the pages load when the
/// tab first shows, and again when the LuxDSP of the settings changed. When the pages go to their login, the app
/// renews its session and loads them again on it, at most once a minute; the refresh token of the app never goes to
/// the WebView. The tab takes the whole screen, without the bar of the
/// tabs and without a top app bar: the pages of LuxDSP have their own bars. Back of Android closes an open dialog
/// first; then it goes back in the history of the pages from a page under a tab of LuxDSP, as an open profile or a
/// detail of the editor; from the page of a tab of LuxDSP it goes back to the tab shown before. Until the first page
/// loaded the page shows the spinner on the surface of the app, then the pages fade in.
/// </summary>
public sealed partial class LuxDspAdminPage : AppPage
{
    #region Constants

    /// <summary>
    /// The oldest Android System WebView that shows the pages of LuxDSP: FluentUI opens its lists as popovers,
    /// which Chromium has from version 114
    /// </summary>
    private const int MINIMUM_WEBVIEW_VERSION = 114;

    /// <summary>
    /// The shortest time between two renewals of the session for the login of the pages, in milliseconds
    /// </summary>
    private const long RENEWAL_INTERVAL_MS = 60_000;

    /// <summary>
    /// Closes the dialog of the LuxDSP UI opened last, as Escape does, and tells whether one was open: the elements of
    /// FluentUI that open as a dialog hold it in <c>dialog</c> and close with <c>hide()</c>
    /// </summary>
    private const string CLOSE_DIALOG_SCRIPT = @"(() => {
    const open = [...document.querySelectorAll('*')]
        .filter(element => element.dialog instanceof HTMLDialogElement && element.dialog.open && typeof element.hide === 'function');
    if (open.length === 0) return false;
    open[open.length - 1].hide();
    return true;
})()";

    #endregion

    #region Static fields

    /// <summary>
    /// How long the tab waits for the check of the session before it loads the pages
    /// </summary>
    private static readonly TimeSpan s_checkTimeout = TimeSpan.FromSeconds(3);

    /// <summary>
    /// The pages of the tabs and of the session, by their first segment
    /// </summary>
    private static readonly HashSet<string> s_tabPages = new HashSet<string> { "", "players", "profiles", "impulses", "settings", "diagnostics", "login", "setup" };

    #endregion

    #region Class fields

    /// <summary>
    /// The WebView with the pages of LuxDSP
    /// </summary>
    private readonly WebView _view;

    /// <summary>
    /// The settings
    /// </summary>
    private readonly AppSettingsStore _settings;

    /// <summary>
    /// The session of the app with LuxDSP
    /// </summary>
    private readonly LuxDspCookies _cookies;

    /// <summary>
    /// The API of LuxDSP, which checks and renews the session
    /// </summary>
    private readonly LuxDspClient _client;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The log
    /// </summary>
    private readonly ILogger<LuxDspAdminPage> _logger;

    /// <summary>
    /// The LuxDSP whose pages are loaded; null before the tab first showed
    /// </summary>
    private Uri? _loaded;

    /// <summary>
    /// When the session was last renewed for the login of the pages, in milliseconds of the tick counter; null before
    /// the first renewal
    /// </summary>
    private long? _renewedAt;

    /// <summary>
    /// The <c>Cookie</c> header of the session last given to the WebView; empty before the first
    /// </summary>
    private string _given = string.Empty;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page, without the pages of LuxDSP until it shows
    /// </summary>
    /// <param name="settings">The settings</param>
    /// <param name="cookies">The session of the app with LuxDSP</param>
    /// <param name="client">The API of LuxDSP, which checks and renews the session</param>
    /// <param name="texts">The texts of the app</param>
    /// <param name="logger">The log</param>
    public LuxDspAdminPage(AppSettingsStore settings, LuxDspCookies cookies, LuxDspClient client, IStringLocalizer<AppTexts> texts, ILogger<LuxDspAdminPage> logger)
    {
        this._settings = settings;
        this._cookies = cookies;
        this._client = client;
        this._texts = texts;
        this._logger = logger;
        // The page ends above the keyboard, as in a browser: the WebView shrinks by its room and scrolls the focused
        // field into view
        ActivityIndicator loading = new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center }
            .Themed(ActivityIndicator.ColorProperty, Palette.Accent);
        this._view = new WebView { Opacity = 0 }.Themed(BackgroundColorProperty, Palette.SurfaceBg);
        this._view.Navigated += (_, navigated) =>
        {
            // Pages that did not load, as with LuxDSP unreachable, load again when the tab shows again
            if (navigated.Result != WebNavigationResult.Success)
                this._loaded = null;
            if (!loading.IsVisible)
                return;
            loading.IsRunning = false;
            loading.IsVisible = false;
            _ = this._view.FadeToAsync(1, 150);
        };
        // The pages go to their login with the history of the browser, which the navigation events of MAUI miss
        this._view.HandlerChanged += (_, _) =>
        {
            if (this._view.Handler is Microsoft.Maui.Handlers.WebViewHandler handler)
                handler.PlatformView.SetWebViewClient(new LoginWatch(handler, this._client.Trust, () => MainThread.BeginInvokeOnMainThread(() => _ = this.RenewAsync())));
        };
        this.Body = new Grid { Children = { loading, this._view } };
    }

    #endregion

    #region Public methods

    /// <summary>
    /// The first page of the tab DSP: the administration, or how to update a WebView too old for its pages
    /// </summary>
    /// <param name="services">The services of the app</param>
    /// <returns>The page</returns>
    public static Page Tab(IServiceProvider services)
    {
        // The major version of the Chromium of the WebView: a provider other than Google's numbers its package in its
        // own way, the user agent does not
        Match engine = ChromeVersion().Match(Android.Webkit.WebSettings.GetDefaultUserAgent(Android.App.Application.Context) ?? string.Empty);
        int installed = engine.Success ? int.Parse(engine.Groups[1].Value, CultureInfo.InvariantCulture) : 0;

        return installed >= MINIMUM_WEBVIEW_VERSION
            ? services.GetRequiredService<LuxDspAdminPage>()
            : new WebViewUpdatePage(services.GetRequiredService<IStringLocalizer<AppTexts>>(), MINIMUM_WEBVIEW_VERSION, installed);
    }

    /// <summary>
    /// The button with the icon of the app that shows the tab DSP, the player closing first
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <returns>The button</returns>
    public static IconButton Button(IStringLocalizer<AppTexts> texts)
    {
        IconButton button = new IconButton(LuxIcons.Dsp, 48, () => _ = TabsPage.Shown.ShowDspAsync());

        SemanticProperties.SetDescription(button, texts["source.luxdsp"]);
        return button;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    /// <remarks>
    /// Gives the WebView the session of the app, checked first, and loads the pages of the LuxDSP of the settings when
    /// they are not those loaded
    /// </remarks>
    protected override async void OnAppearing()
    {
        Uri address = this._settings.Source.Server!;

        base.OnAppearing();
        // A LuxDSP that does not answer soon, or a check that fails, gets the pages loaded on the cookies as they are
        using (CancellationTokenSource check = new CancellationTokenSource(s_checkTimeout))
        {
            try
            {
                await this._client.SessionCookieAsync(check.Token);
            }
            catch (OperationCanceledException)
            {
                // The pages load anyway, and tell what they reach
            }
            catch (Exception error)
            {
                this._logger.LogError(error, "LuxDSP session not checked for the pages");
            }
        }
        if (address != this._settings.Source.Server)
            return;
        this.CopyCookies(address);
        if (address != this._loaded)
            this.Load(address);
    }

    /// <inheritdoc />
    protected override bool OnBackButtonPressed()
    {
        Android.Webkit.WebView? web = this._view.Handler?.PlatformView as Android.Webkit.WebView;
        if (web is null)
        {
            TabsPage.Shown.BackFromRoot();
            return true;
        }

        web.EvaluateJavascript(CLOSE_DIALOG_SCRIPT, new Answer(closed =>
        {
            if (closed)
                return;

            string? url = web.Url;
            if (url is not null && web.CanGoBack())
            {
                Uri page = new Uri(url);
                if (!s_tabPages.Contains(page.AbsolutePath.Trim('/')) || page.Query.Contains("detail=", StringComparison.Ordinal))
                {
                    web.GoBack();
                    return;
                }
            }
            TabsPage.Shown.BackFromRoot();
        }));
        return true;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The pages went to their login: the session is checked and renewed when needed and, when it is not the one the
    /// WebView has, the pages load again on it. Less than <see cref="RENEWAL_INTERVAL_MS"/> after the previous time the
    /// login stays to the user
    /// </summary>
    /// <returns>A task that completes once the pages load again, or stay on the login</returns>
    private async Task RenewAsync()
    {
        Uri address = this._settings.Source.Server!;
        long now = Environment.TickCount64;
        string? session;

        if (this._renewedAt is long renewed && now - renewed < RENEWAL_INTERVAL_MS)
            return;
        this._renewedAt = now;
        session = await this._client.SessionCookieAsync(CancellationToken.None);
        if (address != this._settings.Source.Server || session is null || session == this._given)
            return;
        this.CopyCookies(address);
        this.Load(address);
    }

    /// <summary>
    /// Loads the pages of the LuxDSP at <paramref name="address"/>, embedded, in the theme and the language of the app
    /// </summary>
    /// <param name="address">The address of LuxDSP</param>
    private void Load(Uri address)
    {
        string theme = Application.Current!.RequestedTheme == AppTheme.Dark ? "dark" : "light";

        this._loaded = address;
        this._view.Source = new UrlWebViewSource { Url = new Uri(address, $"?embedded={theme}&language={this._texts["luxdsp.language"]}").ToString() };
    }

    /// <summary>
    /// Gives the WebView the cookies of the session of the app at <paramref name="address"/>, with their secure flag
    /// </summary>
    /// <param name="address">The address of LuxDSP</param>
    private void CopyCookies(Uri address)
    {
        Android.Webkit.CookieManager manager = Android.Webkit.CookieManager.Instance!;

        foreach (System.Net.Cookie cookie in this._cookies.Container.GetCookies(address))
        {
            string value = $"{cookie.Name}={cookie.Value}; Path={cookie.Path}";
            if (cookie.HttpOnly)
                value += "; HttpOnly";
            if (cookie.Secure)
                value += "; Secure";
            manager.SetCookie(address.ToString(), value);
        }
        manager.Flush();
        this._given = this._cookies.Container.GetCookieHeader(address);
    }

    /// <summary>
    /// The major version of Chromium in a user agent, in its first group
    /// </summary>
    /// <returns>The expression</returns>
    [GeneratedRegex(@"Chrome/(\d+)\.")]
    private static partial Regex ChromeVersion();

    #endregion

    #region Nested classes

    /// <summary>
    /// The client of the WebView of MAUI that also tells when the pages go to their login, through the history of the
    /// browser as well
    /// </summary>
    private sealed class LoginWatch : Microsoft.Maui.Platform.MauiWebViewClient
    {
        /// <summary>
        /// Runs when the pages go to their login
        /// </summary>
        private readonly Action _login;

        /// <summary>
        /// Checks the certificate of LuxDSP
        /// </summary>
        private readonly LuxDspTrust _trust;

        /// <summary>
        /// Creates the client
        /// </summary>
        /// <param name="handler">The handler of the WebView</param>
        /// <param name="trust">Checks the certificate of LuxDSP</param>
        /// <param name="login">Runs when the pages go to their login</param>
        public LoginWatch(Microsoft.Maui.Handlers.WebViewHandler handler, LuxDspTrust trust, Action login) : base(handler)
        {
            this._trust = trust;
            this._login = login;
        }

        /// <inheritdoc />
        public override void OnReceivedSslError(Android.Webkit.WebView? view, Android.Webkit.SslErrorHandler? handler, Android.Net.Http.SslError? error)
        {
            if (this._trust.Accepts(error?.Url))
                handler?.Proceed();
            else
                base.OnReceivedSslError(view, handler, error);
        }

        /// <inheritdoc />
        public override void DoUpdateVisitedHistory(Android.Webkit.WebView? view, string? url, bool isReload)
        {
            base.DoUpdateVisitedHistory(view, url, isReload);
            if (url is not null && Uri.TryCreate(url, UriKind.Absolute, out Uri? page) && page.AbsolutePath == "/login")
                this._login();
        }
    }

    /// <summary>
    /// Takes whether the script closed a dialog
    /// </summary>
    private sealed class Answer : Java.Lang.Object, Android.Webkit.IValueCallback
    {
        /// <summary>
        /// Takes whether a dialog was closed
        /// </summary>
        private readonly Action<bool> _taken;

        /// <summary>
        /// Creates the callback
        /// </summary>
        /// <param name="taken">Takes whether a dialog was closed</param>
        public Answer(Action<bool> taken)
        {
            this._taken = taken;
        }

        /// <summary>
        /// Passes on whether the script answered <c>true</c>
        /// </summary>
        /// <param name="value">The answer of the script, as JSON</param>
        public void OnReceiveValue(Java.Lang.Object? value)
        {
            this._taken(value?.ToString() == "true");
        }
    }

    #endregion
}
