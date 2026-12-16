using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using AndroidX.Core.View;
using Google.Android.Material.BottomSheet;
using Microsoft.Maui.Platform;
using LuxHPA.Design.Tokens;
using View = Microsoft.Maui.Controls.View;

namespace LuxDroid.Design;

/// <summary>
/// A sheet over the window, on the bottom sheet of Material: on <c>surface.1</c> with the radius of a sheet at the top
/// and the ring of <c>rule</c>, the handle of <c>line</c> 12 dp from its edge, the content 24 dp from its sides, over
/// the scrim. It closes when dragged down, touched outside or with Back, and opens at most up to 48 dp below the
/// status bar.
/// </summary>
public static class Sheet
{
    #region Constants

    /// <summary>
    /// The room between the top of the open sheet at its tallest and the status bar
    /// </summary>
    private const double TOP_ROOM = 48;

    /// <summary>
    /// The room above the handle
    /// </summary>
    private const double HANDLE_TOP = LuxSpace.Space12;

    /// <summary>
    /// The room between the handle and the content
    /// </summary>
    private const double HANDLE_BOTTOM = LuxSpace.Space14;

    #endregion

    #region Public methods

    /// <summary>
    /// Opens <paramref name="content"/> in a sheet over the window
    /// </summary>
    /// <param name="content">What the sheet shows</param>
    /// <param name="peek">The share of the height between the bars of the system the sheet opens at, dragging up to
    /// its tallest; null opens it as tall as its content, up to its tallest</param>
    /// <param name="closed">Runs once the sheet closed</param>
    /// <returns>Closes the sheet</returns>
    public static Action Show(View content, double? peek, Action closed)
    {
        Android.App.Activity? activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity;
        IMauiContext? context = Application.Current?.Windows[0].Handler?.MauiContext;
        BottomSheetDialog dialog;
        Android.Views.View decor;
        AndroidX.Core.Graphics.Insets? bars;
        LinearLayout sheet;
        Android.Views.View handle;
        GradientDrawable face;
        GradientDrawable grip;
        int height;
        int tallest;
        int side;
        float radius;

        if (activity is null || context is null)
            return () => { };

        dialog = new BottomSheetDialog(activity);

        // The window runs under the bars of the system, and the sheet stays between them
        decor = activity.Window!.DecorView;
        bars = ViewCompat.GetRootWindowInsets(decor)?.GetInsets(WindowInsetsCompat.Type.SystemBars());
        height = decor.Height - (bars?.Top ?? 0) - (bars?.Bottom ?? 0);
        tallest = height - activity.Px(TOP_ROOM);

        radius = activity.Px(LuxShape.RadiusSheet);
        face = new GradientDrawable();
        face.SetColor(Natives.Native(Palette.Surface1));
        face.SetCornerRadii([radius, radius, radius, radius, 0, 0, 0, 0]);
        face.SetStroke(activity.Px(LuxShape.StrokeHair), Natives.Native(Palette.Rule));
        side = activity.Px(LuxSpace.Space24);
        sheet = new LinearLayout(activity) { Orientation = Orientation.Vertical };
        sheet.SetPadding(side, activity.Px(HANDLE_TOP), side, side);

        grip = new GradientDrawable();
        grip.SetColor(Natives.Native(Palette.Line));
        grip.SetCornerRadius(activity.Px(LuxShape.SheetHandle.Height) / 2f);
        handle = new Android.Views.View(activity) { Background = grip };
        sheet.AddView(handle, new LinearLayout.LayoutParams(activity.Px(LuxShape.SheetHandle.Width), activity.Px(LuxShape.SheetHandle.Height))
        {
            Gravity = GravityFlags.CenterHorizontal,
            BottomMargin = activity.Px(HANDLE_BOTTOM),
        });

        // With a peek the sheet has the height of the open sheet, so that what does not fit scrolls inside it
        sheet.AddView(content.ToPlatform(context), peek is null
            ? new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            : new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1));
        dialog.SetContentView(sheet, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, peek is null ? ViewGroup.LayoutParams.WrapContent : tallest));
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

        // The sheet of Material takes its own face at its first layout, and reaches under the navigation bar: the face
        // goes on it there
        if (dialog.FindViewById(Resource.Id.design_bottom_sheet) is { } container)
        {
            container.LayoutChange += (_, _) =>
            {
                if (container.Background != face)
                    container.Background = face;
            };
        }

        // The scrim of the design system is near black: the dim of the window gives it with its opacity
        dialog.Window!.SetDimAmount(Natives.Native(Palette.Scrim).A / 255f);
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
