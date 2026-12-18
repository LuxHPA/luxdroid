using Android.Content;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Geometry;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;
using LuxDroid.Localization;
using Microsoft.Extensions.Localization;

namespace LuxDroid.Design;

/// <summary>
/// The data of an item shown with its image, as the year, the tracks, the duration and the format of an album
/// </summary>
/// <param name="Facts">The data, as the year, the tracks and the duration of an album</param>
/// <param name="Format">The format of an album; null for none</param>
public sealed record DetailFacts(IReadOnlyList<string> Facts, string? Format);

/// <summary>
/// The heading of a detail, as an album, an artist, a genre or a playlist: the cover at the left, 148 dp on the phone
/// and 220 on the tablet, with the data of the item in a column beside it, on its base line, in <c>type.label</c> and
/// the format in <c>type.mono</c> <c>accent</c>; the tapered title in <c>type.display-md</c>, the subtitle in
/// <c>type.secondary</c>, then the row of the actions: the action chip that plays with its text, and «…» at the end.
/// Under it, the state of the reading of the list. On a landscape phone the way back of the page stands before the
/// cover, its touch area on the start of the content and its icon on the top of the cover. In the detail pane of a
/// <see cref="PaneHost"/> the cover is 176, and the title, the subtitle and the data in one <c>type.label</c> line
/// apart with « · » stand beside it, on its base line. A new item replaces what it shows in place, so the page keeps its layout.
/// </summary>
public sealed class DetailHeaderView : VerticalStackLayout
{
    #region Constants

    /// <summary>
    /// The room above the cover and above the title
    /// </summary>
    private const double BLOCK_GAP = 18;

    /// <summary>
    /// The room under the row of the actions
    /// </summary>
    private const double ACTIONS_BOTTOM = 10;

    /// <summary>
    /// The cover in the detail pane
    /// </summary>
    private const double PANE_COVER = 176;

    /// <summary>
    /// The room between the cover and the title beside it, in the detail pane
    /// </summary>
    private const double PANE_TITLE_GAP = 22;

    /// <summary>
    /// The room between two data of the column beside the cover
    /// </summary>
    private const double FACT_GAP = 6;

    #endregion

    #region Class fields

    /// <summary>
    /// The measures of the window, for the side of the cover
    /// </summary>
    private readonly WindowMetrics _metrics;

    /// <summary>
    /// The cover
    /// </summary>
    private readonly Cover _cover;

    /// <summary>
    /// The way back before the cover, on a landscape phone
    /// </summary>
    private readonly IconButton _back;

    /// <summary>
    /// The way back of the page; null for the first page of its stack
    /// </summary>
    private readonly FrameBack? _way;

    /// <summary>
    /// The title
    /// </summary>
    private readonly TaperTitle _title = new TaperTitle { Largest = LuxType.DisplayMd, Margin = new Thickness(0, BLOCK_GAP, 0, 0) };

    /// <summary>
    /// The subtitle, hidden while there is none
    /// </summary>
    private readonly Label _subtitle = new Label();

    /// <summary>
    /// The row of the actions
    /// </summary>
    private readonly ActionRow _actions = new ActionRow();

    /// <summary>
    /// The cover with the title and the subtitle, under it or beside it
    /// </summary>
    private readonly Grid _top = new Grid();

    /// <summary>
    /// The title and the subtitle
    /// </summary>
    private readonly VerticalStackLayout _titles = new VerticalStackLayout();

    /// <summary>
    /// The data of the item in a column beside the cover
    /// </summary>
    private readonly VerticalStackLayout _factsColumn = new VerticalStackLayout
    {
        Spacing = FACT_GAP,
        Padding = new Thickness(LuxSpace.Space16, 0, 0, 0),
        VerticalOptions = LayoutOptions.End,
        IsVisible = false,
    };

    /// <summary>
    /// The data of the item in one line under the subtitle, in the detail pane
    /// </summary>
    private readonly Label _factsLine = new Label { Margin = new Thickness(0, LuxSpace.Space14, 0, 0), IsVisible = false };

    /// <summary>
    /// The title and the subtitle stand beside the cover
    /// </summary>
    private bool _beside;

    /// <summary>
    /// The heading has data of the item
    /// </summary>
    private bool _facts;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the heading
    /// </summary>
    /// <param name="covers">Where the covers come from</param>
    /// <param name="status">The state of the reading of the list, under the actions</param>
    /// <param name="back">The way back of the page, which shows before the cover on a landscape phone; null for the
    /// first page of its stack</param>
    public DetailHeaderView(ICoverSource covers, Microsoft.Maui.Controls.View status, FrameBack? back)
    {
        this._metrics = IPlatformApplication.Current!.Services.GetRequiredService<WindowMetrics>();
        this._way = back;
        this._back = new IconButton(LuxIcons.Back, back?.Name ?? string.Empty, () => _ = back?.Go())
        {
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, BLOCK_GAP - PageHeader.REACH, 0, 0),
            IsVisible = false,
        };
        this._cover = new Cover(covers, LuxSizes.DetailCoverTablet) { HorizontalOptions = LayoutOptions.Start, Margin = new Thickness(0, BLOCK_GAP, 0, 0) };
        this._subtitle.Typed(LuxType.Secondary).Themed(Label.TextColorProperty, Palette.Text2);
        this._subtitle.LineBreakMode = LineBreakMode.TailTruncation;
        this._subtitle.MaxLines = 1;
        this._subtitle.Marquee();
        this._factsLine.Typed(LuxType.Label).Themed(Label.TextColorProperty, Palette.Text2);
        this._factsLine.LineBreakMode = LineBreakMode.TailTruncation;
        this._factsLine.MaxLines = 1;
        this._factsLine.Marquee();
        this._titles.Add(this._title);
        this._titles.Add(this._subtitle);
        this._titles.Add(this._factsLine);
        this._top.ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)];
        this._top.Add(this._back);
        this._top.Add(this._cover, 1, 0);
        this._top.Add(this._factsColumn, 2, 0);
        this._top.Add(this._titles);
        this.Add(this._top);
        this.Add(this._actions);
        this.Add(status);
        this.FitCover();
        // A turn of the screen or a new window class lays the heading out again
        this.SizeChanged += (_, _) => this.FitCover();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Shows an item, which replaces what the heading shows; the cover is read again only for another image
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="subtitle">The subtitle; null for none</param>
    /// <param name="imageKey">The key of the cover; null for none</param>
    /// <param name="icon">The icon of the placeholder of the cover</param>
    /// <param name="person">The cover is the image of a person</param>
    /// <param name="playText">The text of the action that plays</param>
    /// <param name="play">Plays the item; null hides the action</param>
    /// <param name="more">What «…» does; null hides it</param>
    public void Show(string title, string? subtitle, string? imageKey, LuxIcon icon, bool person, string playText, Action? play, Action? more)
    {
        this._cover.Icon = icon;
        this._cover.Key = imageKey;
        this._cover.Person = person;
        this._title.Text = title;
        this._subtitle.Text = subtitle;
        this._subtitle.IsVisible = !string.IsNullOrEmpty(subtitle);
        this._actions.Show(playText, play, more);
    }

    /// <summary>
    /// Shows the data of the item, which come after it
    /// </summary>
    /// <param name="facts">The data, as the year, the tracks and the duration of an album</param>
    /// <param name="format">The format of an album; null for none</param>
    public void ShowFacts(IReadOnlyList<string> facts, string? format)
    {
        this._factsColumn.Clear();
        foreach (string fact in facts)
            this._factsColumn.Add(new Label { Text = fact }.Typed(LuxType.Label).Themed(Label.TextColorProperty, Palette.Text2));
        if (format is not null)
        {
            this._factsColumn.Add(new Label { Text = format, Margin = new Thickness(0, LuxSpace.Space4, 0, 0) }
                .Typed(LuxType.Mono).Themed(Label.TextColorProperty, Palette.Accent));
        }
        this._factsLine.Text = string.Join(" · ", format is null ? facts : facts.Append(format));
        this._facts = facts.Count > 0 || format is not null;
        this._factsColumn.IsVisible = this._facts && !this._beside;
        this._factsLine.IsVisible = this._facts && this._beside;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Gives the cover the side of the window class in use, or of the detail pane, sets the title under the cover or
    /// beside it, and shows the way back before the cover on a landscape phone
    /// </summary>
    private void FitCover()
    {
        Element? parent = this.Parent;
        bool beside;
        bool back;
        double side;

        while (parent is not null and not PageContent)
            parent = parent.Parent;
        beside = parent is PageContent { Pane: PanePart.Detail };
        side = beside ? PANE_COVER : this._metrics.IsTablet ? LuxSizes.DetailCoverTablet : LuxSizes.DetailCover;
        back = this._way is not null && !beside && this._metrics.Class == WindowClass.PhoneLandscape;

        if (this._cover.WidthRequest == side && this._beside == beside && this._back.IsVisible == back && this._top.RowDefinitions.Count > 0)
            return;
        this._beside = beside;
        this._back.IsVisible = back;
        this._cover.WidthRequest = side;
        this._cover.HeightRequest = side;
        this._top.RowDefinitions = beside ? [new RowDefinition(GridLength.Auto)] : [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto)];
        // Under the cover the titles take the whole width
        Grid.SetColumn(this._titles, beside ? 2 : 0);
        Grid.SetColumnSpan(this._titles, beside ? 1 : 3);
        Grid.SetRow(this._titles, beside ? 0 : 1);
        this._factsColumn.IsVisible = this._facts && !beside;
        this._factsLine.IsVisible = this._facts && beside;
        this._titles.VerticalOptions = beside ? LayoutOptions.End : LayoutOptions.Start;
        this._titles.Margin = new Thickness(beside ? PANE_TITLE_GAP : 0, 0, 0, 0);
        this._title.Margin = new Thickness(0, beside ? 0 : BLOCK_GAP, 0, 0);
    }

    #endregion

    #region Properties

    /// <summary>
    /// Where the title ends, from the top of the heading: past it under the header of the page, the header shows the
    /// title
    /// </summary>
    public double TitleBottom => this._top.Y + this._titles.Y + this._title.Y + this._title.Height;

    #endregion

    #region Nested classes

    /// <summary>
    /// The row of the actions: the action chip with its text, which play the item, and «…» at the end
    /// </summary>
    private sealed class ActionRow : NativeView
    {
        #region Constants

        /// <summary>
        /// The room between the body of the chip and its text
        /// </summary>
        private const double TEXT_GAP = 26;

        /// <summary>
        /// How far right of the middle of its touch area the icon of «…» stands, so that it lines up with the content
        /// edge while the touch area stays in the row
        /// </summary>
        private const double MORE_SHIFT = 10;

        #endregion

        #region Class fields

        /// <summary>
        /// The text of the action that plays
        /// </summary>
        private string _playText = string.Empty;

        /// <summary>
        /// Plays the item; null hides the action
        /// </summary>
        private Action? _play;

        /// <summary>
        /// What «…» does; null hides it
        /// </summary>
        private Action? _more;

        /// <summary>
        /// The action that plays, once built
        /// </summary>
        private LinearLayout? _playView;

        /// <summary>
        /// The text of the action that plays, once built
        /// </summary>
        private TextView? _text;

        /// <summary>
        /// «…», once built
        /// </summary>
        private Android.Widget.ImageButton? _moreView;

        #endregion

        #region Public methods

        /// <summary>
        /// Shows the actions of an item
        /// </summary>
        /// <param name="playText">The text of the action that plays</param>
        /// <param name="play">Plays the item; null hides the action</param>
        /// <param name="more">What «…» does; null hides it</param>
        public void Show(string playText, Action? play, Action? more)
        {
            this._playText = playText;
            this._play = play;
            this._more = more;
            this.Refresh();
        }

        #endregion

        #region Internal methods

        /// <inheritdoc />
        protected internal override Android.Views.View Build(IMauiContext context)
        {
            Context android = context.Context!;
            WideLayout row = new WideLayout(android);
            double reach = ChipView.Reach(LuxChips.Action);
            ChipView chip = new ChipView(android, LuxChips.Action, ChipState.On) { Icon = LuxIcons.Play, DuplicateParentStateEnabled = true };

            row.SetClipChildren(false);
            row.SetClipToPadding(false);
            row.SetPadding(0, android.Px(LuxSpace.Space14), 0, android.Px(ACTIONS_BOTTOM));
            this._playView = new LinearLayout(android) { Orientation = Orientation.Horizontal, Clickable = true };
            this._playView.SetGravity(GravityFlags.CenterVertical);
            this._playView.SetClipChildren(false);
            this._playView.Click += (_, _) => this._play?.Invoke();
            this._playView.AddView(chip, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
            {
                LeftMargin = -android.Px(reach),
                TopMargin = -android.Px(reach),
                BottomMargin = -android.Px(reach),
            });
            this._text = android.Text(LuxType.BodyStrong);
            this._text.SetTextColor(Natives.Native(Palette.Text1));
            this._playView.AddView(this._text, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { LeftMargin = android.Px(TEXT_GAP - reach) });
            row.AddView(this._playView, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));

            this._moreView = android.IconButton(LuxIcons.More, IPlatformApplication.Current!.Services.GetRequiredService<IStringLocalizer<AppTexts>>()["player.more"], () => this._more?.Invoke());
            this._moreView.SetPadding(this._moreView.PaddingLeft + android.Px(MORE_SHIFT), this._moreView.PaddingTop, this._moreView.PaddingRight - android.Px(MORE_SHIFT),
                this._moreView.PaddingBottom);
            row.AddView(this._moreView, new LinearLayout.LayoutParams(android.Px(LuxSizes.TouchMin), android.Px(LuxSizes.TouchMin)));
            this.Refresh();
            return row;
        }

        #endregion

        #region Private methods

        /// <summary>
        /// Shows the actions, once built
        /// </summary>
        private void Refresh()
        {
            if (this._playView is null)
                return;

            this._text!.Text = this._playText;
            this._playView.Visibility = this._play is null ? ViewStates.Invisible : ViewStates.Visible;
            this._moreView!.Visibility = this._more is null ? ViewStates.Gone : ViewStates.Visible;
        }

        #endregion
    }

    #endregion
}
