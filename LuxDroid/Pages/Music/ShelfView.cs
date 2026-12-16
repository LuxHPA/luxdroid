using Android.Content;
using Android.Views;
using Android.Widget;
using AndroidX.RecyclerView.Widget;
using LuxDroid.Design;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Pages.Music;

/// <summary>
/// A shelf of Home: its title with «see all» at the right, and its items as cards in a row that scrolls sideways. A
/// tap on a card does what a tap on its row does, a long press opens the «…» menu of the row. The shelf reaches the
/// right edge of the window: «see all» and the last card at the end of the row keep <c>content.right</c>, the cards
/// run out of the window under it.
/// </summary>
public sealed class ShelfView : NativeView
{
    #region Class fields

    /// <summary>
    /// The images of the music server
    /// </summary>
    private readonly MusicServerImages _images;

    /// <summary>
    /// The text of «see all»
    /// </summary>
    private readonly string _seeAllText;

    /// <summary>
    /// The measures of the window, for <c>content.right</c>
    /// </summary>
    private readonly Design.WindowMetrics _metrics;

    /// <summary>
    /// The shelf shown
    /// </summary>
    private Shelf _shelf;

    /// <summary>
    /// The items shown
    /// </summary>
    private IReadOnlyList<MediaItem> _items = Array.Empty<MediaItem>();

    /// <summary>
    /// The title of Android, once built
    /// </summary>
    private TextView? _title;

    /// <summary>
    /// The cards of Android, once built
    /// </summary>
    private ShelfAdapter? _adapter;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the shelf, without items
    /// </summary>
    /// <param name="images">The images of the music server</param>
    /// <param name="shelf">The shelf</param>
    /// <param name="seeAllText">The text of «see all»</param>
    public ShelfView(MusicServerImages images, Shelf shelf, string seeAllText)
    {
        this._images = images;
        this._shelf = shelf;
        this._seeAllText = seeAllText;
        this._metrics = IPlatformApplication.Current!.Services.GetRequiredService<Design.WindowMetrics>();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Shows <paramref name="items"/> of <paramref name="shelf"/>
    /// </summary>
    /// <param name="shelf">The shelf</param>
    /// <param name="items">The items</param>
    public void Show(Shelf shelf, IReadOnlyList<MediaItem> items)
    {
        this._shelf = shelf;
        this._items = items;
        if (this._title is not null)
            this._title.Text = shelf.Title;
        this._adapter?.Show(items);
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Context android = context.Context!;
        LinearLayout shelf = new LinearLayout(android) { Orientation = Orientation.Vertical };
        WideLayout heading = new WideLayout(android);
        TextView seeAll = android.Text(LuxType.BodyStrong);
        RecyclerView cards = new RecyclerView(android);

        heading.SetMinimumHeight(android.Px(48));
                this._title = android.Text(LuxType.Label);
        this._title.Text = this._shelf.Title;
        this._title.SetTextColor(Natives.Native(Palette.Text2));
        heading.AddView(this._title, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));

        // A text button 40 dp tall, 12 dp of room at the sides
        seeAll.Text = this._seeAllText;
        seeAll.Gravity = GravityFlags.Center;
        seeAll.SetTextColor(Natives.Native(Palette.Accent));
        seeAll.SetPadding(android.Px(12), 0, android.Px(12), 0);
        LuxStates.Row(seeAll);
        seeAll.Click += (_, _) => _ = this._shelf.SeeAll();
        heading.AddView(seeAll, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, android.Px(40)));
        shelf.AddView(heading);

        this._adapter = new ShelfAdapter(this._images);
        this._adapter.Show(this._items);
        cards.SetLayoutManager(new LinearLayoutManager(android, LinearLayoutManager.Horizontal, false));
        cards.SetAdapter(this._adapter);
        shelf.AddView(cards, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        cards.SetClipToPadding(false);
        // content.right follows the class of the window, which a turn of the screen changes
        shelf.LayoutChange += (_, _) =>
        {
            int end = android.Px(this._metrics.Frame.ContentRight);

            if (heading.PaddingEnd == end)
                return;
            heading.SetPaddingRelative(0, 0, end, 0);
            cards.SetPaddingRelative(0, 0, end, 0);
        };
        return shelf;
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The cards of the items of a shelf
    /// </summary>
    private sealed class ShelfAdapter : RecyclerView.Adapter
    {
        #region Class fields

        /// <summary>
        /// The images of the music server
        /// </summary>
        private readonly MusicServerImages _images;

        /// <summary>
        /// The items shown
        /// </summary>
        private IReadOnlyList<MediaItem> _items = Array.Empty<MediaItem>();

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the cards
        /// </summary>
        /// <param name="images">The images of the music server</param>
        public ShelfAdapter(MusicServerImages images)
        {
            this._images = images;
        }

        #endregion

        #region Public methods

        /// <summary>
        /// Shows <paramref name="items"/>
        /// </summary>
        /// <param name="items">The items</param>
        public void Show(IReadOnlyList<MediaItem> items)
        {
            this._items = items;
            this.NotifyDataSetChanged();
        }

        /// <inheritdoc />
        public override RecyclerView.ViewHolder OnCreateViewHolder(ViewGroup parent, int viewType)
        {
            return new CardHolder(new MediaCardView(parent.Context!, this._images));
        }

        /// <inheritdoc />
        public override void OnBindViewHolder(RecyclerView.ViewHolder holder, int position)
        {
            ((CardHolder)holder).Card.Bind(this._items[position]);
        }

        #endregion

        #region Properties

        /// <inheritdoc />
        public override int ItemCount
        {
            get { return this._items.Count; }
        }

        #endregion
    }

    /// <summary>
    /// The holder of a card
    /// </summary>
    private sealed class CardHolder : RecyclerView.ViewHolder
    {
        /// <summary>
        /// Creates the holder
        /// </summary>
        /// <param name="card">The card</param>
        public CardHolder(MediaCardView card)
            : base(card)
        {
            this.Card = card;
        }

        /// <summary>
        /// The card
        /// </summary>
        public MediaCardView Card { get; }
    }

    #endregion
}

/// <summary>
/// The card of Android of an item of a shelf: the image, as wide as the card, then the title and the line under it
/// </summary>
public sealed class MediaCardView : LinearLayout
{
    #region Constants

    /// <summary>
    /// The room between two cards in dp
    /// </summary>
    private const int SPACING = 12;

    #endregion

    #region Class fields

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
    /// The item shown
    /// </summary>
    private MediaItem? _item;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the card
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="images">The images of the music server</param>
    public MediaCardView(Context context, MusicServerImages images)
        : base(context)
    {
        int side = context.Px(MusicServerImages.CARD_SIDE);

        this.Orientation = Orientation.Vertical;
        this.Clickable = true;
        this.LongClickable = true;
        this.SetPadding(0, 0, 0, context.Px(8));
        this.LayoutParameters = new RecyclerView.LayoutParams(side, ViewGroup.LayoutParams.WrapContent) { MarginEnd = context.Px(SPACING) };
        this.Click += (_, _) => this._item?.Open?.Invoke();
        this.LongClick += (_, _) =>
        {
            if (this._item is not null && this._item.Actions.Count > 0)
                RowMenu.Show(this, this._item.Actions);
        };

        this._image = new CoverView(context, images, MusicServerImages.CARD_SIDE, 12);
        this.AddView(this._image, new LayoutParams(side, side) { BottomMargin = context.Px(8) });
        LuxStates.Row(this);
        this._title = context.Text(LuxType.BodyStrong);
        this._subtitle = context.Text(LuxType.Caption);
        this.AddView(this._title);
        this.AddView(this._subtitle);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Shows <paramref name="item"/>; the colours follow the theme in use
    /// </summary>
    /// <param name="item">The item</param>
    public void Bind(MediaItem item)
    {
        this._item = item;
        this._title.Text = item.Title;
        this._title.SetTextColor(Natives.Native(Palette.Text1));
        this._subtitle.Text = item.Subtitle;
        this._subtitle.Visibility = string.IsNullOrEmpty(item.Subtitle) ? ViewStates.Invisible : ViewStates.Visible;
        this._subtitle.SetTextColor(Natives.Native(Palette.Text2));
        this._image.Show(item.ImageKey, item.Icon ?? LuxIcons.TrackPlaceholder);
    }

    #endregion
}
