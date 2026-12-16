using AndroidX.Core.View;
using Google.Android.Material.Snackbar;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Localization;
using LuxDroid.Server;
using System.Net;
using LuxDroid.Design;

namespace LuxDroid.Pages;

/// <summary>
/// The button of a Snackbar, as Riprova
/// </summary>
/// <param name="Text">What it says</param>
/// <param name="Run">What it does</param>
public sealed record SnackbarAction(string Text, Action Run);

/// <summary>
/// The Snackbar of the app, on <c>ribbon.1</c> with its text in <c>on-ribbon</c>, over the page in front and above the bars of the system
/// </summary>
public static class Snackbars
{
    /// <summary>
    /// Shows <paramref name="text"/>: briefly for an outcome, longer for an error
    /// </summary>
    /// <param name="text">The text</param>
    /// <param name="error">Whether it tells an error</param>
    /// <param name="action">The button of the Snackbar, as Riprova, with what it does</param>
    public static void Show(string text, bool error = false, SnackbarAction? action = null)
    {
        Android.Views.View? content = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.FindViewById(Android.Resource.Id.Content);
        Snackbar snackbar;
        Android.Views.View? tabs;
        WindowInsetsCompat? insets;

        if (content is null)
            return;

        snackbar = Snackbar.Make(content, text, error ? Snackbar.LengthLong : Snackbar.LengthShort)!;
        snackbar.SetBackgroundTint(Natives.Native(Palette.Ribbon1));
        snackbar.SetTextColor(Natives.Native(Palette.OnRibbon));
        snackbar.SetActionTextColor(Natives.Native(Palette.OnRibbon));
        if (action is not null)
            snackbar.SetAction(action.Text, _ => action.Run());

        // Over the bar of the tabs the Snackbar stands above it. Elsewhere the pages draw under the bars of the system
        // and, up to Android 10, take the insets of the window before the Snackbar, which then never gets them: the
        // Snackbar takes those of the window, and keeps above the navigation bar at the bottom or at the side
        tabs = TabBar(content);
        insets = ViewCompat.GetRootWindowInsets(content);
        if (tabs is not null)
            snackbar.SetAnchorView(tabs);
        else if (insets is not null)
            ViewCompat.DispatchApplyWindowInsets(snackbar.View, insets);
        snackbar.Show();
    }

    /// <summary>
    /// Shows the failure of a request to LuxDSP in the words of the user: what failed, with the cause when it is one
    /// the user can act on, as LuxDSP not answering or refusing the access; the technical detail goes to the log
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="failure">What failed</param>
    /// <param name="error">The failure</param>
    /// <param name="logger">The log</param>
    /// <param name="action">The button of the Snackbar, as Riprova, with what it does</param>
    public static void Failure(IStringLocalizer<AppTexts> texts, string failure, Exception error, ILogger logger, SnackbarAction? action = null)
    {
        string? cause = null;

        if (error is HttpRequestException || error is TaskCanceledException)
        {
            cause = texts["errors.unreachable"].Value;
        }
        else if (error is ServerException refused)
        {
            switch (refused.Status)
            {
                case HttpStatusCode.Unauthorized:
                case HttpStatusCode.Forbidden:
                    cause = texts["errors.denied"].Value;
                    break;
                case HttpStatusCode.NotFound:
                    cause = texts["errors.notFound"].Value;
                    break;
                case HttpStatusCode.UnprocessableEntity:
                case HttpStatusCode.NotImplemented:
                    cause = texts["errors.notSupported"].Value;
                    break;
            }
        }

        logger.LogWarning(error, "{Failure}", failure);
        Show(cause is null ? failure : texts["music.failed", failure, cause], error: true, action: action);
    }

    /// <summary>
    /// The bar of the tabs shown in <paramref name="view"/>
    /// </summary>
    /// <param name="view">The view searched, with its children</param>
    /// <returns>The bar; null when none shows</returns>
    private static Android.Views.View? TabBar(Android.Views.View view)
    {
        if (view is Google.Android.Material.BottomNavigation.BottomNavigationView && view.IsShown)
            return view;
        if (view is not Android.Views.ViewGroup group)
            return null;

        for (int index = 0; index < group.ChildCount; index++)
        {
            Android.Views.View? found = TabBar(group.GetChildAt(index)!);
            if (found is not null)
                return found;
        }
        return null;
    }
}
