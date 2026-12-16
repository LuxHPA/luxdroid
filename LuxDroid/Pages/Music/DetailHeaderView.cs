using LuxDroid.Design;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Pages.Music;

/// <summary>
/// The heading of a detail: the big cover, the title, the subtitle, «Play now» and the «…» menu, then the state of the
/// reading of the rows under it. It shows the item as soon as the page opens, from the row that opened it, and takes
/// the item read with the rows in place, so the page keeps its layout.
/// </summary>
public sealed class DetailHeaderView : VerticalStackLayout
{
    #region Constants

    /// <summary>
    /// The side in dp of the cover
    /// </summary>
    private const double COVER_SIDE = 220;

    #endregion

    #region Class fields

    /// <summary>
    /// The cover
    /// </summary>
    private readonly MusicServerImage _cover;

    /// <summary>
    /// The title
    /// </summary>
    private readonly Label _title = new Label { HorizontalTextAlignment = TextAlignment.Center };

    /// <summary>
    /// The subtitle, hidden while there is none
    /// </summary>
    private readonly Label _subtitle = new Label { HorizontalTextAlignment = TextAlignment.Center };

    /// <summary>
    /// «Play now»
    /// </summary>
    private readonly FilledButton _play;

    /// <summary>
    /// The «…» menu
    /// </summary>
    private readonly IconButton _more;

    /// <summary>
    /// What the heading shows
    /// </summary>
    private DetailHeader _header;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the heading
    /// </summary>
    /// <param name="images">The images of the music server</param>
    /// <param name="header">What it shows</param>
    /// <param name="status">The state of the reading of the rows, under the buttons</param>
    public DetailHeaderView(MusicServerImages images, DetailHeader header, View status)
    {
        HorizontalStackLayout buttons = new HorizontalStackLayout { HorizontalOptions = LayoutOptions.Center, Spacing = 8, Margin = new Thickness(0, 4, 0, 0) };

        this._header = header;
        this.Padding = new Thickness(16, 8, 16, 8);
        this.Spacing = 6;
        this._cover = new MusicServerImage(images, COVER_SIDE, 12) { WidthRequest = COVER_SIDE, HeightRequest = COVER_SIDE, HorizontalOptions = LayoutOptions.Center };
        this._title.Typed(LuxType.DisplaySm).Themed(Label.TextColorProperty, Palette.Text1);
        this._subtitle.Typed(LuxType.Secondary).Themed(Label.TextColorProperty, Palette.Text2);
        this._play = new FilledButton(header.PlayNowText)
        {
            ImageSource = Icons.Source(LuxIcons.Play),
            HeightRequest = 40,
            Padding = new Thickness(16, 0, 24, 0),
            Command = new Command(() => _ = this._header.PlayNow?.Invoke()),
        };
        this._more = new IconButton(LuxIcons.More, 48, () => RowMenu.Show(this._more!, this._header.Actions));
        buttons.Add(this._play);
        buttons.Add(this._more);
        this.Add(this._cover);
        this.Add(this._title);
        this.Add(this._subtitle);
        this.Add(buttons);
        this.Add(status);
        this.Show(header);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Shows <paramref name="header"/>, which replaces what the heading shows; the cover is read again only for another
    /// image
    /// </summary>
    /// <param name="header">What the heading shows</param>
    public void Show(DetailHeader header)
    {
        this._header = header;
        this._cover.Icon = header.Icon;
        this._cover.Key = header.ImageKey;
        this._title.Text = header.Title;
        this._subtitle.Text = header.Subtitle;
        this._subtitle.IsVisible = !string.IsNullOrEmpty(header.Subtitle);
        this._play.Text = header.PlayNowText;
        this._play.IsVisible = header.PlayNow is not null;
        this._more.IsVisible = header.Actions.Count > 0;
    }

    #endregion

    #region Properties

    /// <summary>
    /// Where the title ends, from the top of the heading: past it the bar of the page shows the title
    /// </summary>
    public double TitleBottom => this._title.Y + this._title.Height;

    #endregion
}
