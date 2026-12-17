using Android.Content;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Geometry;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// An album cell of a grid: the square cover as wide as the cell, the title under it and the artist in
/// <c>type.secondary</c>. A tap and a long press do what the cell is given.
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
    /// What a tap does
    /// </summary>
    private Action? _tapped;

    /// <summary>
    /// What a long press does, from the cell; null for nothing
    /// </summary>
    private Action<Android.Views.View>? _longPressed;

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
        this.Clickable = true;
        this.LongClickable = true;
        LuxStates.Row(this);
        this.Click += (_, _) => this._tapped?.Invoke();
        this.LongClick += (_, _) => this._longPressed?.Invoke(this);

        this._cover = new CoverView(context, covers, coverSide);
        this.AddView(this._cover, new LayoutParams(ViewGroup.LayoutParams.MatchParent, 0));
        this._title = context.Text(TITLE);
        this._artist = context.Text(LuxType.Secondary);
        this.AddView(this._title, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = context.Px(TITLE_GAP) });
        this.AddView(this._artist, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Shows an album
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="artist">The artist; null for none</param>
    /// <param name="imageKey">The key of the cover; null for none</param>
    /// <param name="icon">The icon of the placeholder of the cover</param>
    /// <param name="tapped">What a tap does</param>
    /// <param name="longPressed">What a long press does, from the cell; null for nothing</param>
    public void Show(string title, string? artist, string? imageKey, LuxIcon icon, Action tapped, Action<Android.Views.View>? longPressed)
    {
        this._tapped = tapped;
        this._longPressed = longPressed;
        this._title.Text = title;
        this._title.SetTextColor(Natives.Native(Palette.Text1));
        this._artist.Text = artist;
        this._artist.Visibility = string.IsNullOrEmpty(artist) ? ViewStates.Invisible : ViewStates.Visible;
        this._artist.SetTextColor(Natives.Native(Palette.Text2));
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

    #endregion
}

/// <summary>
/// The layout of a grid of cells: as many columns as fit cells of at least 150 dp on the phone and 164 on the tablet,
/// with the gaps of the window class
/// </summary>
public sealed class CellGrid : GridItemsLayout
{
    #region Class fields

    /// <summary>
    /// The measures of the window, for its class
    /// </summary>
    private readonly WindowMetrics _metrics;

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
        bool tablet = this._metrics.Class is WindowClass.TabletPortrait or WindowClass.TabletLandscape;
        double gap = tablet ? LuxSizes.GridGapXTablet : LuxSizes.GridGapX;
        double cell = tablet ? LuxSizes.GridCellMinTablet : LuxSizes.GridCellMin;
        int span = Math.Max(1, (int)((width + gap) / (cell + gap)));

        if (width <= 0)
            return;
        this.HorizontalItemSpacing = gap;
        this.VerticalItemSpacing = tablet ? LuxSizes.GridGapYTablet : LuxSizes.GridGapY;
        if (this.Span != span)
            this.Span = span;
    }

    #endregion
}
