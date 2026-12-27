// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Graphics.Drawables;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// What a page shows: its header and its body, inside the margins of the frame (<c>content.left</c> and
/// <c>content.right</c> of the class of the window, past the bars of the system and the display cutout), from under the
/// status bar down to the room of the foot, or to 12 above the keyboard, which covers the frame. A page or a pane hosts
/// it as it is: in a pane of a <see cref="PaneHost"/> the side towards the other pane keeps its half of the room between
/// them. The body takes the whole width of the content on every window. Over the top of the body, once it is scrolled, a fade of <c>surface.bg</c> 24 high; over its bottom,
/// above the foot, a fade 40 high. Without a header the content takes the whole room between the bars of the system,
/// for the pages that draw their own frame. The content keeps clear of the bars by itself, from the insets
/// of the window as they are when it lays out: the safe area of MAUI reaches a page pushed only after its first frames,
/// which then draw under the navigation bar and move up at the end of the transition.
/// </summary>
public sealed class PageContent : Grid
{
    #region Constants

    /// <summary>
    /// The height of the fade over the top of the body scrolled
    /// </summary>
    private const double TOP_FADE = 24;

    /// <summary>
    /// The distance of the end of the content from the keyboard
    /// </summary>
    private const double KEYBOARD_GAP = LuxSpace.Space12;


    #endregion

    #region Class fields

    /// <summary>
    /// The measures of the window
    /// </summary>
    private readonly WindowMetrics _metrics;

    /// <summary>
    /// The header; null for content in the whole room between the bars
    /// </summary>
    private readonly PageHeader? _header;

    /// <summary>
    /// The fade over the top of the body scrolled
    /// </summary>
    private readonly Fade _fade = new Fade(GradientDrawable.Orientation.TopBottom!) { HeightRequest = TOP_FADE, VerticalOptions = LayoutOptions.Start, InputTransparent = true, IsVisible = false };

    /// <summary>
    /// The fade over the bottom of the body, above the foot
    /// </summary>
    private readonly Fade _bottomFade = new Fade(GradientDrawable.Orientation.BottomTop!) { HeightRequest = LuxSizes.ScrollFade, VerticalOptions = LayoutOptions.End, InputTransparent = true };

    /// <summary>
    /// The body, under the header
    /// </summary>
    private View? _body;

    /// <summary>
    /// The view that scrolls the body, once the content follows it
    /// </summary>
    private View? _scroller;

    /// <summary>
    /// The margins of the frame at the sides of the content
    /// </summary>
    private Thickness _sides;

    /// <summary>
    /// The body reaches the right edge of the window
    /// </summary>
    private bool _bodyToEdge;


    /// <summary>
    /// The room the content takes
    /// </summary>
    private PanePart _pane;


    #endregion

    #region Constructor

    /// <summary>
    /// Creates the content
    /// </summary>
    /// <param name="header">The header; null for content in the whole room between the bars of the system, without the
    /// margins of the frame</param>
    public PageContent(PageHeader? header)
    {
        this._metrics = IPlatformApplication.Current!.Services.GetRequiredService<WindowMetrics>();
        this._header = header;
        this.RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)];
        this.SafeAreaEdges = SafeAreaEdges.None;
        // On the first frame of a push every view at the edges would pad itself again
        this.DescendantAdded += Unpadded;
        if (header is not null)
        {
            // The header of a detail lies over the body, under the fade it brings down with it
            this.Add(header, 0, header.OverBody ? 1 : 0);
            this.Add(this._fade, 0, 1);
            this.Add(this._bottomFade, 0, 1);
        }
        this.Fit();
        // A turn of the screen moves the bars and changes the class of the window, the keyboard takes the bottom; both
        // lay the window out again
        WindowEdges.Follow(this, this.Fit);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Follows the scrolling of the body in <paramref name="scroll"/>: the header steps down and the fade shows. Its
    /// end scrolls clear of the fade over the bottom
    /// </summary>
    /// <param name="scroll">The view that scrolls the body</param>
    public void Follow(ScrollView scroll)
    {
        this._scroller = scroll;
        scroll.Padding = new Thickness(0, 0, 0, LuxSizes.ScrollFade);
        scroll.Scrolled += (_, scrolled) => this.Scrolled(scrolled.ScrollY);
    }

    /// <summary>
    /// Follows the scrolling of the body in <paramref name="list"/>: the header steps down and the fade shows. Its last
    /// row scrolls clear of the fade over the bottom
    /// </summary>
    /// <param name="list">The list that scrolls the body</param>
    public void Follow(ItemsView list)
    {
        this._scroller = list;
        list.HandlerChanged += (_, _) =>
        {
            if (list.Handler?.PlatformView is not AndroidX.RecyclerView.Widget.RecyclerView rows)
                return;
            rows.SetClipToPadding(false);
            rows.SetPadding(rows.PaddingLeft, rows.PaddingTop, rows.PaddingRight, rows.Context!.Px(LuxSizes.ScrollFade));
        };
        // The offset of MAUI adds up the moves of the list and misses its jumps, as those of the letter index: the one of
        // Android follows both
        list.Scrolled += (_, _) =>
        {
            AndroidX.RecyclerView.Widget.RecyclerView rows = (AndroidX.RecyclerView.Widget.RecyclerView)list.Handler!.PlatformView!;
            this.Scrolled(rows.ComputeVerticalScrollOffset() / rows.Context!.Density());
        };
    }

    /// <summary>
    /// Shows the header that lies over the top of the body, with the fade under it, once the title the body carries
    /// scrolled under it, as in a detail
    /// </summary>
    /// <param name="shown">The title of the body is under the header</param>
    public void ShowHeader(bool shown)
    {
        this._header?.IsVisible = shown;
        this._fade.TranslationY = shown ? PageHeader.SCROLLED_ROW : 0;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    /// <remarks>
    /// The margins follow the window before its content measures: on a turn of the screen the rows of a list measured
    /// within the margins of the turn before stay that narrow
    /// </remarks>
    protected override Size MeasureOverride(double widthConstraint, double heightConstraint)
    {
        this.Fit();
        return base.MeasureOverride(widthConstraint, heightConstraint);
    }

    #endregion

    #region Internal methods

    /// <summary>
    /// Keeps a view added under a view that pads itself for the bars of the system from padding itself again
    /// </summary>
    /// <param name="sender">The view that pads itself</param>
    /// <param name="added">The view added</param>
    internal static void Unpadded(object? sender, ElementEventArgs added)
    {
        switch (added.Element)
        {
            case Layout layout:
                layout.SafeAreaEdges = SafeAreaEdges.None;
                break;
            case ScrollView scroll:
                scroll.SafeAreaEdges = SafeAreaEdges.None;
                break;
            case ContentView view:
                view.SafeAreaEdges = SafeAreaEdges.None;
                break;
            case Border border:
                border.SafeAreaEdges = SafeAreaEdges.None;
                break;
        }
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The body is scrolled by <paramref name="offset"/>
    /// </summary>
    /// <param name="offset">How far the body is scrolled</param>
    private void Scrolled(double offset)
    {
        this._header?.Follow(offset);
        this._fade.IsVisible = offset > 0;
    }

    /// <summary>
    /// Keeps the content within the margins of the frame and clear of the bars of the system, of the foot and of the
    /// keyboard, as the window has them now
    /// </summary>
    private void Fit()
    {
        WindowCover? edges = WindowEdges.Read();
        LuxFrame frame;
        double bottom;
        double left;
        double right;
        double start;
        double end;

        if (edges is null)
            return;

        if (this._header is null)
        {
            this.Padding = new Thickness(edges.Bars.Left, edges.Bars.Top, edges.Bars.Right, Math.Max(edges.Bars.Bottom, edges.Keyboard));
            return;
        }

        // The class of the window from its size now, together with the bars: rows laid out once with the margins of the
        // class before stay narrower than their list
        this._metrics.Refresh();
        frame = this._metrics.Frame;
        bottom = edges.Keyboard > 0 ? edges.Keyboard + KEYBOARD_GAP : LFrame.Reserved(edges, frame);
        left = this._pane == PanePart.Detail ? 0 : edges.Bars.Left;
        right = this._pane == PanePart.Master ? 0 : edges.Bars.Right;
        start = this._pane == PanePart.Detail ? PaneHost.HALF_GAP : frame.ContentLeft;
        end = this._pane == PanePart.Master ? PaneHost.HALF_GAP : frame.ContentRight;
        this.Padding = new Thickness(left, edges.Bars.Top, right, bottom);
        this._sides = new Thickness(start, 0, end, 0);
        this._header.Margin = new Thickness(start - this._header.Padding.Left, 0, end - PageHeader.REACH, 0);
        this._fade.Margin = this.FadeMargin;
        this._bottomFade.Margin = this.FadeMargin;
        this._bottomFade.IsVisible = edges.Keyboard == 0;
        this._header.Fit(this._metrics.Class);
        this._body?.Margin = this.BodyMargin;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The body reaches the right edge of the window past <c>content.right</c>, for rows that run out of the window
    /// as the shelves, whose ends keep <c>content.right</c> by themselves; false for a body inside the margins
    /// </summary>
    public bool BodyToEdge
    {
        set
        {
            this._bodyToEdge = value;
            this._body?.Margin = this.BodyMargin;
            this._fade.Margin = this.FadeMargin;
            this._bottomFade.Margin = this.FadeMargin;
        }
    }

    /// <summary>
    /// The room the content takes: the whole content, or a pane of a <see cref="PaneHost"/>
    /// </summary>
    public PanePart Pane
    {
        get => this._pane;
        set
        {
            this._pane = value;
            this.Fit();
        }
    }

    /// <summary>
    /// The margin of the body: the margins of the frame, without the right one for a body that reaches the edge
    /// </summary>
    private Thickness BodyMargin
    {
        get { return this._bodyToEdge ? new Thickness(this._sides.Left, 0, 0, 0) : this._sides; }
    }

    /// <summary>
    /// The margin of the fades of the body, which cover the glow of a tile at its left edge too
    /// </summary>
    private Thickness FadeMargin
    {
        get { return new Thickness(this.BodyMargin.Left - TileView.Reach, 0, this.BodyMargin.Right, 0); }
    }

    /// <summary>
    /// The view of Android that scrolls the body; null before the content follows one and before its handler
    /// </summary>
    internal Android.Views.View? PlatformScroller
    {
        get { return this._scroller?.Handler?.PlatformView as Android.Views.View; }
    }

    /// <summary>
    /// A finger drags the view that scrolls the body: a scroll view takes every vertical drag over it, a list tells its
    /// drag from the jumps of the letter index and from the rows a finger moves
    /// </summary>
    internal bool ScrollerDragged
    {
        get
        {
            return this._scroller is not ItemsView list
                || (list.Handler?.PlatformView as AndroidX.RecyclerView.Widget.RecyclerView)?.ScrollState == AndroidX.RecyclerView.Widget.RecyclerView.ScrollStateDragging;
        }
    }

    /// <summary>
    /// The header; null for content in the whole room between the bars of the system
    /// </summary>
    public PageHeader? Header
    {
        get { return this._header; }
    }

    /// <summary>
    /// The body, under the header, within the margins of the frame its own margin stands for; a new one replaces the one
    /// before
    /// </summary>
    public View Body
    {
        set
        {
            if (this._body is not null)
                this.Remove(this._body);
            this._body = value;
            value.Margin = this.BodyMargin;
            // Under the fade
            this.Insert(0, value);
            this.SetRow((IView)value, 1);
        }
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// A fade of <c>surface.bg</c> to transparent
    /// </summary>
    /// <param name="from">The direction of the fade, from <c>surface.bg</c> to transparent</param>
    private sealed class Fade(GradientDrawable.Orientation from) : NativeView
    {
        #region Internal methods

        /// <inheritdoc />
        protected internal override Android.Views.View Build(IMauiContext context)
        {
            Android.Graphics.Color background = Natives.Native(Palette.SurfaceBg);

            return new Android.Views.View(context.Context!)
            {
                Background = new GradientDrawable(from, [background.ToArgb(), Android.Graphics.Color.Argb(0, background.R, background.G, background.B).ToArgb()]),
            };
        }

        #endregion
    }

    #endregion
}
