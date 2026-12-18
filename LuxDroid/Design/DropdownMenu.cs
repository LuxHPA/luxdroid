// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Runtime;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Tokens;
using Paint = Android.Graphics.Paint;
using WindowManagerLayoutParams = Android.Views.WindowManagerLayoutParams;

namespace LuxDroid.Design;

/// <summary>
/// The menu of a select or of a control such as the order of a list: <c>surface.1</c> with the radius of a card and a
/// ring of <c>rule</c>; from a field as wide as its line plus 12 on each side, from a control as wide as its widest
/// item with its end at the end of the control; under the field or the control, or above it when there is no room
/// below. Its items are 48 dp high with a node before the label; the item picked has the node in <c>accent</c> and its
/// label at 600. Past six items the menu scrolls, at most six and a half high. It closes on a tap outside, on Back and on a choice, fading out; it opens
/// fading in from a scale of 0.96. A menu whose field leaves the window closes at once.
/// </summary>
public sealed class DropdownMenu : PopupWindow
{
    #region Constants

    /// <summary>
    /// The room between the field and the menu
    /// </summary>
    private const double GAP = 6;

    /// <summary>
    /// The room above the first item and below the last
    /// </summary>
    private const double PADDING_Y = 6;

    /// <summary>
    /// The stroke of a node that is off
    /// </summary>
    private const double NODE_STROKE = 1.2;

    /// <summary>
    /// The most items the menu shows at once: the half item tells that it scrolls
    /// </summary>
    private const double VISIBLE_ITEMS = 6.5;

    /// <summary>
    /// The weight of the label of the item picked
    /// </summary>
    private const int PICKED_WEIGHT = 600;

    #endregion

    #region Class fields

    /// <summary>
    /// Runs once the menu closed
    /// </summary>
    private readonly Action _closed;

    /// <summary>
    /// The line of the field the menu opens from
    /// </summary>
    private readonly Android.Views.View _anchor;

    /// <summary>
    /// The menu is fading out
    /// </summary>
    private bool _closing;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the menu around <paramref name="content"/>
    /// </summary>
    /// <param name="content">The scrolling list of the items</param>
    /// <param name="anchor">The line of the field the menu opens from</param>
    /// <param name="width">The width, in pixels</param>
    /// <param name="height">The height, in pixels</param>
    /// <param name="closed">Runs once the menu closed</param>
    private DropdownMenu(Android.Views.View content, Android.Views.View anchor, int width, int height, Action closed)
        : base(content, width, height, true)
    {
        Context context = content.Context!;
        GradientDrawable card = new GradientDrawable();

        this._closed = closed;
        this._anchor = anchor;
        card.SetColor(Natives.Native(Palette.Surface1));
        card.SetCornerRadius(context.Px(LuxShape.RadiusCard));
        card.SetStroke(context.Px(LuxShape.StrokeHair), Natives.Native(Palette.Rule));
        this.SetBackgroundDrawable(card);
        this.Elevation = context.Px(LuxElevation.Menu.Light[0].Y);
        this.OutsideTouchable = true;
        this.AnimationStyle = 0;
        this.DismissEvent += (_, _) => this._closed();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Opens the menu of <paramref name="labels"/> from the line of a field, as wide as the line plus 12 dp on each side
    /// </summary>
    /// <param name="line">The line of the field; the field is its parent</param>
    /// <param name="labels">The labels of the items</param>
    /// <param name="picked">The index of the item picked; -1 for none</param>
    /// <param name="choose">What the choice of an item does, with its index</param>
    /// <param name="closed">Runs once the menu closed</param>
    /// <returns>The menu</returns>
    public static DropdownMenu Show(Android.Views.View line, IReadOnlyList<string> labels, int picked, Action<int> choose, Action closed)
    {
        int reach = line.Context!.Px(LuxSpace.Space12);
        int[] origin = new int[2];

        line.GetLocationOnScreen(origin);
        return Open(line, line.Parent as Android.Views.View ?? line, labels, picked, choose, closed, line.Width + 2 * reach, origin[0] - reach);
    }

    /// <summary>
    /// Opens the menu of <paramref name="labels"/> from a control, such as an icon button: as wide as its widest item,
    /// with its end at the end of the control
    /// </summary>
    /// <param name="control">The control</param>
    /// <param name="labels">The labels of the items</param>
    /// <param name="picked">The index of the item picked; -1 for none</param>
    /// <param name="choose">What the choice of an item does, with its index</param>
    /// <param name="closed">Runs once the menu closed</param>
    /// <returns>The menu</returns>
    public static DropdownMenu ShowFrom(Android.Views.View control, IReadOnlyList<string> labels, int picked, Action<int> choose, Action closed)
    {
        Context context = control.Context!;
        TextView probe = context.Text(LuxType.Body);
        Android.Graphics.Rect frame = new Android.Graphics.Rect();
        int[] origin = new int[2];
        float widest = 0;
        int width;

        Typography.ApplyFamily(probe, PICKED_WEIGHT);
        foreach (string label in labels)
            widest = Math.Max(widest, probe.Paint!.MeasureText(label));
        control.GetWindowVisibleDisplayFrame(frame);
        control.GetLocationOnScreen(origin);
        width = Math.Min((int)Math.Ceiling(widest) + context.Px(2 * LuxSpace.Space16 + LuxShape.NodeSmallSide + LuxSpace.Space14), frame.Width());
        return Open(control, control, labels, picked, choose, closed, width, Math.Max(frame.Left, origin[0] + control.Width - width));
    }

    /// <inheritdoc />
    public override void Dismiss()
    {
        Android.Views.View? decor = this.ContentView?.RootView;

        if (this._closing)
            return;
        this._closing = true;
        if (decor is null || !this.IsShowing || !this._anchor.IsAttachedToWindow)
        {
            base.Dismiss();
            return;
        }
        decor.Animate()!
            .Alpha(0f)
            .SetDuration((long)LuxMotion.Off.Duration.TotalMilliseconds)
            .SetInterpolator(Natives.Interpolator(LuxMotion.Off.Curve))!
            .WithEndAction(new Java.Lang.Runnable(() => base.Dismiss()))!
            .Start();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Opens the menu of <paramref name="labels"/> under <paramref name="anchor"/> when it fits there, otherwise above
    /// <paramref name="top"/> when it fits there, otherwise on the side with more room, shorter
    /// </summary>
    /// <param name="anchor">The view the menu opens under</param>
    /// <param name="top">The view the menu opens above: the anchor or the field it is part of</param>
    /// <param name="labels">The labels of the items</param>
    /// <param name="picked">The index of the item picked; -1 for none</param>
    /// <param name="choose">What the choice of an item does, with its index</param>
    /// <param name="closed">Runs once the menu closed</param>
    /// <param name="width">The width of the menu, in pixels</param>
    /// <param name="x">The left of the menu on the screen, in pixels</param>
    /// <returns>The menu</returns>
    private static DropdownMenu Open(
        Android.Views.View anchor, Android.Views.View top, IReadOnlyList<string> labels, int picked, Action<int> choose, Action closed, int width, int x)
    {
        Context context = anchor.Context!;
        Android.Widget.ScrollView scroll = new Android.Widget.ScrollView(context) { VerticalScrollBarEnabled = true, ClipToOutline = true };
        LinearLayout items = new LinearLayout(context) { Orientation = Orientation.Vertical };
        Android.Graphics.Rect frame = new Android.Graphics.Rect();
        int[] origin = new int[2];
        int[] above = new int[2];
        int[] window = new int[2];
        int item = context.Px(LuxSizes.RowMenu);
        int padding = context.Px(PADDING_Y);
        int gap = context.Px(GAP);
        int wanted = (int)(item * Math.Min(labels.Count, VISIBLE_ITEMS)) + 2 * padding;
        int roomBelow;
        int roomAbove;
        int height;
        int y;
        DropdownMenu? menu = null;
        Android.Views.View page;
        EventHandler<Android.Views.View.LayoutChangeEventArgs> resized;

        items.SetPadding(0, padding, 0, padding);
        for (int index = 0; index < labels.Count; index++)
        {
            int chosen = index;
            items.AddView(Item(context, labels[index], index == picked, () =>
            {
                if (menu!._closing)
                    return;
                menu.Dismiss();
                choose(chosen);
            }), new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, item));
        }
        scroll.AddView(items);

        anchor.GetWindowVisibleDisplayFrame(frame);
        anchor.GetLocationOnScreen(origin);
        top.GetLocationOnScreen(above);
        roomBelow = frame.Bottom - (origin[1] + anchor.Height + gap);
        roomAbove = above[1] - gap - frame.Top;
        if (wanted <= roomBelow || roomBelow >= roomAbove)
        {
            height = Math.Min(wanted, roomBelow);
            y = origin[1] + anchor.Height + gap;
        }
        else
        {
            height = Math.Min(wanted, roomAbove);
            y = above[1] - gap - height;
        }

        // The room is measured on the screen, the menu stands in the window of the page
        anchor.RootView!.GetLocationOnScreen(window);
        menu = new DropdownMenu(scroll, anchor, width, height, closed);
        menu.ShowAtLocation(anchor, GravityFlags.NoGravity, x - window[0], y - window[1]);

        // From Android 15 the page lays out over the display cutout, and the menu over it does as well
        if (OperatingSystem.IsAndroidVersionAtLeast(35) && scroll.RootView?.LayoutParameters is WindowManagerLayoutParams own)
        {
            own.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.Always;
            context.GetSystemService(Context.WindowService)!.JavaCast<IWindowManager>()!.UpdateViewLayout(scroll.RootView, own);
        }

        // A page that changes size, as on a rotation, moves the anchor away from the menu: the menu closes
        page = anchor.RootView!;
        resized = (_, change) =>
        {
            if (change.Right - change.Left != change.OldRight - change.OldLeft || change.Bottom - change.Top != change.OldBottom - change.OldTop)
                menu.Dismiss();
        };
        page.LayoutChange += resized;
        menu.DismissEvent += (_, _) => page.LayoutChange -= resized;
        if (picked >= 0)
            scroll.Post(() => scroll.ScrollTo(0, Math.Max(0, padding + picked * item - (height - item) / 2)));
        menu.Enter(y < origin[1]);
        return menu;
    }


    /// <summary>
    /// Fades the menu in from a scale of 0.96, growing from the field
    /// </summary>
    /// <param name="upward">The menu stands above the field, so it grows from its bottom</param>
    private void Enter(bool upward)
    {
        Android.Views.View decor = this.ContentView!.RootView!;

        decor.Alpha = 0f;
        decor.Post(() =>
        {
            decor.PivotX = decor.Width / 2f;
            decor.PivotY = upward ? decor.Height : 0f;
            decor.ScaleX = (float)LuxMotion.PopupScale;
            decor.ScaleY = (float)LuxMotion.PopupScale;
            decor.Animate()!
                .Alpha(1f).ScaleX(1f).ScaleY(1f)
                .SetDuration((long)LuxMotion.Ignite.Duration.TotalMilliseconds)
                .SetInterpolator(Natives.Interpolator(LuxMotion.Ignite.Curve))!
                .Start();
        });
    }

    /// <summary>
    /// An item of the menu: the node and the label, with the states of a row
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="label">The label</param>
    /// <param name="picked">Whether it is the item picked</param>
    /// <param name="tapped">What a tap does</param>
    /// <returns>The item</returns>
    private static Android.Views.View Item(Context context, string label, bool picked, Action tapped)
    {
        LinearLayout row = new LinearLayout(context) { Orientation = Orientation.Horizontal, Clickable = true, Focusable = true };
        TextView text = context.Text(LuxType.Body);
        int side = context.Px(LuxSpace.Space16);

        row.SetGravity(GravityFlags.CenterVertical);
        row.SetPadding(side, 0, side, 0);
        row.AddView(new NodeView(context, picked), new LinearLayout.LayoutParams(context.Px(LuxShape.NodeSmallSide), context.Px(LuxShape.NodeSmallSide)) { MarginEnd = context.Px(LuxSpace.Space14) });
        text.Text = label;
        if (picked)
            Typography.ApplyFamily(text, PICKED_WEIGHT);
        text.SetTextColor(Natives.Native(Palette.Text1));
        row.AddView(text, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        row.Selected = picked;
        LuxStates.Row(row);
        row.Click += (_, _) => tapped();
        return row;
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The node of an item: filled with <c>accent</c> for the item picked, outlined in <c>line</c> otherwise
    /// </summary>
    private sealed class NodeView : Android.Views.View
    {
        /// <summary>
        /// Whether the item is the one picked
        /// </summary>
        private readonly bool _picked;

        /// <summary>
        /// Creates the node
        /// </summary>
        /// <param name="context">The context of Android</param>
        /// <param name="picked">Whether the item is the one picked</param>
        public NodeView(Context context, bool picked)
            : base(context)
        {
            this._picked = picked;
        }

        /// <inheritdoc />
        protected override void OnDraw(Canvas canvas)
        {
            Context context = this.Context!;
            Paint paint = new Paint(PaintFlags.AntiAlias);
            float stroke = context.Px(NODE_STROKE);

            if (this._picked)
            {
                paint.Color = Natives.Native(Palette.Accent);
                LuxPaint.DrawNode(canvas, context, this.Width / 2f, this.Height / 2f, LuxShape.NodeSmallSide, paint);
                return;
            }
            paint.SetStyle(Android.Graphics.Paint.Style.Stroke);
            paint.StrokeWidth = stroke;
            paint.Color = Natives.Native(Palette.Line);
            LuxPaint.DrawNode(canvas, context, this.Width / 2f, this.Height / 2f, LuxShape.NodeSmallSide - NODE_STROKE, paint);
        }
    }

    #endregion
}
