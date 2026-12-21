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
/// What a media card shows and does
/// </summary>
/// <param name="Title">The title</param>
/// <param name="Subtitle">The line under the title; null for none</param>
/// <param name="ImageKey">The key of the cover; null for none</param>
/// <param name="Icon">The icon of the placeholder of the cover</param>
/// <param name="Tapped">What a tap does</param>
/// <param name="LongPressed">What a long press does; null for nothing</param>
public sealed record CardContent(string Title, string? Subtitle, string? ImageKey, LuxIcon Icon, Action Tapped, Action? LongPressed);

/// <summary>
/// The shelves of a page, one under the other, with 16 dp under the last one, which rests above the fade at the bottom
/// of the page
/// </summary>
public sealed class ShelfColumn : VerticalStackLayout
{
    #region Constructor

    /// <summary>
    /// Creates the column
    /// </summary>
    public ShelfColumn()
    {
        this.Padding = new Thickness(0, 0, 0, LuxSpace.Space16);
    }

    #endregion
}

/// <summary>
/// A shelf: its heading in <c>type.label</c> with the small ghost button «see all» at the right, and its media cards in
/// a row that scrolls sideways. A drag on the row that goes more sideways than down or up scrolls the row, also where
/// it starts on a slant, and any other scrolls the page. On a page whose body reaches the right edge of the window,
/// «see all» and the last card at the end of the row keep <c>content.right</c>, the cards run out of the window under
/// it; inside the margins of a page, the row ends at them.
/// </summary>
public sealed class ShelfView : NativeView
{
    #region Constants

    /// <summary>
    /// The room between a shelf and the one before
    /// </summary>
    private const double SHELF_GAP = 18;

    /// <summary>
    /// The height of the heading as drawn; «see all» keeps its touch area around it
    /// </summary>
    private const double HEADING_HEIGHT = 32;

    /// <summary>
    /// The room between the heading and the cards
    /// </summary>
    private const double CARDS_GAP = 6;

    /// <summary>
    /// The room between two cards
    /// </summary>
    private const double CARD_GAP = 12;

    #endregion

    #region Class fields

    /// <summary>
    /// Where the covers come from
    /// </summary>
    private readonly ICoverSource _covers;

    /// <summary>
    /// The text of «see all»
    /// </summary>
    private readonly string _seeAllText;

    /// <summary>
    /// The measures of the window, for <c>content.right</c> and the side of the covers
    /// </summary>
    private readonly WindowMetrics _metrics;

    /// <summary>
    /// The shelf stands inside the margins of its page, which keep <c>content.right</c>
    /// </summary>
    private readonly bool _inset;

    /// <summary>
    /// The title
    /// </summary>
    private string _title = string.Empty;

    /// <summary>
    /// What «see all» does; null for a shelf without it
    /// </summary>
    private Action? _seeAll;

    /// <summary>
    /// «see all» of Android, once built
    /// </summary>
    private Android.Views.View? _seeAllView;

    /// <summary>
    /// The cards shown
    /// </summary>
    private IReadOnlyList<CardContent> _cards = Array.Empty<CardContent>();

    /// <summary>
    /// The title of Android, once built
    /// </summary>
    private TextView? _titleView;

    /// <summary>
    /// The cards of Android, once built
    /// </summary>
    private ShelfAdapter? _adapter;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the shelf, without cards
    /// </summary>
    /// <param name="covers">Where the covers come from</param>
    /// <param name="seeAllText">The text of «see all»</param>
    /// <param name="inset">The shelf stands inside the margins of its page; false for a page whose body reaches the
    /// right edge of the window</param>
    public ShelfView(ICoverSource covers, string seeAllText, bool inset = false)
    {
        this._covers = covers;
        this._seeAllText = seeAllText;
        this._inset = inset;
        this._metrics = IPlatformApplication.Current!.Services.GetRequiredService<WindowMetrics>();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Shows <paramref name="cards"/> under <paramref name="title"/>
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="seeAll">What «see all» does; null for a shelf without it, whose heading keeps its height</param>
    /// <param name="cards">The cards</param>
    public void Show(string title, Action? seeAll, IReadOnlyList<CardContent> cards)
    {
        this._title = title;
        this._seeAll = seeAll;
        this._cards = cards;
        if (this._titleView is not null)
            this._titleView.Text = title;
        this._seeAllView?.Visibility = seeAll is null ? ViewStates.Invisible : ViewStates.Visible;
        this._adapter?.Show(cards);
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Context android = context.Context!;
        LinearLayout shelf = new LinearLayout(android) { Orientation = Orientation.Vertical };
        WideLayout heading = new WideLayout(android);
        Button seeAll = new Button(this._seeAllText) { Ghost = true, Small = true };
        Android.Views.View seeAllView = seeAll.Native(android);
        RecyclerView cards = new RecyclerView(android);

        this._seeAllView = seeAllView;
        seeAllView.Visibility = this._seeAll is null ? ViewStates.Invisible : ViewStates.Visible;

        // The touch area of «see all» stands over the room above the heading and over the one of the cards
        heading.SetPadding(0, android.Px(SHELF_GAP - (LuxSizes.TouchMin - HEADING_HEIGHT) / 2), 0, 0);
        this._titleView = android.Text(LuxType.Label);
        this._titleView.Text = this._title;
        this._titleView.SetTextColor(Natives.Native(Palette.Text2));
        heading.AddView(this._titleView, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        seeAll.Clicked += (_, _) => this._seeAll?.Invoke();
        heading.AddView(seeAllView, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { MarginEnd = -android.Px(Button.RING_ROOM) });
        shelf.AddView(heading);

        this._adapter = new ShelfAdapter(this._covers, this._metrics);
        this._adapter.Show(this._cards);
        cards.SetLayoutManager(new LinearLayoutManager(android, LinearLayoutManager.Horizontal, false));
        cards.SetAdapter(this._adapter);
        cards.SetClipToPadding(false);
        cards.AddOnItemTouchListener(new SidewaysDrag(ViewConfiguration.Get(android)!.ScaledTouchSlop));
        shelf.AddView(cards, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = android.Px(CARDS_GAP - (LuxSizes.TouchMin - HEADING_HEIGHT) / 2) });
        // content.right and the side of the covers follow the class of the window, which a turn of the screen changes
        shelf.LayoutChange += (_, _) =>
        {
            int end = this._inset ? 0 : android.Px(this._metrics.Frame.ContentRight);

            if (heading.PaddingEnd != end)
            {
                heading.SetPaddingRelative(0, heading.PaddingTop, end, 0);
                cards.SetPaddingRelative(0, 0, end, 0);
            }
            this._adapter.Fit();
        };
        return shelf;
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The cards of a shelf
    /// </summary>
    private sealed class ShelfAdapter : RecyclerView.Adapter
    {
        #region Class fields

        /// <summary>
        /// Where the covers come from
        /// </summary>
        private readonly ICoverSource _covers;

        /// <summary>
        /// The measures of the window, for the side of the covers
        /// </summary>
        private readonly WindowMetrics _metrics;

        /// <summary>
        /// The cards shown
        /// </summary>
        private IReadOnlyList<CardContent> _cards = Array.Empty<CardContent>();

        /// <summary>
        /// The side of the covers, in dp
        /// </summary>
        private double _side;

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the cards
        /// </summary>
        /// <param name="covers">Where the covers come from</param>
        /// <param name="metrics">The measures of the window</param>
        public ShelfAdapter(ICoverSource covers, WindowMetrics metrics)
        {
            this._covers = covers;
            this._metrics = metrics;
            this._side = this.Side();
        }

        #endregion

        #region Public methods

        /// <summary>
        /// Shows <paramref name="cards"/>
        /// </summary>
        /// <param name="cards">The cards</param>
        public void Show(IReadOnlyList<CardContent> cards)
        {
            this._cards = cards;
            this.NotifyDataSetChanged();
        }

        /// <summary>
        /// Gives the cards the side of the covers of the window class in use
        /// </summary>
        public void Fit()
        {
            double side = this.Side();

            if (side == this._side)
                return;
            this._side = side;
            this.NotifyDataSetChanged();
        }

        /// <inheritdoc />
        public override RecyclerView.ViewHolder OnCreateViewHolder(ViewGroup parent, int viewType)
        {
            return new CardHolder(new MediaCardView(parent.Context!, this._covers));
        }

        /// <inheritdoc />
        public override void OnBindViewHolder(RecyclerView.ViewHolder holder, int position)
        {
            ((CardHolder)holder).Card.Show(this._cards[position], this._side);
        }

        #endregion

        #region Private methods

        /// <summary>
        /// The side of the covers of the window class in use
        /// </summary>
        /// <returns>The side, in dp</returns>
        private double Side()
        {
            return this._metrics.IsTablet ? LuxSizes.ShelfCoverTablet : LuxSizes.ShelfCover;
        }

        #endregion

        #region Properties

        /// <inheritdoc />
        public override int ItemCount
        {
            get { return this._cards.Count; }
        }

        #endregion
    }

    /// <summary>
    /// Keeps a drag on the row from the page until it goes more down or up than sideways: the page would take a drag
    /// on a slant as soon as it goes down or up as far as the slop, before the row sees it go sideways
    /// </summary>
    private sealed class SidewaysDrag : RecyclerView.SimpleOnItemTouchListener
    {
        #region Class fields

        /// <summary>
        /// How far a touch moves before it is a drag, in pixels
        /// </summary>
        private readonly int _slop;

        /// <summary>
        /// Where the touch went down, in pixels
        /// </summary>
        private float _downX;

        /// <summary>
        /// Where the touch went down, in pixels
        /// </summary>
        private float _downY;

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the keeping of a drag
        /// </summary>
        /// <param name="slop">How far a touch moves before it is a drag, in pixels</param>
        public SidewaysDrag(int slop)
        {
            this._slop = slop;
        }

        #endregion

        #region Public methods

        /// <inheritdoc />
        public override bool OnInterceptTouchEvent(RecyclerView row, MotionEvent touch)
        {
            float sideways;
            float upright;

            switch (touch.ActionMasked)
            {
                case MotionEventActions.Down:
                    this._downX = touch.GetX();
                    this._downY = touch.GetY();
                    row.Parent?.RequestDisallowInterceptTouchEvent(true);
                    break;
                case MotionEventActions.Move when row.ScrollState != RecyclerView.ScrollStateDragging:
                    sideways = Math.Abs(touch.GetX() - this._downX);
                    upright = Math.Abs(touch.GetY() - this._downY);
                    if (upright > this._slop && upright > sideways)
                        row.Parent?.RequestDisallowInterceptTouchEvent(false);
                    break;
            }
            return false;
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

    /// <summary>
    /// A media card: the cover, as wide as the card, then the title and the line under it, cut with «…» when they do not
    /// fit. A tap and a long press do what the card is given.
    /// </summary>
    private sealed class MediaCardView : LinearLayout
    {
        #region Constants

        /// <summary>
        /// The title of a card
        /// </summary>
        private static readonly LuxTypeStyle TITLE = new LuxTypeStyle("card.title", LuxFontFamily.Sans, 13.5, 18, 550);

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
        /// The line under the title
        /// </summary>
        private readonly TextView _subtitle;

        /// <summary>
        /// What the card shows
        /// </summary>
        private CardContent? _content;

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the card
        /// </summary>
        /// <param name="context">The context of Android</param>
        /// <param name="covers">Where the covers come from</param>
        public MediaCardView(Context context, ICoverSource covers)
            : base(context)
        {
            this.Orientation = Orientation.Vertical;
            this.Clickable = true;
            this.LongClickable = true;
            LuxStates.Row(this);
            this.Click += (_, _) => this._content?.Tapped();
            this.LongClick += (_, _) => this._content?.LongPressed?.Invoke();

            this._cover = new CoverView(context, covers, LuxSizes.ShelfCoverTablet) { DecodesAway = true };
            this.AddView(this._cover);
            this._title = context.RowText(TITLE);
            this._subtitle = context.RowText(LuxType.Caption);
            this._subtitle.SetTextColor(Natives.Native(Palette.Text2));
            this.AddView(this._title, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = context.Px(LuxSpace.Space8) });
            this.AddView(this._subtitle, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        }

        #endregion

        #region Public methods

        /// <summary>
        /// Shows <paramref name="content"/> with a cover of <paramref name="side"/>
        /// </summary>
        /// <param name="content">What the card shows</param>
        /// <param name="side">The side of the cover, in dp</param>
        public void Show(CardContent content, double side)
        {
            Context context = this.Context!;
            int pixels = context.Px(side);

            this._content = content;
            this.LayoutParameters = new RecyclerView.LayoutParams(pixels, ViewGroup.LayoutParams.WrapContent) { MarginEnd = context.Px(CARD_GAP) };
            this._cover.LayoutParameters = new LayoutParams(pixels, pixels);
            this._title.Text = content.Title;
            this._title.SetTextColor(Natives.Native(Palette.Text1));
            this._subtitle.Text = content.Subtitle;
            this._subtitle.Visibility = string.IsNullOrEmpty(content.Subtitle) ? ViewStates.Invisible : ViewStates.Visible;
            this._cover.Show(content.ImageKey, content.Icon);
        }

        #endregion
    }

    #endregion
}
