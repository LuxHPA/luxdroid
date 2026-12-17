using Android.Animation;
using LuxHPA.Design.Geometry;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// The parts of the player that its page builds: the cover, the wings, the line of the signal path and the buttons; at
/// home without a server only the cover and the line, as a tag
/// </summary>
/// <param name="Cover">The cover of the track</param>
/// <param name="Signal">The line of the signal path</param>
/// <param name="Wings">The wings with the hero chip</param>
/// <param name="Close">The button that closes the player, <c>chevron-down</c></param>
/// <param name="Favorite">The heart</param>
/// <param name="More">«…», which opens the action sheet of the track</param>
/// <param name="Transport">Shuffle, previous, next and repeat</param>
/// <param name="Volume">The row of the volume</param>
/// <param name="Actions">The queue and LuxDSP</param>
public sealed record PlayerParts(
    Cover Cover,
    SignalLine Signal,
    Wings? Wings = null,
    View? Close = null,
    View? Favorite = null,
    View? More = null,
    IReadOnlyList<View>? Transport = null,
    View? Volume = null,
    IReadOnlyList<View>? Actions = null);

/// <summary>
/// How the player without a server tells why the music tabs cannot work
/// </summary>
public enum PlayerCause
{
    /// <summary>
    /// A tapered title, on two lines where one is not enough
    /// </summary>
    Title,

    /// <summary>
    /// A tapered title in <c>accent</c>, which a tap acts on
    /// </summary>
    Action,

    /// <summary>
    /// A long message in <c>type.body</c>, as an update to make
    /// </summary>
    Message,

    /// <summary>
    /// The loading thread with the message in <c>type.secondary</c>, while LuxDSP is being reached
    /// </summary>
    Waiting,
}

/// <summary>
/// The layout of the player at full screen, on <c>surface.bg</c> under the bars of the system: upright, the row with
/// <c>chevron-down</c>, the album in <c>type.label</c>, the heart and «…»; the cover as large a square as the rest
/// leaves; the title in <c>display-md</c> with the artist; the wings; the line of the signal path; the transport; the
/// volume; the queue and LuxDSP. Wide, the cover stands at the left as tall as the room and the rest is a column at its
/// right, with the queue and LuxDSP in the row of the transport, which scrolls when it is taller than the room. At home
/// without a server, inside the frame: the tag with the state of the player, the cover, and why the music tabs cannot
/// work in place of the title. The player opens from the foot: its wings rise closed from the axis of the foot
/// and open, while the rest fades in.
/// </summary>
public sealed class PlayerLayout : Grid
{
    #region Constants

    /// <summary>
    /// The margin of the player at its sides
    /// </summary>
    private const double SIDE = LuxSpace.Space24;

    /// <summary>
    /// The height of the top row
    /// </summary>
    private const double TOP_ROW = 52;

    /// <summary>
    /// How far the buttons at the ends of a row reach out of the content, so their icons stand 4 dp inside
    /// </summary>
    private const double BUTTON_OVERHANG = (LuxSizes.TouchMin - LuxSizes.Icon) / 2 - LuxSpace.Space4;

    /// <summary>
    /// The distance of the title from the cover, upright
    /// </summary>
    private const double TITLE_ABOVE = 22;

    /// <summary>
    /// The distance of the wings from the artist
    /// </summary>
    private const double WINGS_ABOVE = LuxSpace.Space16;

    /// <summary>
    /// The distance of the text of the line of the signal path from the wings
    /// </summary>
    private const double SIGNAL_ABOVE = LuxSpace.Space4;

    /// <summary>
    /// The distance of the icons of the transport from the text of the line of the signal path
    /// </summary>
    private const double TRANSPORT_ABOVE = 22;

    /// <summary>
    /// The distance between the icons of the transport and of the volume
    /// </summary>
    private const double VOLUME_ABOVE = LuxSpace.Space28;

    /// <summary>
    /// The distance between the icons of the volume and of the queue
    /// </summary>
    private const double ACTIONS_ABOVE = LuxSpace.Space20;

    /// <summary>
    /// The room under the player, above the bar of the system
    /// </summary>
    private const double BOTTOM = LuxSpace.Space20;

    /// <summary>
    /// The room above the player beside the cover, under the bar of the system
    /// </summary>
    private const double WIDE_TOP = 6;

    /// <summary>
    /// The room under the player beside the cover, above the bar of the system
    /// </summary>
    private const double WIDE_BOTTOM = 26;

    /// <summary>
    /// The distance of the column from the cover
    /// </summary>
    private const double WIDE_GAP = 30;

    /// <summary>
    /// The distance of the title from the top row, beside the cover
    /// </summary>
    private const double WIDE_TITLE_ABOVE = LuxSpace.Space4;

    /// <summary>
    /// The distance of the wings from the artist, beside the cover
    /// </summary>
    private const double WIDE_WINGS_ABOVE = LuxSpace.Space12;

    /// <summary>
    /// The distance of the icons of the transport from the text of the line of the signal path, beside the cover
    /// </summary>
    private const double WIDE_TRANSPORT_ABOVE = LuxSpace.Space16;

    /// <summary>
    /// The distance of the volume from the transport, in their row beside the cover
    /// </summary>
    private const double WIDE_VOLUME_GAP = LuxSpace.Space28;

    #endregion

    #region Class fields

    /// <summary>
    /// The parts of the player
    /// </summary>
    private readonly PlayerParts _parts;

    /// <summary>
    /// The player is the home without a server, inside the frame
    /// </summary>
    private readonly bool _serverless;

    /// <summary>
    /// The background, which fades in as the player opens
    /// </summary>
    private readonly BoxView _backdrop = new BoxView();

    /// <summary>
    /// The cover and the rest, one above the other or side by side
    /// </summary>
    private readonly Grid _face = new Grid();

    /// <summary>
    /// The room of the cover, which takes the largest square in it
    /// </summary>
    private readonly SquareCell _cover = new SquareCell();

    /// <summary>
    /// The top row
    /// </summary>
    private readonly Grid _top = new Grid { HeightRequest = TOP_ROW };

    /// <summary>
    /// The album, in the top row
    /// </summary>
    private readonly Label _album = new Label { HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation }.Typed(LuxType.Label);

    /// <summary>
    /// The title of the track, or why the music tabs cannot work
    /// </summary>
    private readonly TaperTitle _title;

    /// <summary>
    /// The artist of the track
    /// </summary>
    private readonly Label _artist = new Label { MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation }.Typed(LuxType.Secondary);

    /// <summary>
    /// A long message of why the music tabs cannot work, in place of the title
    /// </summary>
    private readonly Label _message = new Label { IsVisible = false }.Typed(LuxType.Body);

    /// <summary>
    /// The loading thread while LuxDSP is being reached
    /// </summary>
    private readonly LoadingThread _waiting = new LoadingThread { IsVisible = false };

    /// <summary>
    /// The title and the artist, or why the music tabs cannot work
    /// </summary>
    private readonly VerticalStackLayout _heading = new VerticalStackLayout();

    /// <summary>
    /// The row of the transport
    /// </summary>
    private readonly FlexLayout _transport = new FlexLayout { HeightRequest = LuxSizes.TouchMin, AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Center };

    /// <summary>
    /// The transport with the volume at its right, beside the cover
    /// </summary>
    private readonly Grid _controls = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)], ColumnSpacing = WIDE_VOLUME_GAP };

    /// <summary>
    /// The row of the queue and LuxDSP, upright
    /// </summary>
    private readonly FlexLayout _actions = new FlexLayout { HeightRequest = LuxSizes.TouchMin, JustifyContent = Microsoft.Maui.Layouts.FlexJustify.SpaceAround, AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Center };

    /// <summary>
    /// Everything under or beside the cover
    /// </summary>
    private readonly VerticalStackLayout _column = new VerticalStackLayout();

    /// <summary>
    /// Beside the cover the column has the height of the screen only: what does not fit scrolls
    /// </summary>
    private readonly ScrollView _scroll = new ScrollView { VerticalScrollBarVisibility = ScrollBarVisibility.Never };

    /// <summary>
    /// The layout is wide; null before the first layout
    /// </summary>
    private bool? _wide;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the layout
    /// </summary>
    /// <param name="parts">The parts of the player</param>
    /// <param name="serverless">The player is the home without a server, inside the frame</param>
    public PlayerLayout(PlayerParts parts, bool serverless)
    {
        HorizontalStackLayout ends;

        this._parts = parts;
        this._serverless = serverless;
        this._title = new TaperTitle { Largest = serverless ? LuxType.DisplaySm : LuxType.DisplayMd, TwoLines = serverless };
        this._album.Themed(Label.TextColorProperty, Palette.Text2);
        this._artist.Themed(Label.TextColorProperty, Palette.Text2);
        this._message.Themed(Label.TextColorProperty, Palette.Text1);
        this._cover.Content = parts.Cover;
        this._title.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(() => this.TitleTapped?.Invoke()) });
        this._artist.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(() => this.ArtistTapped?.Invoke()) });
        this._heading.Add(this._title);
        this._heading.Add(this._artist);
        this._heading.Add(this._message);
        this._heading.Add(this._waiting);

        if (!serverless)
        {
            this._top.Margin = new Thickness(-BUTTON_OVERHANG, 0);
            this._top.Add(this._album);
            if (parts.Close is not null)
            {
                parts.Close.HorizontalOptions = LayoutOptions.Start;
                this._top.Add(parts.Close);
            }
            ends = new HorizontalStackLayout { HorizontalOptions = LayoutOptions.End };
            foreach (View? button in new[] { parts.Favorite, parts.More })
            {
                if (button is not null)
                    ends.Add(button);
            }
            this._top.Add(ends);
            this._transport.Margin = new Thickness(-BUTTON_OVERHANG, 0);
        }

        this._backdrop.Themed(BoxView.ColorProperty, Palette.SurfaceBg);
        this.SafeAreaEdges = SafeAreaEdges.None;
        this.DescendantAdded += PageContent.Unpadded;
        if (!serverless)
            this.Add(this._backdrop);
        this.Add(this._face);
        this.SizeChanged += (_, _) =>
        {
            if (this.Width <= 0 || this.Height <= 0)
                return;
            this.Arrange(this.Width > this.Height);
            this.Fit();
        };
        if (!serverless)
            WindowEdges.Follow(this, this.Fit);
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised at a tap on the title
    /// </summary>
    public event Action? TitleTapped;

    /// <summary>
    /// Raised at a tap on the artist
    /// </summary>
    public event Action? ArtistTapped;

    #endregion

    #region Public methods

    /// <summary>
    /// Shows the track: the album, the title and the artist
    /// </summary>
    /// <param name="album">The album; null hides it</param>
    /// <param name="title">The title; null leaves it empty</param>
    /// <param name="artist">The artist; null leaves it empty</param>
    public void Show(string? album, string? title, string? artist)
    {
        this._album.Text = album;
        this._title.Text = title ?? string.Empty;
        this._artist.Text = artist;
    }

    /// <summary>
    /// Shows why the music tabs cannot work, in place of the title
    /// </summary>
    /// <param name="cause">Why the music tabs cannot work</param>
    /// <param name="look">How it is told</param>
    public void Show(string cause, PlayerCause look)
    {
        bool title = look is PlayerCause.Title or PlayerCause.Action;

        this._title.IsVisible = title;
        this._title.Text = title ? cause : string.Empty;
        this._title.Color = look == PlayerCause.Action ? Palette.Accent : Palette.Text1;
        this._artist.IsVisible = look == PlayerCause.Waiting;
        this._artist.Text = look == PlayerCause.Waiting ? cause : null;
        this._message.IsVisible = look == PlayerCause.Message;
        this._message.Text = look == PlayerCause.Message ? cause : null;
        this._waiting.IsVisible = look == PlayerCause.Waiting;
    }

    /// <summary>
    /// Opens the player from the foot: the wings rise closed from the axis of the foot and open over
    /// <c>motion.confluence</c>, the chip grows from the side of the chip of the foot, the background and the rest fade
    /// in over the pages under the window of the player
    /// </summary>
    /// <param name="page">The page of the player, whose window lets the pages under it show through</param>
    public void Converge(Page page)
    {
        // All but the wings fade in
        List<VisualElement> fading = [this._top, this._cover, this._heading, this._parts.Signal, this._transport, this._actions];
        Wings? rising = this._parts.Wings;

        if (rising is null)
            return;
        if (this._parts.Volume is not null)
            fading.Add(this._parts.Volume);

        page.BackgroundColor = Colors.Transparent;
        this._backdrop.Opacity = 0;
        foreach (VisualElement element in fading)
            element.Opacity = 0;
        rising.Opacity = 0;

        void Start(object? sender, EventArgs args)
        {
            if (rising.Height <= 0 || rising.View is not WingsView wings)
                return;

            rising.SizeChanged -= Start;
            // The wings are where the layout put them once Android laid them out
            wings.Post(() =>
            {
                rising.Opacity = 1;
                this.Rise(wings, fading);
            });
        }

        rising.SizeChanged += Start;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Lays out the cover and the rest: one above the other on a tall screen, where the cover takes the room the rest
    /// leaves, as large a square as fits; side by side on a wide one, where the rest scrolls when it is taller than the
    /// screen
    /// </summary>
    /// <param name="wide">The view is wider than tall</param>
    private void Arrange(bool wide)
    {
        PlayerParts parts = this._parts;

        if (wide == this._wide)
            return;

        this._wide = wide;
        this._face.Clear();
        this._face.RowDefinitions.Clear();
        this._face.ColumnDefinitions.Clear();
        this._column.Clear();
        this._controls.Clear();
        this._transport.Clear();
        this._actions.Clear();
        this._scroll.Content = null;
        parts.Wings?.Compact = wide;

        foreach (View button in parts.Transport ?? [])
            this._transport.Add(button);
        foreach (View button in parts.Actions ?? [])
            (wide ? this._transport : this._actions).Add(button);

        // The line, the transport and the volume are as tall as the touch area: their texts and icons keep the
        // distances of the design
        this._heading.Margin = new Thickness(0, this._serverless ? 0 : wide ? WIDE_TITLE_ABOVE : TITLE_ABOVE, 0, 0);
        parts.Wings?.Margin = parts.Wings.Margin with { Top = wide ? WIDE_WINGS_ABOVE : WINGS_ABOVE };
        parts.Signal.Margin = new Thickness(0, this._serverless ? 0 : SIGNAL_ABOVE - (LuxSizes.TouchMin - LuxType.Mono.LineHeight) / 2, 0, 0);
        // Beside the cover the album follows the arrow; upright it stands in the middle of the row
        this._album.HorizontalTextAlignment = wide ? TextAlignment.Start : TextAlignment.Center;
        this._album.Margin = new Thickness(wide ? LuxSizes.TouchMin : LuxSizes.TouchMin * 2, 0, LuxSizes.TouchMin * 2, 0);

        // Beside the cover the transport takes the room of its buttons and the volume the rest of their row
        this._transport.JustifyContent = wide ? Microsoft.Maui.Layouts.FlexJustify.Start : Microsoft.Maui.Layouts.FlexJustify.SpaceBetween;
        this._transport.Margin = this._transport.Margin with
        {
            Top = (wide ? WIDE_TRANSPORT_ABOVE : TRANSPORT_ABOVE) - (LuxSizes.TouchMin - LuxType.Mono.LineHeight) / 2 - (LuxSizes.TouchMin - LuxSizes.Icon) / 2,
        };
        parts.Volume?.Margin = parts.Volume.Margin with { Top = wide ? this._transport.Margin.Top : VOLUME_ABOVE - (LuxSizes.TouchMin - LuxSizes.Icon) };
        this._actions.Margin = new Thickness(0, ACTIONS_ABOVE - (LuxSizes.TouchMin - LuxSizes.Icon), 0, 0);

        // The top row, or the tag at home, heads the column beside the cover and the page above it
        if (wide)
            this._column.Add(this._serverless ? parts.Signal : this._top);
        this._column.Add(this._heading);
        if (!this._serverless)
        {
            if (parts.Wings is not null)
                this._column.Add(parts.Wings);
            this._column.Add(parts.Signal);
            if (wide)
            {
                this._controls.Add(this._transport, 0);
                if (parts.Volume is not null)
                    this._controls.Add(parts.Volume, 1);
                this._column.Add(this._controls);
            }
            else
            {
                this._column.Add(this._transport);
                if (parts.Volume is not null)
                    this._column.Add(parts.Volume);
                this._column.Add(this._actions);
            }
        }

        if (wide)
        {
            this._face.ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)];
            this._face.ColumnSpacing = WIDE_GAP;
            this._column.VerticalOptions = LayoutOptions.Center;
            this._scroll.Content = this._column;
            this._face.Add(this._cover, 0, 0);
            this._face.Add(this._scroll, 1, 0);
        }
        else
        {
            this._face.RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto)];
            this._face.ColumnSpacing = 0;
            this._face.Add(this._serverless ? parts.Signal : this._top, 0, 0);
            this._face.Add(this._cover, 0, 1);
            this._face.Add(this._column, 0, 2);
        }
    }

    /// <summary>
    /// Keeps the player clear of the bars of the system, with its margins, and lets the light of the wings reach the
    /// edge of the screen; beside the rest, the cover is as tall as the room
    /// </summary>
    private void Fit()
    {
        WindowCover? edges = WindowEdges.Read();

        // At home the title stands above the fade at the bottom of the page
        if (this._serverless)
            this._face.Padding = new Thickness(0, 0, 0, PageContent.BOTTOM_FADE);
        else if (edges is not null)
        {
            this._face.Padding = this._wide == true
                ? new Thickness(edges.Bars.Left + SIDE, edges.Bars.Top + WIDE_TOP, edges.Bars.Right + SIDE, edges.Bars.Bottom + WIDE_BOTTOM)
                : new Thickness(edges.Bars.Left + SIDE, edges.Bars.Top, edges.Bars.Right + SIDE, edges.Bars.Bottom + BOTTOM);
            this._parts.Wings?.Reach = edges.Bars.Right + SIDE;
        }
        if (this._wide == true && this.Height > 0)
            this._face.ColumnDefinitions[0].Width = Math.Max(0, this.Height - this._face.Padding.VerticalThickness);
    }

    /// <summary>
    /// Raises the wings from the axis of the foot to their place and opens them, as the rest fades in
    /// </summary>
    /// <param name="wings">The wings of Android</param>
    /// <param name="fading">The parts that fade in</param>
    private void Rise(WingsView wings, List<VisualElement> fading)
    {
        Android.Views.View root = wings.RootView!;
        float density = wings.Resources!.DisplayMetrics!.Density;
        WindowCover? edges = WindowEdges.Read(wings);
        int[] at = new int[2];
        int[] rootAt = new int[2];
        LuxFrame frame = LuxFrame.For(WindowClasses.ForApp(root.Width / density, root.Height / density));
        float footChip = (float)(frame.FootChip / LuxChips.Hero);
        float drop;
        ValueAnimator rise = ValueAnimator.OfFloat(0, 1)!;

        wings.GetLocationOnScreen(at);
        root.GetLocationOnScreen(rootAt);
        drop = rootAt[1] + root.Height - (float)(((edges?.Bars.Bottom ?? 0) + LFrame.FOOT_AXIS) * density) - (at[1] + wings.Height / 2f);
        rise.SetDuration((long)LuxMotion.Confluence.Duration.TotalMilliseconds);
        rise.SetInterpolator(Natives.Interpolator(LuxMotion.Confluence.Curve));
        rise.Update += (_, update) =>
        {
            float share = (float)update.Animation.AnimatedValue!;

            wings.TranslationY = drop * (1 - share);
            wings.Opening = share;
            wings.Chip.ScaleX = footChip + (1 - footChip) * share;
            wings.Chip.ScaleY = wings.Chip.ScaleX;
            this._backdrop.Opacity = share;
            foreach (VisualElement element in fading)
                element.Opacity = share;
        };
        wings.Opening = 0;
        wings.TranslationY = drop;
        rise.Start();
    }

    #endregion

    #region Properties

    /// <summary>
    /// The side in dp of the cover at its largest, upright: the narrow side of the screen within the margins
    /// </summary>
    public static double CoverSide
    {
        get
        {
            using Android.Util.DisplayMetrics metrics = Android.App.Application.Context.Resources!.DisplayMetrics!;

            return Math.Min(metrics.WidthPixels, metrics.HeightPixels) / metrics.Density - 2 * SIDE;
        }
    }

    #endregion
}
