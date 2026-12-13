using Android.Content;
using Android.Views;
using Android.Widget;

namespace LuxDroid.Pages.Music;

/// <summary>
/// A row of a list of the music tabs, for the <see cref="MediaItem"/> it is bound to: image, title, subtitle, the
/// duration or the arrow at the right, the «…» menu and, in an editable list, the bin; a heading shows its title
/// only
/// </summary>
public sealed class MediaRow : NativeView
{
    #region Class fields

    /// <summary>
    /// The images of the music server
    /// </summary>
    private readonly MusicServerImages _images;

    /// <summary>
    /// The row of Android, once built
    /// </summary>
    private MediaRowView? _view;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the row
    /// </summary>
    /// <param name="images">The images of the music server</param>
    public MediaRow(MusicServerImages images)
    {
        this._images = images;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        this._view = new MediaRowView(context.Context!, this._images);
        this._view.Bind(this.BindingContext as MediaItem);
        return this._view;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();
        this._view?.Bind(this.BindingContext as MediaItem);
        // A heading is not as tall as a row
        ((IView)this).InvalidateMeasure();
    }

    #endregion
}

/// <summary>
/// The row of Android of a <see cref="MediaRow"/>, as wide as the list
/// </summary>
public sealed class MediaRowView : FrameLayout
{
    #region Constants

    /// <summary>
    /// The height of a row in dp
    /// </summary>
    private const int HEIGHT = 64;

    /// <summary>
    /// The side of the image in dp
    /// </summary>
    private const int IMAGE = 52;

    /// <summary>
    /// The side of a button in dp
    /// </summary>
    private const int BUTTON = 48;

    /// <summary>
    /// The side of the arrow in dp
    /// </summary>
    private const int ARROW = 24;

    /// <summary>
    /// The room between the image, the texts and the controls at the end in dp
    /// </summary>
    private const int COLUMN_SPACING = 12;

    /// <summary>
    /// The room between the controls at the end in dp
    /// </summary>
    private const int SPACING = 4;

    #endregion

    #region Class fields

    /// <summary>
    /// The row of an item, hidden for a heading
    /// </summary>
    private readonly WideRow _row;

    /// <summary>
    /// The image of the item
    /// </summary>
    private readonly CoverView _image;

    /// <summary>
    /// The title
    /// </summary>
    private readonly TextView _title;

    /// <summary>
    /// The line under the title
    /// </summary>
    private readonly TextView _subtitle;

    /// <summary>
    /// The text at the right
    /// </summary>
    private readonly TextView _trailing;

    /// <summary>
    /// The arrow of a row that opens a page
    /// </summary>
    private readonly ImageView _chevron;

    /// <summary>
    /// The bin of a row of an editable list
    /// </summary>
    private readonly Android.Widget.ImageButton _remove;

    /// <summary>
    /// The button of the «…» menu
    /// </summary>
    private readonly Android.Widget.ImageButton _more;

    /// <summary>
    /// The title of a heading
    /// </summary>
    private readonly TextView _heading;

    /// <summary>
    /// The item shown
    /// </summary>
    private MediaItem? _item;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the row
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="images">The images of the music server</param>
    public MediaRowView(Context context, MusicServerImages images)
        : base(context)
    {
        LinearLayout texts = new LinearLayout(context) { Orientation = Orientation.Vertical };

        this._row = new WideRow(context) { Clickable = true };
        this._row.SetMinimumHeight(context.Px(HEIGHT));
        this._row.SetPadding(context.Px(16), context.Px(6), context.Px(4), context.Px(6));
        this._row.Foreground = context.Themed(Android.Resource.Attribute.SelectableItemBackground);
        this._row.Click += (_, _) => this._item?.Open?.Invoke();

        this._image = new CoverView(context, images, MusicServerImages.ROW_SIDE, 6);
        this._row.AddView(this._image, new LinearLayout.LayoutParams(context.Px(IMAGE), context.Px(IMAGE)) { MarginEnd = context.Px(COLUMN_SPACING) });

        this._title = context.Line(16);
        this._subtitle = context.Line(14);
        texts.AddView(this._title);
        texts.AddView(this._subtitle);
        this._row.AddView(texts, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1) { MarginEnd = context.Px(COLUMN_SPACING - SPACING) });

        this._trailing = context.Line(11, true);
        this._row.AddView(this._trailing, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { MarginStart = context.Px(SPACING) });

        this._chevron = new ImageView(context);
        this._chevron.SetImageResource(Resource.Drawable.ic_chevron_right);
        this._row.AddView(this._chevron, new LinearLayout.LayoutParams(context.Px(ARROW), context.Px(ARROW)) { MarginStart = context.Px(SPACING) });

        this._remove = context.IconButton(Resource.Drawable.ic_delete, () => _ = this._item?.Remove?.Invoke());
        this._row.AddView(this._remove, new LinearLayout.LayoutParams(context.Px(BUTTON), context.Px(BUTTON)) { MarginStart = context.Px(SPACING) });
        this._more = context.IconButton(Resource.Drawable.ic_more_vert, () =>
        {
            if (this._item is not null)
                RowMenu.Show(this._more!, this._item.Actions);
        });
        this._row.AddView(this._more, new LinearLayout.LayoutParams(context.Px(BUTTON), context.Px(BUTTON)) { MarginStart = context.Px(SPACING) });

        this._heading = context.Line(14, true);
        this._heading.SetPadding(context.Px(16), context.Px(16), context.Px(16), context.Px(4));

        this.AddView(this._row, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        this.AddView(this._heading, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Shows <paramref name="item"/>; the colours follow the theme in use
    /// </summary>
    /// <param name="item">The item; null for none yet</param>
    public void Bind(MediaItem? item)
    {
        this._item = item;
        if (item is null)
            return;

        this._heading.Visibility = item.Heading ? ViewStates.Visible : ViewStates.Gone;
        this._row.Visibility = item.Heading ? ViewStates.Gone : ViewStates.Visible;
        this._heading.Text = item.Title;
        this._heading.SetTextColor(Natives.Native(Palette.Primary));
        if (item.Heading)
            return;

        this._title.Text = item.Title;
        this._title.Typeface = item.Current ? Natives.Medium : Android.Graphics.Typeface.Default;
        this._title.SetTextColor(Natives.Native(Palette.OnSurface));
        this._subtitle.Text = item.Subtitle;
        this._subtitle.Visibility = string.IsNullOrEmpty(item.Subtitle) ? ViewStates.Gone : ViewStates.Visible;
        this._subtitle.SetTextColor(Natives.Native(Palette.OnSurfaceVariant));
        this._trailing.Text = item.Trailing;
        this._trailing.Visibility = item.Trailing is null ? ViewStates.Gone : ViewStates.Visible;
        this._trailing.SetTextColor(Natives.Native(Palette.OnSurfaceVariant));
        this._chevron.Visibility = item.Opens ? ViewStates.Visible : ViewStates.Gone;
        this._more.Visibility = item.Actions.Count > 0 ? ViewStates.Visible : ViewStates.Gone;
        this._remove.Visibility = item.Remove is not null ? ViewStates.Visible : ViewStates.Gone;
        this._image.Visibility = item.Icon is not null || item.ImageKey is not null ? ViewStates.Visible : ViewStates.Gone;
        this._image.Show(item.ImageKey, item.Icon ?? CoverView.ICON);
        this._row.SetBackgroundColor(item.Current ? Natives.Native(Palette.SecondaryContainer) : Android.Graphics.Color.Transparent);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        // The row takes the whole width it is offered, so the controls stand at the end
        if (MeasureSpec.GetMode(widthMeasureSpec) == MeasureSpecMode.AtMost)
            widthMeasureSpec = MeasureSpec.MakeMeasureSpec(MeasureSpec.GetSize(widthMeasureSpec), MeasureSpecMode.Exactly);
        base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
    }

    #endregion
}
