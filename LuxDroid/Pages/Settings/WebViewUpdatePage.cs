using LuxHPA.Design.Tokens;
using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxDroid.Design;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// The tab DSP in place of the administration of LuxDSP when the WebView of the phone is too old for its pages, as a
/// failure the user resolves by updating the WebView. The frame is hidden on the tab DSP, so the message takes the whole
/// room between the bars of the system, 16 from its sides: Back of Android goes back to the tab shown before.
/// </summary>
public sealed class WebViewUpdatePage : AppPage
{
    /// <summary>
    /// Creates the page
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="minimum">The oldest version of the WebView the pages take</param>
    /// <param name="installed">The version of the WebView of the phone</param>
    public WebViewUpdatePage(IStringLocalizer<AppTexts> texts, int minimum, int installed)
    {
        this.Body = new ContentView
        {
            Padding = new Thickness(LuxSpace.Space16, 0),
            Content = new ListStatus(texts["webview.message", minimum, installed]),
        };
    }

    /// <inheritdoc />
    protected override bool OnBackButtonPressed()
    {
        TabsPage.Shown.BackFromRoot();
        return true;
    }
}
