using Microsoft.Extensions.Localization;
using LuxDroid.Host;
using LuxDroid.Localization;
using LuxDroid.Settings;
using System.Globalization;
using System.Text.RegularExpressions;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// The administration of LuxDSP, the tab DSP: the pages of the LuxDSP of the settings with their own navigation, on the
/// session of the app, whose cookies go to the WebView each time the tab shows; the pages load when the tab first
/// shows, and again when the LuxDSP of the settings changed. The tab takes the whole screen, without the bar of the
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
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The LuxDSP whose pages are loaded; null before the tab first showed
    /// </summary>
    private Uri? _loaded;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page, without the pages of LuxDSP until it shows
    /// </summary>
    /// <param name="settings">The settings</param>
    /// <param name="cookies">The session of the app with LuxDSP</param>
    /// <param name="texts">The texts of the app</param>
    public LuxDspAdminPage(AppSettingsStore settings, LuxDspCookies cookies, IStringLocalizer<AppTexts> texts)
    {
        this._settings = settings;
        this._cookies = cookies;
        this._texts = texts;
        // The page ends above the keyboard, as in a browser: the WebView shrinks by its room and scrolls the focused
        // field into view
        ActivityIndicator loading = new ActivityIndicator { IsRunning = true, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center }
            .Themed(ActivityIndicator.ColorProperty, Palette.Primary);
        this._view = new WebView { Opacity = 0 }.Themed(BackgroundColorProperty, Palette.Surface);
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
        IconButton button = new IconButton("ic_luxdsp", 48, () => _ = TabsPage.Shown.ShowDspAsync());

        SemanticProperties.SetDescription(button, texts["source.luxdsp"]);
        return button;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    /// <remarks>
    /// Gives the WebView the session of the app, and loads the pages of the LuxDSP of the settings when they are not
    /// those loaded
    /// </remarks>
    protected override void OnAppearing()
    {
        Uri address = this._settings.Source.WebAddress!;
        Android.Webkit.CookieManager manager = Android.Webkit.CookieManager.Instance!;
        string theme;

        base.OnAppearing();
        foreach (System.Net.Cookie cookie in this._cookies.Container.GetCookies(address))
        {
            string value = $"{cookie.Name}={cookie.Value}; Path={cookie.Path}";
            if (cookie.HttpOnly)
                value += "; HttpOnly";
            manager.SetCookie(address.ToString(), value);
        }
        manager.Flush();
        if (address == this._loaded)
            return;

        this._loaded = address;
        theme = Application.Current!.RequestedTheme == AppTheme.Dark ? "dark" : "light";
        this._view.Source = new UrlWebViewSource { Url = new Uri(address, $"?embedded={theme}&language={this._texts["luxdsp.language"]}").ToString() };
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
    /// The major version of Chromium in a user agent, in its first group
    /// </summary>
    /// <returns>The expression</returns>
    [GeneratedRegex(@"Chrome/(\d+)\.")]
    private static partial Regex ChromeVersion();

    #endregion

    #region Nested classes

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
