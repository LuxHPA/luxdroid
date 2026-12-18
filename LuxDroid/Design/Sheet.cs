// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using AndroidX.Core.View;
using Google.Android.Material.BottomSheet;
using AndroidX.CoordinatorLayout.Widget;
using Microsoft.Maui.Platform;
using LuxHPA.Design.Geometry;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;
using View = Microsoft.Maui.Controls.View;

namespace LuxDroid.Design;

/// <summary>
/// A sheet over the window, on the bottom sheet of Material: on <c>surface.1</c> with the radius of a sheet at the top
/// and the ring of <c>rule</c>, the handle of <c>line</c> 12 dp from its edge, the content 24 dp from its sides, over
/// the scrim. It closes when dragged down, touched outside or with Back, and opens at most up to 48 dp below the
/// status bar. On a tablet it is 480 dp wide, from <c>content.left</c> of the frame.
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

    /// <summary>
    /// The width of a sheet on a tablet
    /// </summary>
    private const double TABLET_WIDTH = 480;

    #endregion

    #region Public methods

    /// <summary>
    /// Opens <paramref name="content"/> in a sheet over the window
    /// </summary>
    /// <param name="content">What the sheet shows</param>
    /// <param name="peek">The share of the height between the bars of the system the sheet opens at, dragging up to
    /// its tallest, which a landscape phone, short as it is, opens at at once; null opens it as tall as its content, up
    /// to its tallest</param>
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
        WindowMetrics metrics;
        LuxFrame frame;
        bool tablet;

        if (activity is null || context is null)
            return () => { };

        // On a tablet the sheet stands at content.left: its margin at the start is the one of the frame, not the one of
        // the bars of the system that Material gives it
        metrics = IPlatformApplication.Current!.Services.GetRequiredService<WindowMetrics>();
        tablet = metrics.IsTablet;
        frame = metrics.Frame;
        dialog = tablet ? new BottomSheetDialog(activity, Resource.Style.LuxDroid_TabletSheetDialog) : new BottomSheetDialog(activity);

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
            dialog.Behavior.PeekHeight = metrics.Class == WindowClass.PhoneLandscape ? tallest : (int)(height * peek.Value);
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
            if (tablet && container.LayoutParameters is CoordinatorLayout.LayoutParams place)
            {
                dialog.Behavior.MaxWidth = activity.Px(TABLET_WIDTH);
                place.Gravity = (int)(GravityFlags.Top | GravityFlags.Start);
                place.MarginStart = activity.Px(frame.ContentLeft);
                container.LayoutParameters = place;
            }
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

/// <summary>
/// The title of a sheet: tapered in <c>type.display-sm</c>, with an optional summary in <c>type.secondary</c> after it
/// on its line, an optional icon button at the top right of the row, whose icon lines up with the end of the content
/// and is in <c>error</c> when it destroys something, and 12 dp under it before the content
/// </summary>
public sealed class SheetTitle : NativeView
{
    #region Constants

    /// <summary>
    /// The room between the title and its summary
    /// </summary>
    private const double SUMMARY_GAP = LuxSpace.Space12;

    #endregion

    #region Class fields

    /// <summary>
    /// The title
    /// </summary>
    private readonly string _title;

    /// <summary>
    /// The most lines the title takes
    /// </summary>
    private int _lines = 1;

    /// <summary>
    /// The summary; null for none
    /// </summary>
    private string? _summary;

    /// <summary>
    /// The summary of Android, once built
    /// </summary>
    private TextView? _summaryText;

    /// <summary>
    /// The icon button at the top right of the row: its icon, its name, whether it destroys something and what a tap
    /// does; null for none
    /// </summary>
    private readonly (LuxIcon Icon, string Name, bool Destructive, Action Tapped)? _action;

    /// <summary>
    /// The icon button takes taps
    /// </summary>
    private bool _actionEnabled = true;

    /// <summary>
    /// The icon button of Android, once built
    /// </summary>
    private Android.Widget.ImageButton? _actionButton;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the title
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="action">
    /// The icon button at the top right of the row, as the bin of the queue: its icon, its name, whether it destroys
    /// something, its icon then in <c>error</c>, and what a tap does; null for none
    /// </param>
    public SheetTitle(string title, (LuxIcon Icon, string Name, bool Destructive, Action Tapped)? action = null)
    {
        this._title = title;
        this._action = action;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Android.Content.Context android = context.Context!;
        WideLayout row = new WideLayout(android);
        TaperTitleView title = new TaperTitleView(android, LuxType.DisplaySm) { Title = this._title, Lines = this._lines };

        row.SetGravity(GravityFlags.Bottom);
        row.SetPadding(0, 0, 0, android.Px(LuxSpace.Space12));
        row.AddView(title, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { Weight = 0 });
        this._summaryText = android.Text(LuxType.Secondary);
        this._summaryText.SetTextColor(Natives.Native(Palette.Text2));
        row.AddView(this._summaryText, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1) { MarginStart = android.Px(SUMMARY_GAP) });
        this.Summary = this._summary;
        if (this._action is { } action)
        {
            // The icon moves to the end of its touch area, so that it lines up with the end of the content
            this._actionButton = android.IconButton(action.Icon, action.Name, action.Tapped);
            this._actionButton.SetPadding(this._actionButton.PaddingLeft + android.Px(PageHeader.REACH), this._actionButton.PaddingTop, 0,
                this._actionButton.PaddingBottom);
            if (action.Destructive)
                this._actionButton.Show(action.Icon, Palette.Error);
            row.AddView(this._actionButton, new LinearLayout.LayoutParams(android.Px(LuxSizes.TouchMin), android.Px(LuxSizes.TouchMin))
            {
                Gravity = GravityFlags.Top,
                MarginStart = android.Px(SUMMARY_GAP),
            });
            this.ActionEnabled = this._actionEnabled;
        }
        return row;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The most lines the title takes, at its largest step: 1 unless given
    /// </summary>
    public int Lines
    {
        init { this._lines = value; }
    }

    /// <summary>
    /// The summary after the title; null for none
    /// </summary>
    public string? Summary
    {
        set
        {
            this._summary = value;
            if (this._summaryText is null)
                return;
            this._summaryText.Text = value;
            this._summaryText.Visibility = value is null ? ViewStates.Gone : ViewStates.Visible;
        }
    }

    /// <summary>
    /// Whether the icon button at the top right takes taps: disabled, it fades
    /// </summary>
    public bool ActionEnabled
    {
        set
        {
            this._actionEnabled = value;
            if (this._actionButton is null)
                return;
            this._actionButton.Enabled = value;
            this._actionButton.Alpha = value ? 1 : (float)DisabledFade.OPACITY;
        }
    }

    #endregion
}
