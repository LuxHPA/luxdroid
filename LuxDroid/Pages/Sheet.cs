using AndroidX.Core.View;
using Google.Android.Material.BottomSheet;
using Microsoft.Maui.Platform;
using LuxDroid.Design;

namespace LuxDroid.Pages;

/// <summary>
/// A bottom sheet of Material 3 with native pages in it: it closes when dragged down, touched outside or
/// with Back
/// </summary>
public static class Sheet
{
    #region Public methods

    /// <summary>
    /// Opens <paramref name="content"/> in a sheet over the window
    /// </summary>
    /// <param name="content">What the sheet shows</param>
    /// <param name="peek">The share of the height between the bars of the system the sheet opens at, dragging up to
    /// almost that whole height; null opens it as tall as its content, up to almost that whole height</param>
    /// <param name="closed">Runs once the sheet closed</param>
    /// <returns>Closes the sheet</returns>
    public static Action Show(View content, double? peek, Action closed)
    {
        Android.App.Activity? activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity;
        IMauiContext? context = Application.Current?.Windows[0].Handler?.MauiContext;
        BottomSheetDialog dialog;
        Android.Views.View decor;
        AndroidX.Core.Graphics.Insets? bars;
        int height;
        int tallest;

        if (activity is null || context is null)
            return () => { };

        content.Themed(VisualElement.BackgroundColorProperty, Palette.Surface1);
        dialog = new BottomSheetDialog(activity);

        // The window runs under the bars of the system, and the sheet stays between them
        decor = activity.Window!.DecorView;
        bars = ViewCompat.GetRootWindowInsets(decor)?.GetInsets(WindowInsetsCompat.Type.SystemBars());
        height = decor.Height - (bars?.Top ?? 0) - (bars?.Bottom ?? 0);
        tallest = (int)(height * 0.95);

        // With a peek the content has the height of the open sheet, so that what does not fit scrolls inside it
        dialog.SetContentView(
            content.ToPlatform(context),
            new Android.Views.ViewGroup.LayoutParams(
                Android.Views.ViewGroup.LayoutParams.MatchParent, peek is null ? Android.Views.ViewGroup.LayoutParams.WrapContent : tallest));
        dialog.Behavior.MaxHeight = tallest;
        if (peek.HasValue)
        {
            dialog.Behavior.PeekHeight = (int)(height * peek.Value);
        }
        else
        {
            dialog.Behavior.SkipCollapsed = true;
            dialog.Behavior.State = BottomSheetBehavior.StateExpanded;
        }
        dialog.DismissEvent += (_, _) =>
        {
            closed();
            content.DisconnectHandlers();
        };
        dialog.Show();
        return dialog.Dismiss;
    }

    #endregion
}
