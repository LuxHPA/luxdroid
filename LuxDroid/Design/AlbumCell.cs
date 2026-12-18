// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Views;
using Android.Widget;
using AndroidX.RecyclerView.Widget;
using LuxHPA.Design.Geometry;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// An album cell of a grid: the square cover as wide as the cell, the title under it, and under the title the artist in
/// <c>type.secondary</c> with the format in <c>type.mono</c> at the end. The cell of the album that plays, and the chosen cell of a master, whose page stands in the
/// detail, have a light 3 dp thick at the base of their cover. The title and the artist that do not fit scroll while the
/// album plays, and are cut with «…» otherwise. A tap and a long press do what the cell is given.
/// </summary>
public sealed class AlbumCellView : LinearLayout
{
    #region Constants

    /// <summary>
    /// The room between the cover and the title
    /// </summary>
    private const double TITLE_GAP = 9;

    /// <summary>
    /// The title of a cell
    /// </summary>
    private static readonly LuxTypeStyle TITLE = new LuxTypeStyle("cell.title", LuxFontFamily.Sans, 14, 19, 550);

    /// <summary>
    /// The thickness of the light under the cover of a lit cell
    /// </summary>
    private const double LIGHT = 3;

    #endregion

    #region Class fields

    /// <summary>
    /// The cover
    /// </summary>
    private readonly CoverView _cover;

    /// <summary>
    /// The title
    /// </summary>
    private readonly TextView _title;

    /// <summary>
    /// The artist
    /// </summary>
    private readonly TextView _artist;

    /// <summary>
    /// The format
    /// </summary>
    private readonly TextView _format;

    /// <summary>
    /// The light under the cover of a lit cell
    /// </summary>
    private readonly Android.Graphics.Paint _light;

    /// <summary>
    /// The cell is lit: its album plays, or it is the chosen one of a master
    /// </summary>
    private bool _lit;

    /// <summary>
    /// What a tap does
    /// </summary>
    private Action? _tapped;

    /// <summary>
    /// What a long press does, from the cell; null for nothing
    /// </summary>
    private Action? _longPressed;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the cell
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="covers">Where the covers come from</param>
    /// <param name="coverSide">The side in dp asked of <paramref name="covers"/> for the cover</param>
    public AlbumCellView(Context context, ICoverSource covers, double coverSide)
        : base(context)
    {
        this.Orientation = Orientation.Vertical;
        this.SetWillNotDraw(false);
        LuxPaint.Glowing(this);
        this._light = LuxPaint.Thread(context, Palette.Accent);
        this._light.StrokeWidth = context.Px(LIGHT);
        this._light.StrokeCap = Android.Graphics.Paint.Cap.Butt;
        this.Clickable = true;
        this.LongClickable = true;
        LuxStates.Row(this);
        this.Click += (_, _) => this._tapped?.Invoke();
        this.LongClick += (_, _) => this._longPressed?.Invoke();

        this._cover = new CoverView(context, covers, coverSide);
        this.AddView(this._cover, new LayoutParams(ViewGroup.LayoutParams.MatchParent, 0));
        this._title = context.RowText(TITLE);
        this._artist = context.RowText(LuxType.Secondary);
        this._format = context.Text(LuxType.Mono);
        this.AddView(this._title, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = context.Px(TITLE_GAP) });
        LinearLayout line = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        line.SetGravity(GravityFlags.CenterVertical);
        line.AddView(this._artist, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        line.AddView(this._format, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { MarginStart = context.Px(LuxSpace.Space8) });
        this.AddView(line, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Shows an album
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="artist">The artist; null for none</param>
    /// <param name="format">The format; null for none</param>
    /// <param name="imageKey">The key of the cover; null for none</param>
    /// <param name="icon">The icon of the placeholder of the cover</param>
    /// <param name="current">The album plays</param>
    /// <param name="chosen">The cell is the chosen one of a master</param>
    /// <param name="tapped">What a tap does</param>
    /// <param name="longPressed">What a long press does; null for nothing</param>
    public void Show(string title, string? artist, string? format, string? imageKey, LuxIcon icon, bool current, bool chosen, Action tapped, Action? longPressed)
    {
        this._lit = current || chosen;
        this.Invalidate();
        this._tapped = tapped;
        this._longPressed = longPressed;
        this._title.Text = title;
        this._title.SetTextColor(Natives.Native(Palette.Text1));
        this._artist.Text = artist;
        this._artist.Visibility = string.IsNullOrEmpty(artist) ? ViewStates.Invisible : ViewStates.Visible;
        this._artist.SetTextColor(Natives.Native(Palette.Text2));
        this._title.Scrolls(current);
        this._artist.Scrolls(current);
        this._format.Text = format;
        this._format.Visibility = string.IsNullOrEmpty(format) ? ViewStates.Gone : ViewStates.Visible;
        this._format.SetTextColor(Natives.Native(Palette.Text2));
        this._cover.Show(imageKey, icon);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        int side = MeasureSpec.GetSize(widthMeasureSpec);

        // The cover is square, as wide as the cell
        if (this._cover.LayoutParameters!.Height != side)
            this._cover.LayoutParameters.Height = side;
        if (MeasureSpec.GetMode(widthMeasureSpec) == MeasureSpecMode.AtMost)
            widthMeasureSpec = MeasureSpec.MakeMeasureSpec(side, MeasureSpecMode.Exactly);
        base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
    }

    /// <inheritdoc />
    protected override void DispatchDraw(Android.Graphics.Canvas canvas)
    {
        float y;

        base.DispatchDraw(canvas);
        if (!this._lit)
            return;

        y = this._cover.Bottom + this._light.StrokeWidth / 2f;
        LuxPaint.DrawLight(canvas, this.Context!, this._light, this._cover.Left, this._cover.Right, y);
    }

    #endregion
}

/// <summary>
/// The layout of a grid of cells, with the gaps of the window class: a portrait phone has 2 columns, a landscape phone 5,
/// a portrait tablet 4, 5 from a width of 720; a landscape tablet as many as fit cells of at least 164 dp. The grid gives
/// its gaps to the list of Android itself, between the cells only, so that the list keeps no padding and a fling runs
/// its whole length across the rows.
/// </summary>
public sealed class CellGrid : GridItemsLayout
{
    #region Constants

    /// <summary>
    /// The columns of a portrait phone
    /// </summary>
    private const int PHONE_PORTRAIT_COLUMNS = 2;

    /// <summary>
    /// The columns of a landscape phone
    /// </summary>
    private const int PHONE_LANDSCAPE_COLUMNS = 5;

    /// <summary>
    /// The columns of a portrait tablet
    /// </summary>
    private const int TABLET_PORTRAIT_COLUMNS = 4;

    /// <summary>
    /// The width of the window from which a portrait tablet has one column more
    /// </summary>
    private const double TABLET_PORTRAIT_WIDE = 720;

    #endregion

    #region Class fields

    /// <summary>
    /// The measures of the window, for its class
    /// </summary>
    private readonly WindowMetrics _metrics;

    /// <summary>
    /// The room between two columns, in dp
    /// </summary>
    private double _gapX;

    /// <summary>
    /// The room between two rows, in dp
    /// </summary>
    private double _gapY;

    /// <summary>
    /// The list of Android the grid gives its gaps to, once it is given them
    /// </summary>
    private RecyclerView? _cells;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the layout, of one column until it is fitted
    /// </summary>
    public CellGrid()
        : base(1, ItemsLayoutOrientation.Vertical)
    {
        this._metrics = IPlatformApplication.Current!.Services.GetRequiredService<WindowMetrics>();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Fits the columns and the gaps to <paramref name="width"/>
    /// </summary>
    /// <param name="width">The width the columns fit, in dp</param>
    public void Fit(double width)
    {
        bool tablet = this._metrics.IsTablet;
        double gap = tablet ? LuxSizes.GridGapXTablet : LuxSizes.GridGapX;
        int span = this._metrics.Class switch
        {
            WindowClass.PhonePortrait => PHONE_PORTRAIT_COLUMNS,
            WindowClass.PhoneLandscape => PHONE_LANDSCAPE_COLUMNS,
            WindowClass.TabletPortrait => TABLET_PORTRAIT_COLUMNS + (this._metrics.Width >= TABLET_PORTRAIT_WIDE ? 1 : 0),
            _ => Math.Max(1, (int)((width + gap) / (LuxSizes.GridCellMinTablet + gap))),
        };

        double gapY = tablet ? LuxSizes.GridGapYTablet : LuxSizes.GridGapY;

        if (width <= 0)
            return;
        if (gap == this._gapX && gapY == this._gapY && span == this.Span)
            return;
        this._gapX = gap;
        this._gapY = gapY;
        this.Span = span;
        this._cells?.InvalidateItemDecorations();
    }

    /// <summary>
    /// Gives the cells of <paramref name="cells"/> the gaps of the grid, and the room above the first row of cells
    /// </summary>
    /// <param name="cells">The list of Android that shows the grid</param>
    /// <param name="top">The room above the first row of cells, in dp; null for the room between two rows, under a
    /// heading that spans the grid</param>
    public void Space(RecyclerView cells, double? top)
    {
        this._cells = cells;
        cells.AddItemDecoration(new CellGaps(this, top));
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The gaps of the cells: each column takes its share of the gaps between the columns, so that the columns are as
    /// wide as each other and the outer ones touch the sides; each row after the first stands a gap under the one before.
    /// A view that spans the grid, as a heading, has none.
    /// </summary>
    private sealed class CellGaps : RecyclerView.ItemDecoration
    {
        #region Class fields

        /// <summary>
        /// The grid, with its gaps
        /// </summary>
        private readonly CellGrid _grid;

        /// <summary>
        /// The room above the first row of cells, in dp; null for the room between two rows
        /// </summary>
        private readonly double? _top;

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the gaps
        /// </summary>
        /// <param name="grid">The grid, with its gaps</param>
        /// <param name="top">The room above the first row of cells, in dp; null for the room between two rows</param>
        public CellGaps(CellGrid grid, double? top)
        {
            this._grid = grid;
            this._top = top;
        }

        #endregion

        #region Public methods

        /// <inheritdoc />
        public override void GetItemOffsets(Android.Graphics.Rect outRect, Android.Views.View view, RecyclerView parent, RecyclerView.State state)
        {
            Context context = parent.Context!;
            int position = parent.GetChildAdapterPosition(view);
            int gapX = context.Px(this._grid._gapX);
            int span;
            int column;
            int rowStart;
            bool firstRow;

            if (position < 0 || parent.GetLayoutManager() is not GridLayoutManager grid || view.LayoutParameters is not GridLayoutManager.LayoutParams cell)
                return;
            span = grid.SpanCount;
            if (cell.SpanSize >= span)
                return;

            column = cell.SpanIndex;
            rowStart = position - column;
            firstRow = rowStart == 0 || grid.GetSpanSizeLookup()!.GetSpanSize(rowStart - 1) >= span;
            outRect.Left = gapX * column / span;
            outRect.Right = gapX - gapX * (column + 1) / span;
            outRect.Top = context.Px(firstRow ? this._top ?? this._grid._gapY : this._grid._gapY);
        }

        #endregion
    }

    #endregion
}
