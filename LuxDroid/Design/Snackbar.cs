// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using AndroidX.Core.View;
using LuxHPA.Design.Tokens;
using MaterialSnackbar = Google.Android.Material.Snackbar.Snackbar;

namespace LuxDroid.Design;

/// <summary>
/// The button of a Snackbar, as Riprova
/// </summary>
/// <param name="Text">What it says</param>
/// <param name="Run">What it does</param>
public sealed record SnackbarAction(string Text, Action Run);

/// <summary>
/// The Snackbar of the app, on the Snackbar of Material, which keeps its durations, its queue and its gestures: at least
/// 48 dp high with the radius of the controls, on the gradient from <c>ribbon.1</c> to <c>ribbon.2</c>, the text in 14
/// and the button in 14 weight 650, both in <c>on-ribbon</c>. It stands 12 dp above the foot of the frame, or above the
/// keyboard while it is on the screen, or above the bars of the system where the frame is hidden, from the side of the
/// content and at most 480 dp wide.
/// </summary>
public static class Snackbar
{
    #region Constants

    /// <summary>
    /// The size of the text and of the button
    /// </summary>
    private const float TEXT_SIZE = 14;

    /// <summary>
    /// The weight of the text
    /// </summary>
    private const int TEXT_WEIGHT = 400;

    /// <summary>
    /// The weight of the button
    /// </summary>
    private const int ACTION_WEIGHT = 650;

    /// <summary>
    /// The padding above and below the text
    /// </summary>
    private const double PADDING_Y = 10;

    /// <summary>
    /// The padding at the sides of the text
    /// </summary>
    private const double PADDING_X = 18;

    /// <summary>
    /// The distance between the text and the button
    /// </summary>
    private const double ACTION_GAP = LuxSpace.Space16;

    /// <summary>
    /// The widest Snackbar
    /// </summary>
    private const double MAX_WIDTH = 480;

    #endregion

    #region Public methods

    /// <summary>
    /// Shows <paramref name="text"/> over the page in front: briefly for an outcome, longer for an error
    /// </summary>
    /// <param name="text">The text</param>
    /// <param name="error">Whether it tells an error</param>
    /// <param name="action">The button of the Snackbar, as Riprova, with what it does</param>
    public static void Show(string text, bool error = false, SnackbarAction? action = null)
    {
        Android.Views.View? content = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.FindViewById(Android.Resource.Id.Content);
        Context context;
        MaterialSnackbar snackbar;
        Android.Views.View view;
        GradientDrawable face;
        TextView message;
        ViewGroup.MarginLayoutParams room;
        Android.Views.View? anchor;
        WindowInsetsCompat? insets;
        LuxFrame frame = IPlatformApplication.Current!.Services.GetRequiredService<WindowMetrics>().Frame;
        int start;
        int end;

        if (content is null)
            return;

        context = content.Context!;
        snackbar = MaterialSnackbar.Make(content, text, error ? MaterialSnackbar.LengthLong : MaterialSnackbar.LengthShort)!;
        view = snackbar.View;
        face = new GradientDrawable(GradientDrawable.Orientation.LeftRight!, [Natives.Native(Palette.Ribbon1), Natives.Native(Palette.Ribbon2)]);
        face.SetCornerRadius(context.Px(LuxShape.RadiusControl));
        view.Background = face;
        ViewCompat.SetBackgroundTintList(view, null);
        view.Elevation = context.Px(LuxElevation.Snackbar.Light[0].Y);
        view.SetMinimumHeight(context.Px(LuxSizes.TouchMin));
        view.SetPadding(0, 0, 0, 0);

        message = view.FindViewById<TextView>(Resource.Id.snackbar_text)!;
        ((Android.Views.View)message.Parent!).SetPadding(context.Px(PADDING_X), 0, context.Px(PADDING_X), 0);
        room = (ViewGroup.MarginLayoutParams)message.LayoutParameters!;
        room.MarginStart = 0;
        room.MarginEnd = 0;
        Typography.ApplyFamily(message, TEXT_WEIGHT);
        message.SetTextSize(Android.Util.ComplexUnitType.Sp, TEXT_SIZE);
        message.SetTextColor(Natives.Native(Palette.OnRibbon));
        message.SetPadding(0, context.Px(PADDING_Y), 0, context.Px(PADDING_Y));
        if (action is not null)
        {
            Android.Widget.Button button;

            snackbar.SetAction(action.Text, _ => action.Run());
            button = view.FindViewById<Android.Widget.Button>(Resource.Id.snackbar_action)!;
            Typography.ApplyFamily(button, ACTION_WEIGHT);
            button.SetTextSize(Android.Util.ComplexUnitType.Sp, TEXT_SIZE);
            button.SetTextColor(Natives.Native(Palette.OnRibbon));
            button.SetAllCaps(false);
            button.SetPadding(0, 0, 0, 0);
            button.SetMinWidth(0);
            button.SetMinimumWidth(0);
            room = (ViewGroup.MarginLayoutParams)button.LayoutParameters!;
            room.MarginStart = context.Px(ACTION_GAP);
            room.MarginEnd = 0;
            LuxStates.Control(button);
        }

        // From content.left to content.right of the frame, 12 dp above what it stands on, at most as wide as a Snackbar
        // can be
        start = context.Px(frame.ContentLeft);
        end = context.Px(frame.ContentRight);
        if (view.LayoutParameters is FrameLayout.LayoutParams place)
        {
            place.Width = Math.Min(content.Width - start - end, context.Px(MAX_WIDTH));
            place.Gravity = GravityFlags.Bottom | GravityFlags.Start;
            place.SetMargins(start, 0, end, context.Px(LuxSpace.Space12));
            view.LayoutParameters = place;
        }

        // Over the frame the Snackbar stands above the foot, or above the keyboard, and follows them as the keyboard comes
        // and goes. Elsewhere the pages draw under the
        // bars of the system and, up to Android 10, take the insets of the window before the Snackbar, which then never
        // gets them: the Snackbar takes those of the window, and keeps above the navigation bar at the bottom or at the
        // side
        anchor = Frame(content)?.SnackbarAnchor;
        insets = ViewCompat.GetRootWindowInsets(content);
        if (anchor is not null)
        {
            snackbar.SetAnchorView(anchor);
            snackbar.AnchorViewLayoutListenerEnabled = true;
        }
        else if (insets is not null)
            ViewCompat.DispatchApplyWindowInsets(view, insets);
        snackbar.Show();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The frame shown over the pages of <paramref name="content"/>
    /// </summary>
    /// <param name="content">The content of the activity</param>
    /// <returns>The frame; null without a frame shown</returns>
    private static LFrameView? Frame(Android.Views.View content)
    {
        ViewGroup group = (ViewGroup)content;

        for (int index = 0; index < group.ChildCount; index++)
        {
            if (group.GetChildAt(index) is LFrameView { IsShown: true } frame)
                return frame;
        }
        return null;
    }

    #endregion
}
