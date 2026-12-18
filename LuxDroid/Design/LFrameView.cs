// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Geometry;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;
using Paint = Android.Graphics.Paint;
using Path = Android.Graphics.Path;

namespace LuxDroid.Design;

/// <summary>
/// The view of the L frame over the pages of an activity. The stem is the ribbon with the gradient <c>ribbon</c> at
/// <c>stem.inset</c> from the left edge (past the bars of the system and the display cutout): its curved shoulder
/// starts 12 under the status bar (8 on a landscape phone), the way back stands under the shoulder on inner pages, the
/// destinations stand in the lower half, and at the bottom the ribbon bends to the right and thins into the thread of
/// the <see cref="FootView"/>, whose axis lies 35 above the bottom bar of the system. The window keeps its size under
/// the keyboard, which covers the frame. Only the way back, the destinations, the track and the chip of the foot take a
/// touch: anywhere else the touch reaches the page under the frame.
/// </summary>
internal sealed class LFrameView : ViewGroup
{
    #region Constants

    /// <summary>
    /// How far above the axis of the foot the outer edge of the stem turns into the curve
    /// </summary>
    private const double OUTER_STRAIGHT_END = 86;

    /// <summary>
    /// How far above the axis of the foot the inner edge of the stem turns into the curve
    /// </summary>
    private const double INNER_STRAIGHT_END = 92;

    /// <summary>
    /// How far right of the outer edge of the stem the curve thins into the thread
    /// </summary>
    private const double CURVE_REACH = 130;

    /// <summary>
    /// The control points of the outer curve: the first under the end of the straight edge, as high as this above the
    /// axis
    /// </summary>
    private const double OUTER_PULL_DOWN = 20;

    /// <summary>
    /// The control points of the outer curve: the second right of the outer edge by this
    /// </summary>
    private const double OUTER_PULL_RIGHT = 56;

    /// <summary>
    /// The control points of the inner curve: the first right of the outer edge by this
    /// </summary>
    private const double INNER_PULL_RIGHT = 88;

    /// <summary>
    /// The control points of the inner curve: the second on the inner edge, as high as this above the axis
    /// </summary>
    private const double INNER_PULL_UP = 22;

    /// <summary>
    /// How far under the axis the ribbon ends where it becomes the thread
    /// </summary>
    private const double THREAD_BELOW = 1.6;

    /// <summary>
    /// How far above the axis the ribbon ends where it becomes the thread
    /// </summary>
    private const double THREAD_ABOVE = 1.4;

    /// <summary>
    /// How far under the gradient of the ribbon ends below the axis of the foot
    /// </summary>
    private const double GRADIENT_BELOW = 4;

    /// <summary>
    /// The distance of the centre of the way back from the end of the shoulder
    /// </summary>
    private const double BACK_BELOW_SHOULDER = 22;

    /// <summary>
    /// Where the last destination stands along the stem, from its top to the axis of the foot, in the lower half within
    /// reach of the thumb
    /// </summary>
    private const double LAST_DESTINATION_AT = 0.82;

    /// <summary>
    /// The smallest distance between two destinations on a short stem, and the height of their touch areas there: the
    /// chip of the destination shown keeps a little ribbon above and below it
    /// </summary>
    private const double NAV_PITCH_MIN = 31;

    #endregion

    #region Class fields

    /// <summary>
    /// What the frame shows
    /// </summary>
    private readonly LFrame _frame;

    /// <summary>
    /// The way back, at the top of the stem
    /// </summary>
    private readonly Android.Widget.ImageButton _back;

    /// <summary>
    /// The destinations, in their order
    /// </summary>
    private readonly List<NavItem> _items = [];

    /// <summary>
    /// The foot
    /// </summary>
    private readonly FootView _foot;

    /// <summary>
    /// The line a Snackbar stands 12 above: the top of the room of the foot, or of the keyboard while it is on the screen
    /// </summary>
    private readonly Android.Views.View _anchor;

    /// <summary>
    /// The outline of the stem
    /// </summary>
    private readonly Path _stem = new Path();

    /// <summary>
    /// The fill of the stem, for its height now
    /// </summary>
    private Paint? _ribbon;

    /// <summary>
    /// The bars of the system and the keyboard the frame was laid out with
    /// </summary>
    private WindowCover _edges = new WindowCover(new Thickness(), 0);

    /// <summary>
    /// The height of the window the frame was measured with, in pixels
    /// </summary>
    private int _windowHeight;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the frame
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="frame">What the frame shows</param>
    public LFrameView(Context context, LFrame frame)
        : base(context)
    {
        int padding = context.Px((LuxSizes.TouchMin - LuxSizes.Icon) / 2);

        this._frame = frame;
        this.SetWillNotDraw(false);
        this.SetClipChildren(false);
        this.ImportantForAccessibility = ImportantForAccessibility.No;
        this._back = new Android.Widget.ImageButton(context) { Background = null };
        this._back.Show(LuxIcons.Back, Palette.OnRibbon);
        this._back.SetPadding(padding, padding, padding, padding);
        LuxStates.OnRibbon(this._back);
        this._back.Click += (_, _) => _ = this._frame.Back?.Go();
        this.AddView(this._back);
        this._foot = new FootView(context, frame);
        this.AddView(this._foot);
        this._anchor = new Android.Views.View(context) { Visibility = ViewStates.Invisible };
        this.AddView(this._anchor);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        this._frame.Changed += this.Update;
        this._frame.FootChanged += this._foot.Update;
        this._frame.PlayerOpenChanged += this._foot.Fade;
        this.ViewTreeObserver!.GlobalLayout += this.FollowBars;
        this.Update();
        this._foot.Update();
        this._foot.Alpha = this._frame.PlayerOpen ? 0 : 1;
    }

    /// <inheritdoc />
    protected override void OnDetachedFromWindow()
    {
        this._frame.Changed -= this.Update;
        this._frame.FootChanged -= this._foot.Update;
        this._frame.PlayerOpenChanged -= this._foot.Fade;
        this.ViewTreeObserver!.GlobalLayout -= this.FollowBars;
        base.OnDetachedFromWindow();
    }

    /// <inheritdoc />
    /// <remarks>
    /// The frame is as tall as the window, also when the window gives the keyboard the room under the pages
    /// </remarks>
    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        int width = MeasureSpec.GetSize(widthMeasureSpec);
        int height;

        this._windowHeight = this.RootView!.Height;
        height = Math.Max(MeasureSpec.GetSize(heightMeasureSpec), this._windowHeight);
        this.SetMeasuredDimension(width, height);
    }

    /// <inheritdoc />
    protected override void OnLayout(bool changed, int left, int top, int right, int bottom)
    {
        Context context = this.Context!;
        float density = context.Density();
        double width = (right - left) / density;
        double height = (bottom - top) / density;
        WindowClass window = WindowClasses.ForApp(width, height);
        LuxFrame frame = LuxFrame.For(window);
        StemShoulder shoulder = StemShoulder.For(window);
        double x0;
        double x1;
        double middle;
        double stemTop;
        double axis;
        double railTop;
        double railBottom;
        double backAt;
        double first;
        double side;
        double low;
        double high;
        double highestBack;
        double lowestDestination;
        ChipGeometry chip = ChipGeometry.For(frame.NavChip);
        double pitch = frame.NavPitch;
        int count = this._items.Count;

        this._edges = WindowEdges.Read(this) ?? this._edges;
        x0 = this._edges.Bars.Left + frame.StemInset;
        x1 = x0 + frame.StemWidth;
        middle = x0 + frame.StemWidth / 2;
        stemTop = this._edges.Bars.Top + shoulder.Top;
        axis = height - this._edges.Bars.Bottom - LFrame.FOOT_AXIS;
        railTop = stemTop + shoulder.Height;
        railBottom = axis - INNER_STRAIGHT_END;

        this.Outline(context, shoulder, x0, x1, stemTop, axis);
        this._ribbon = LuxPaint.Ribbon(context.Px(stemTop), context.Px(axis + GRADIENT_BELOW));

        // The way back keeps its place also on the first pages, so the destinations stay where they are on a push. On a
        // short stem, as in landscape, the destinations go down into the curve as far as it holds the chip of the one
        // shown with its pins, and the way back goes up into the shoulder above them, no higher than where the outer edge
        // of the shoulder passes the left side of its icon, so the icon stays whole on the ribbon; past that the
        // destinations come closer, down to NAV_PITCH_MIN, and only below it they go lower. The lowest destination
        // stands where the outer edge of the curve, moved inwards by a radius, passes the centre of the lower left corner
        // of the chip, or of the rounded end of its lower left pin
        lowestDestination = axis;
        foreach ((double x, double radius, double drop) in new (double, double, double)[]
                 {
                     ((frame.StemWidth - frame.NavChip) / 2 + chip.CornerRadius, chip.CornerRadius, frame.NavChip / 2 - chip.CornerRadius),
                     (frame.StemWidth / 2 - chip.PinPitch, chip.PinWidth / 2, frame.NavChip / 2 + chip.PinOffset + chip.PinLength - chip.PinWidth / 2),
                 })
        {
            double edge = axis + THREAD_BELOW - radius;

            low = 0;
            high = 1;
            for (int step = 0; step < 24; step++)
            {
                double t = (low + high) / 2;
                double u = 1 - t;
                double dx = 6 * u * t * OUTER_PULL_RIGHT + 3 * t * t * (CURVE_REACH - OUTER_PULL_RIGHT);
                double dy = 3 * u * u * (OUTER_STRAIGHT_END - OUTER_PULL_DOWN) + 6 * u * t * (OUTER_PULL_DOWN + THREAD_BELOW);
                double normal = Math.Sqrt(dx * dx + dy * dy);

                if (3 * u * t * t * OUTER_PULL_RIGHT + t * t * t * CURVE_REACH + radius * dy / normal < x)
                {
                    low = t;
                }
                else
                {
                    high = t;
                    edge = axis - OUTER_STRAIGHT_END + 3 * u * u * t * (OUTER_STRAIGHT_END - OUTER_PULL_DOWN)
                        + (3 * u * t * t + t * t * t) * (OUTER_STRAIGHT_END + THREAD_BELOW) - radius * dx / normal;
                }
            }
            lowestDestination = Math.Min(lowestDestination, edge - drop);
        }
        side = (frame.StemWidth - LuxSizes.Icon) / 2;
        low = 0;
        high = 1;
        for (int step = 0; step < 24; step++)
        {
            double t = (low + high) / 2;
            double u = 1 - t;

            if (frame.StemWidth * u * u * u + 3 * u * u * t * (frame.StemWidth - shoulder.InnerPull) > side)
                low = t;
            else
                high = t;
        }
        highestBack = stemTop + 3 * (1 - high) * (1 - high) * high * shoulder.TopDrop + 3 * (1 - high) * high * high * shoulder.OuterDrop
            + high * high * high * shoulder.Height + LuxSizes.Icon / 2;
        backAt = railTop + BACK_BELOW_SHOULDER;
        first = stemTop + LAST_DESTINATION_AT * (axis - stemTop) - (count - 1) * pitch;
        first = Math.Min(first, railBottom - (count - 1) * pitch);
        first = Math.Max(first, backAt + (LuxSizes.TouchMin + pitch) / 2);
        first = Math.Min(first, lowestDestination - (count - 1) * pitch);
        backAt = Math.Max(Math.Min(backAt, first - (LuxSizes.TouchMin + pitch) / 2), highestBack);
        if (first < backAt + (LuxSizes.TouchMin + pitch) / 2)
        {
            double last = first + (count - 1) * pitch;

            pitch = Math.Max((last - backAt - LuxSizes.TouchMin / 2) / (count - 0.5), NAV_PITCH_MIN);
            first = last - (count - 1) * pitch;
        }
        first = Math.Max(first, backAt + (LuxSizes.TouchMin + pitch) / 2);
        Place(this._back, context, middle, backAt, LuxSizes.TouchMin, LuxSizes.TouchMin);
        for (int index = 0; index < count; index++)
        {
            this._items[index].Fit(frame);
            Place(this._items[index], context, middle, first + index * pitch, LuxSizes.TouchMin, pitch);
        }

        this._foot.Fit(frame, this._stem, this._edges.Bars.Left, x0 + CURVE_REACH, this._edges.Bars.Right);
        this._foot.Measure(MeasureSpec.MakeMeasureSpec(right - left, MeasureSpecMode.Exactly),
            MeasureSpec.MakeMeasureSpec(bottom - top - context.Px(axis - FootView.ABOVE_AXIS), MeasureSpecMode.Exactly));
        this._foot.Layout(0, context.Px(axis - FootView.ABOVE_AXIS), right - left, bottom - top);
        Place(this._anchor, context, width / 2, height - (this._edges.Keyboard > 0 ? this._edges.Keyboard : LFrame.Reserved(this._edges, frame)), 1, 1);
    }

    /// <inheritdoc />
    protected override void OnDraw(Canvas canvas)
    {
        if (this._ribbon is not null)
            canvas.DrawPath(this._stem, this._ribbon);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Lays <paramref name="view"/> out centred on a point
    /// </summary>
    /// <param name="view">The view</param>
    /// <param name="context">The context of Android</param>
    /// <param name="x">The centre, in dp</param>
    /// <param name="y">The centre, in dp</param>
    /// <param name="width">The width, in dp</param>
    /// <param name="height">The height, in dp</param>
    private static void Place(Android.Views.View view, Context context, double x, double y, double width, double height)
    {
        int left = context.Px(x - width / 2);
        int top = context.Px(y - height / 2);

        view.Measure(MeasureSpec.MakeMeasureSpec(context.Px(width), MeasureSpecMode.Exactly), MeasureSpec.MakeMeasureSpec(context.Px(height), MeasureSpecMode.Exactly));
        view.Layout(left, top, left + view.MeasuredWidth, top + view.MeasuredHeight);
    }

    /// <summary>
    /// Traces the outline of the stem: down from the shoulder along the outer edge, around the curve into the thread
    /// of the foot, and back up the inner edge
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="shoulder">The shoulder of the window class</param>
    /// <param name="x0">The outer edge, in dp</param>
    /// <param name="x1">The inner edge, in dp</param>
    /// <param name="top">The top of the stem, in dp</param>
    /// <param name="axis">The axis of the foot, in dp</param>
    private void Outline(Context context, StemShoulder shoulder, double x0, double x1, double top, double axis)
    {
        double end = x0 + CURVE_REACH;

        this._stem.Reset();
        this._stem.MoveTo(context.Px(x1), context.Px(top));
        this._stem.CubicTo(context.Px(x1 - shoulder.InnerPull), context.Px(top + shoulder.TopDrop), context.Px(x0), context.Px(top + shoulder.OuterDrop),
            context.Px(x0), context.Px(top + shoulder.Height));
        this._stem.LineTo(context.Px(x0), context.Px(axis - OUTER_STRAIGHT_END));
        this._stem.CubicTo(context.Px(x0), context.Px(axis - OUTER_PULL_DOWN), context.Px(x0 + OUTER_PULL_RIGHT), context.Px(axis + THREAD_BELOW),
            context.Px(end), context.Px(axis + THREAD_BELOW));
        this._stem.LineTo(context.Px(end), context.Px(axis - THREAD_ABOVE));
        this._stem.CubicTo(context.Px(x0 + INNER_PULL_RIGHT), context.Px(axis - THREAD_ABOVE), context.Px(x1), context.Px(axis - INNER_PULL_UP),
            context.Px(x1), context.Px(axis - INNER_STRAIGHT_END));
        this._stem.Close();
    }

    /// <summary>
    /// Shows the mode, the destinations, the one shown and the way back of the frame
    /// </summary>
    private void Update()
    {
        IReadOnlyList<FrameDestination> destinations = this._frame.Mode == FrameMode.Tabs ? this._frame.Destinations : [];
        FrameBack? back = this._frame.Back;

        this.Visibility = this._frame.Mode == FrameMode.Hidden ? ViewStates.Gone : ViewStates.Visible;
        if (destinations.Count != this._items.Count)
        {
            foreach (NavItem item in this._items)
                this.RemoveView(item);
            this._items.Clear();
            foreach (FrameDestination destination in destinations)
            {
                NavItem item = new NavItem(this.Context!, destination);
                this._items.Add(item);
                this.AddView(item);
            }
            this.RequestLayout();
        }
        for (int index = 0; index < this._items.Count; index++)
            this._items[index].Selected = index == this._frame.Selected;

        this._back.Visibility = back is null ? ViewStates.Gone : ViewStates.Visible;
        this._back.ContentDescription = back?.Name;
        this._foot.Update();
    }

    /// <summary>
    /// Lays the frame out again when the bars of the system or the keyboard moved, as after a change of the navigation
    /// of the system, or when the window has a new height: on a turn of the screen the frame is measured before the
    /// window takes its new size
    /// </summary>
    /// <param name="sender">The observer of the layout</param>
    /// <param name="args">The arguments of the event</param>
    private void FollowBars(object? sender, EventArgs args)
    {
        WindowCover? edges = WindowEdges.Read(this);

        if ((edges is not null && edges != this._edges) || this.RootView!.Height != this._windowHeight)
            this.RequestLayout();
    }

    #endregion

    #region Properties

    /// <summary>
    /// The line a Snackbar stands 12 above: the top of the room of the foot, or of the keyboard while it is on the screen
    /// </summary>
    public Android.Views.View SnackbarAnchor
    {
        get { return this._anchor; }
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// A destination on the stem: its icon in <c>on-ribbon</c>, or, while shown, the chip of the active destination
    /// scooped into the ribbon with the icon in <c>accent</c>. The name is for assistive technologies.
    /// </summary>
    private sealed class NavItem : FrameLayout
    {
        #region Class fields

        /// <summary>
        /// The icon while the destination is not shown
        /// </summary>
        private readonly ImageView _icon;

        /// <summary>
        /// The chip while the destination is shown
        /// </summary>
        private readonly ChipView _chip;

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the destination
        /// </summary>
        /// <param name="context">The context of Android</param>
        /// <param name="destination">The destination</param>
        public NavItem(Context context, FrameDestination destination)
            : base(context)
        {
            this.ContentDescription = destination.Name;
            this.Clickable = true;
            this.Focusable = true;
            this.SetClipChildren(false);
            LuxStates.OnRibbon(this);
            this.Click += (_, _) => destination.Go();
            this._icon = new ImageView(context);
            this._icon.Show(destination.Icon, Palette.OnRibbon);
            this._icon.ImportantForAccessibility = ImportantForAccessibility.No;
            this.AddView(this._icon);
            this._chip = new ChipView(context, LuxChips.Nav, ChipState.Nav) { Icon = destination.Icon };
            this._chip.ImportantForAccessibility = ImportantForAccessibility.No;
            this.AddView(this._chip);
        }

        #endregion

        #region Public methods

        /// <summary>
        /// Takes the measures of the destinations of <paramref name="frame"/>: the icon of <c>nav.icon</c>, the chip of
        /// <c>nav.chip</c> with an icon 2 smaller
        /// </summary>
        /// <param name="frame">The measures of the frame</param>
        public void Fit(LuxFrame frame)
        {
            Context context = this.Context!;
            int icon = context.Px(frame.NavIcon);
            int chip = context.Px(frame.NavChip + 2 * ChipView.Reach(frame.NavChip));

            this._icon.LayoutParameters = new LayoutParams(icon, icon, GravityFlags.Center);
            this._chip.LayoutParameters = new LayoutParams(chip, chip, GravityFlags.Center);
            this._chip.Side = frame.NavChip;
            this._chip.IconSide = frame.NavIcon - 2;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Whether the destination is shown
        /// </summary>
        public override bool Selected
        {
            get { return base.Selected; }
            set
            {
                base.Selected = value;
                this._icon.Visibility = value ? ViewStates.Invisible : ViewStates.Visible;
                this._chip.Visibility = value ? ViewStates.Visible : ViewStates.Invisible;
            }
        }

        #endregion
    }

    #endregion
}
