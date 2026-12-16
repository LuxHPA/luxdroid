using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxHPA.Design.Tokens;
using LuxDroid.Design;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// The tab DSP in place of the administration of LuxDSP when the WebView of the phone is too old for its pages. As the
/// administration it takes the whole screen, without the bar of the tabs and without a top app bar: Back of Android
/// goes back to the tab shown before.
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
        this.Body = new Label { Text = texts["webview.message", minimum, installed], Margin = new Thickness(16) }.Typed(LuxType.Body).Themed(Label.TextColorProperty, Palette.Text1);
    }

    /// <inheritdoc />
    protected override bool OnBackButtonPressed()
    {
        TabsPage.Shown.BackFromRoot();
        return true;
    }
}
