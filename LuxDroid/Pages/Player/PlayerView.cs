using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Pages.Music;
using LuxDroid.Platform;
using LuxDroid.Playback;
using LuxDroid.Server;
using LuxHPA.Api;
using LuxHPA.Design.Tokens;
using LuxDroid.Design;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages.Player;

/// <summary>
/// The player of the phone, drawn around the cover: the tint of the cover behind, the indicator of the signal path on
/// top, the cover, title and artist, the position, the transport, the volume in dB with the mute, and the queue, the
/// heart, LuxDSP and «…», which opens the action sheet. Without a server it is Home: the indicator and why the music
/// tabs cannot work, in place of the title. It follows the state while it is on screen, and moves the position on
/// while the app is visible.
/// </summary>
public sealed class PlayerView : Grid
{
    #region Constants

    /// <summary>
    /// The drag down on the cover that closes the player
    /// </summary>
    private const double CLOSE_DRAG = 120;

    /// <summary>
    /// The margin in dp at the sides of the player
    /// </summary>
    private const double SIDE_MARGIN = 24;

    #endregion

    #region Class fields

    /// <summary>
    /// LuxDSP as the phone sees it
    /// </summary>
    private readonly PhoneServer _server;

    /// <summary>
    /// The state of the phone and of LuxDSP
    /// </summary>
    private readonly PhoneStatus _status;

    /// <summary>
    /// Whether a page of the app is on the screen
    /// </summary>
    private readonly AppVisibility _visibility;

    /// <summary>
    /// The navigation of the music tabs, which goes to the album or the artist of a track
    /// </summary>
    private readonly MusicNavigator _navigator;

    /// <summary>
    /// What the music tabs do on the music server, which runs the commands and shows their failures
    /// </summary>
    private readonly MusicCommands _commands;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The player without a server, the home while the music tabs cannot work
    /// </summary>
    private readonly bool _serverless;

    /// <summary>
    /// The host of the player of the phone
    /// </summary>
    private readonly LuxDroidHost _host;

    /// <summary>
    /// The cover of the track
    /// </summary>
    private readonly Cover _cover;

    /// <summary>
    /// The room of the cover, which takes the largest square in it
    /// </summary>
    private readonly SquareCell _coverCell = new SquareCell();

    /// <summary>
    /// The title of the track, or why the music tabs cannot work
    /// </summary>
    private readonly Label _title = new Label { MaxLines = 2, LineBreakMode = LineBreakMode.TailTruncation }.Typed(LuxType.DisplaySm);

    /// <summary>
    /// The artist of the track; a tap opens the artist
    /// </summary>
    private readonly Label _artist = new Label { MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation }.Typed(LuxType.Body);

    /// <summary>
    /// The text of the indicator of the signal path
    /// </summary>
    private readonly Label _indicator = new Label { VerticalTextAlignment = TextAlignment.Center }.Typed(LuxType.BodyStrong);

    /// <summary>
    /// The dot of the indicator while the hub is opening again
    /// </summary>
    private readonly Ellipse _indicatorDot = new Ellipse { WidthRequest = 8, HeightRequest = 8, Fill = new SolidColorBrush(Palette.Current(Palette.Warning)) };

    /// <summary>
    /// The position of the track
    /// </summary>
    private readonly Microsoft.Maui.Controls.Slider _position = new Microsoft.Maui.Controls.Slider { Minimum = 0, Maximum = 1 };

    /// <summary>
    /// The time played
    /// </summary>
    private readonly Label _elapsed = new Label().Typed(LuxType.Mono);

    /// <summary>
    /// The duration of the track
    /// </summary>
    private readonly Label _duration = new Label { HorizontalTextAlignment = TextAlignment.End }.Typed(LuxType.Mono);

    /// <summary>
    /// The repeat mode
    /// </summary>
    private readonly IconButton _repeat;

    /// <summary>
    /// The previous track
    /// </summary>
    private readonly IconButton _previous;

    /// <summary>
    /// Play and pause
    /// </summary>
    private readonly IconButton _playPause;

    /// <summary>
    /// The wheel in place of play while the track loads
    /// </summary>
    private readonly ActivityIndicator _loading = new ActivityIndicator { IsRunning = true, WidthRequest = 40, HeightRequest = 40 };

    /// <summary>
    /// The next track
    /// </summary>
    private readonly IconButton _next;

    /// <summary>
    /// The shuffle
    /// </summary>
    private readonly IconButton _shuffle;

    /// <summary>
    /// The heart
    /// </summary>
    private readonly IconButton _favorite;

    /// <summary>
    /// «…», which opens the action sheet of the track
    /// </summary>
    private readonly IconButton _more;

    /// <summary>
    /// The images of the music server
    /// </summary>
    private readonly MusicServerImages _images;

    /// <summary>
    /// The position with the time played and the duration
    /// </summary>
    private readonly View _timeRow;

    /// <summary>
    /// The volume
    /// </summary>
    private readonly PlayerVolumeRow _volumeRow;

    /// <summary>
    /// The cover and the controls, one above the other or side by side
    /// </summary>
    private readonly Grid _layout = new Grid();

    /// <summary>
    /// The title, the artist and the controls
    /// </summary>
    private readonly VerticalStackLayout _controls = new VerticalStackLayout { Spacing = 8, VerticalOptions = LayoutOptions.Center };

    /// <summary>
    /// Beside the cover the controls have the height of the screen only: what does not fit scrolls
    /// </summary>
    private readonly ScrollView _sideControls = new ScrollView();

    /// <summary>
    /// The timer that moves the position on while the view is on screen and the app is visible
    /// </summary>
    private VisibleTicker? _ticker;

    /// <summary>
    /// The position is being dragged
    /// </summary>
    private bool _seeking;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the player
    /// </summary>
    /// <param name="services">The services of the app</param>
    /// <param name="close">
    /// Closes the player; null for the player without a server, the home while the music tabs cannot work
    /// </param>
    public PlayerView(IServiceProvider services, Action? close)
    {
        Grid times;
        Grid transport;
        FlexLayout bottomRow;
        Grid top;

        this._serverless = close is null;
        this._server = services.GetRequiredService<PhoneServer>();
        this._status = services.GetRequiredService<PhoneStatus>();
        this._visibility = services.GetRequiredService<AppVisibility>();
        this._navigator = services.GetRequiredService<MusicNavigator>();
        this._commands = services.GetRequiredService<MusicCommands>();
        this._texts = services.GetRequiredService<IStringLocalizer<AppTexts>>();
        this._host = services.GetRequiredService<LuxDroidHost>();
        this.Themed(BackgroundColorProperty, Palette.SurfaceBg);

        this._images = services.GetRequiredService<MusicServerImages>();
        this._cover = new Cover(this._images, CoverSide);
        this._cover.Fetched += this.Tint;
        this._coverCell.Content = this._cover;
        this._loading.Themed(ActivityIndicator.ColorProperty, Palette.Accent);

        foreach (Label label in new Label[] { this._title, this._elapsed, this._duration, this._indicator })
            label.Themed(Label.TextColorProperty, Palette.Text1);
        this._artist.Themed(Label.TextColorProperty, Palette.Text2);
        // Without a server, the cause that asks for the sign-in opens it, and the one that asks for the local network
        // asks for it, or opens the settings of Android once Android no longer asks
        this._title.GestureRecognizers.Add(new TapGestureRecognizer
        {
            Command = new Command(() =>
            {
                if (!this._serverless)
                    return;
                if (this._server.Link == ServerLink.LoginNeeded)
                    SignInSheet.Show(services);
                else if (this._status.Problem == PhoneProblem.WaitingForLocalNetwork)
                    this._host.RequestLocalNetwork();
            }),
        });
        this._artist.GestureRecognizers.Add(new TapGestureRecognizer
        {
            Command = new Command(() =>
            {
                CurrentTrack? track = this._server.Current?.NowPlaying;
                if (track is not null)
                    _ = this._navigator.GoToArtistAsync(track);
            }),
        });
        this._position.Themed(Microsoft.Maui.Controls.Slider.MinimumTrackColorProperty, Palette.Accent).Themed(Microsoft.Maui.Controls.Slider.ThumbColorProperty, Palette.Accent);
        this._position.DragStarted += (_, _) => this._seeking = true;
        this._position.DragCompleted += (_, _) =>
        {
            this._seeking = false;
            this.Send(new PlayerCommand.Seek(this._position.Value), "player.commandFailed");
        };

        this._repeat = new IconButton(LuxIcons.Repeat, 48, () => this.Send(new PlayerCommand.SetRepeat(this._server.Current?.Player.Repeat switch
        {
            RepeatMode.Off => RepeatMode.All,
            RepeatMode.All => RepeatMode.One,
            _ => RepeatMode.Off,
        }), "player.commandFailed")) { HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        this._previous = new IconButton(LuxIcons.Previous, 56, () => this.Send(new PlayerCommand.Previous(), "player.commandFailed")) { Tint = Palette.Text1, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        this._playPause = new IconButton(LuxIcons.Play, 72, () => this.Send(
            this._server.Current?.Player.State == PlayState.Playing ? new PlayerCommand.Pause() : new PlayerCommand.Play(), "player.commandFailed")) { Filled = true };
        this._next = new IconButton(LuxIcons.Next, 56, () => this.Send(new PlayerCommand.Next(), "player.commandFailed")) { Tint = Palette.Text1, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        this._shuffle = new IconButton(LuxIcons.Shuffle, 48, () => this.Send(new PlayerCommand.SetShuffle(this._server.Current?.Player.Shuffle != true), "player.commandFailed")) { HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        this._favorite = new IconButton(LuxIcons.Favorite, 48, () => this.Send(
            this._server.Current?.NowPlaying?.Favorite == true ? new PlayerCommand.RemoveFavorite() : new PlayerCommand.AddFavorite(), "player.commandFailed"));
        this._more = new IconButton(LuxIcons.More, 48, this.ShowMenu);

        times = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)], Padding = new Thickness(16, 0) };
        times.Add(this._elapsed, 0);
        times.Add(this._duration, 1);
        this._timeRow = new VerticalStackLayout { Spacing = 0, Children = { this._position, times } };
        this._volumeRow = new PlayerVolumeRow(
            services.GetRequiredService<LuxDroidPlayer>(), this._host, this._server, this._commands, services.GetRequiredService<Formats>(),
            services.GetRequiredService<ILogger<PhoneVolume>>());
        transport = this.Transport();
        // The buttons shown share the row evenly: a hidden heart or «…» leaves no gap
        bottomRow = new FlexLayout
        {
            JustifyContent = Microsoft.Maui.Layouts.FlexJustify.SpaceAround,
            AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Center,
            Children = { new IconButton(LuxIcons.Queue, 48, () => QueueSheet.Show(services)), this._favorite, Settings.LuxDspAdminPage.Button(this._texts), this._more },
        };
        top = this.Top(services, close);
        this._controls.Add(new VerticalStackLayout { Spacing = 2, Padding = new Thickness(8, 0), Children = { this._title, this._artist } });
        if (!this._serverless)
        {
            this._controls.Add(this._timeRow);
            this._controls.Add(transport);
            this._controls.Add(this._volumeRow);
            this._controls.Add(bottomRow);
        }
        this.RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)];
        this.Add(top, 0, 0);
        this.Add(this._layout, 0, 1);
        this._layout.Padding = new Thickness(SIDE_MARGIN, 8, SIDE_MARGIN, 16);
        // The layout of the orientation of the screen from the start, then again when the view turns
        this.Arrange(DeviceDisplay.Current.MainDisplayInfo.Width > DeviceDisplay.Current.MainDisplayInfo.Height);
        this.SizeChanged += this.OnSizeChanged;

        // A drag down closes the player
        if (close is not null)
        {
            PanGestureRecognizer drag = new PanGestureRecognizer();
            drag.PanUpdated += (_, pan) =>
            {
                if (pan.StatusType == GestureStatus.Running && pan.TotalY > CLOSE_DRAG)
                    close();
            };
            this._cover.GestureRecognizers.Add(drag);
        }

        // The view shows the state it has from its first frame; it follows the changes while it is on the screen
        this.Update();
        this.Loaded += this.OnLoaded;
        this.Unloaded += this.OnUnloaded;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The repeat, the previous track, play and pause with the wheel of the loading, the next track and the shuffle
    /// </summary>
    /// <returns>The row</returns>
    private Grid Transport()
    {
        Grid playSlot = new Grid { WidthRequest = 72, HeightRequest = 72, Children = { this._playPause, this._loading } };
        Grid transport = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)],
            HorizontalOptions = LayoutOptions.Fill,
        };

        transport.Add(this._repeat, 0);
        transport.Add(this._previous, 1);
        transport.Add(playSlot, 2);
        transport.Add(this._next, 3);
        transport.Add(this._shuffle, 4);
        return transport;
    }

    /// <summary>
    /// The top of the player: the arrow that closes it, when it closes, and the indicator of the signal path in a pill,
    /// which opens the signal path
    /// </summary>
    /// <param name="services">The services of the app, for the signal path</param>
    /// <param name="close">Closes the player; null without a server</param>
    /// <returns>The top</returns>
    private Grid Top(IServiceProvider services, Action? close)
    {
        Border pill = new Border
        {
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 16 },
            Padding = new Thickness(14, 6),
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            Content = new HorizontalStackLayout { Spacing = 8, Children = { this._indicatorDot, this._indicator } },
        }.Themed(BackgroundColorProperty, Palette.Surface2);
        Grid top = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)], HeightRequest = 56, Padding = new Thickness(4, 0) };

        pill.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(() => SignalPathSheet.Show(services)) });
        if (close is not null)
            top.Add(new IconButton(LuxIcons.ClosePlayer, 48, close) { HorizontalOptions = LayoutOptions.Start }, 0);
        top.Add(pill, 1);
        return top;
    }

    /// <summary>
    /// Follows the state, the volume and the position while the view is on the screen
    /// </summary>
    /// <param name="sender">The view</param>
    /// <param name="args">The arguments of the event</param>
    private void OnLoaded(object? sender, EventArgs args)
    {
        this._server.Changed += this.Update;
        this._host.StateChanged += this.Update;
        this._volumeRow.Follow();
        this._ticker = new VisibleTicker(this.Dispatcher, this._visibility, TimeSpan.FromMilliseconds(500), this.ShowPosition);
        this._ticker.Start();
        this.Update();
    }

    /// <summary>
    /// Stops following the state, the volume and the position when the view leaves the screen
    /// </summary>
    /// <param name="sender">The view</param>
    /// <param name="args">The arguments of the event</param>
    private void OnUnloaded(object? sender, EventArgs args)
    {
        this._server.Changed -= this.Update;
        this._host.StateChanged -= this.Update;
        this._volumeRow.Release();
        this._ticker?.Stop();
    }

    /// <summary>
    /// Lays out the cover and the controls again when the view turns
    /// </summary>
    /// <param name="sender">The view</param>
    /// <param name="args">The arguments of the event</param>
    private void OnSizeChanged(object? sender, EventArgs args)
    {
        if (this.Width > 0 && this.Height > 0)
            this.Arrange(this.Width > this.Height);
    }

    /// <summary>
    /// Lays out the cover and the controls: one above the other on a tall screen, where the cover takes the room the
    /// controls leave, as large a square as fits; side by side on a wide one, where the controls scroll when they are
    /// taller than the screen
    /// </summary>
    /// <param name="wide">The view is wider than tall</param>
    private void Arrange(bool wide)
    {
        if (this._layout.Children.Count > 0 && wide == (this._layout.ColumnDefinitions.Count > 1))
            return;

        this._layout.Clear();
        this._layout.RowDefinitions.Clear();
        this._layout.ColumnDefinitions.Clear();
        if (wide)
        {
            this._layout.ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)];
            this._layout.ColumnSpacing = 24;
            this._layout.Add(this._coverCell, 0, 0);
            this._sideControls.Content = this._controls;
            this._layout.Add(this._sideControls, 1, 0);
        }
        else
        {
            this._layout.RowDefinitions = [new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto)];
            this._layout.RowSpacing = 16;
            this._layout.Add(this._coverCell, 0, 0);
            this._sideControls.Content = null;
            this._layout.Add(this._controls, 0, 1);
        }
    }

    /// <summary>
    /// Shows the state of the player on the music server and of the phone
    /// </summary>
    private void Update()
    {
        Followed? current;
        CurrentTrack? track;
        List<TransportCommand>? commands;
        PlayState? state;
        RepeatMode? repeat;
        RadioState? radio;

        this._indicator.Text = this._status.Indicator;
        this._indicatorDot.IsVisible = this._status.Reconnecting;
        if (this._serverless)
        {
            this._cover.Key = null;
            this._title.Text = this._status.Cause;
            this._title.Themed(Label.TextColorProperty,
                this._server.Link == ServerLink.LoginNeeded || this._status.Problem == PhoneProblem.WaitingForLocalNetwork ? Palette.Accent : Palette.Text1);
            this._artist.Text = null;
            this.Background = null;
            return;
        }

        current = this._server.Current;
        track = current?.NowPlaying;
        commands = current?.Player.Commands;
        this._cover.Key = track?.ImageKey;
        if (track?.ImageKey is null)
            this.Background = null;
        this._title.Text = track?.Line1;
        this._artist.Text = track?.Line2;
        this._timeRow.IsVisible = track is not null;
        this._position.IsEnabled = commands?.Contains(TransportCommand.Seek) == true;

        state = current?.Player.State;
        this._playPause.IsVisible = state != PlayState.Loading;
        this._loading.IsVisible = state == PlayState.Loading;
        this._playPause.Icon = state == PlayState.Playing ? LuxIcons.Pause : LuxIcons.Play;
        this._playPause.IsEnabled = commands?.Contains(state == PlayState.Playing ? TransportCommand.Pause : TransportCommand.Play) == true;
        this._previous.IsEnabled = commands?.Contains(TransportCommand.Previous) == true;
        this._next.IsEnabled = commands?.Contains(TransportCommand.Next) == true;

        repeat = current?.Player.Repeat;
        this._repeat.Icon = repeat == RepeatMode.One ? LuxIcons.RepeatOne : LuxIcons.Repeat;
        this._repeat.Selected = repeat != RepeatMode.Off;
        this._shuffle.Selected = current?.Player.Shuffle == true;
        this._favorite.IsVisible = this._server.Info is not null && track?.Favorite is not null;
        this._favorite.Icon = track?.Favorite == true ? LuxIcons.FavoriteSelected : LuxIcons.Favorite;
        this._favorite.Selected = track?.Favorite == true;
        radio = current?.Player.Radio;
        this._more.IsVisible = track is not null || radio == RadioState.On || radio == RadioState.Off;
        this.ShowPosition();
    }

    /// <summary>
    /// Moves the position on from the one of the last state, while the track plays
    /// </summary>
    private void ShowPosition()
    {
        CurrentTrack? track = this._server.Current?.NowPlaying;
        double at;
        double length;

        if (track is null || this._seeking)
            return;

        at = this._status.TrackPosition;
        length = track.Duration ?? 0;
        if (length > 0)
            at = Math.Min(at, length);
        this._position.Maximum = Math.Max(length, 1);
        this._position.Value = Math.Min(at, this._position.Maximum);
        this._elapsed.Text = Formats.TrackTime(at);
        this._duration.Text = length > 0 ? Formats.TrackTime(length) : null;
    }

    /// <summary>
    /// Opens the action sheet of the track: Go to album, Go to artist, Start radio where the track offers it, and Auto
    /// radio where the music server offers it; without a track its head is the player
    /// </summary>
    private void ShowMenu()
    {
        List<RowAction> actions = new List<RowAction>();
        Followed? current = this._server.Current;
        CurrentTrack? track = current?.NowPlaying;
        RadioState? radio = current?.Player.Radio;

        if (track is not null)
        {
            actions.Add(new RowAction(this._texts["music.goToAlbum"], () => this._navigator.GoToAlbumAsync(track), Icon: LuxIcons.GoToAlbum));
            actions.Add(new RowAction(this._texts["music.goToArtist"], () => this._navigator.GoToArtistAsync(track), Icon: LuxIcons.GoToArtist));
            if (track.StartsRadio && track.Ref is not null)
            {
                string trackRef = track.Ref;
                actions.Add(new RowAction(this._texts["player.actions.start_radio"], () => this._commands.PlayAsync(trackRef, ItemAction.StartRadio), Icon: LuxIcons.StartRadio));
            }
        }
        if (radio == RadioState.On || radio == RadioState.Off)
        {
            bool on = radio == RadioState.On;
            actions.Add(new RowAction(this._texts["player.radio"], () => this._server.SendAsync(new PlayerCommand.SetRadio(!on)), 1, on));
        }
        ActionSheet.Show(this._images, track is null
            ? new ActionHead(current?.Player.Name ?? string.Empty, null, null, LuxIcons.Players)
            : new ActionHead(track.Line1, track.Line2, track.ImageKey, LuxIcons.TrackPlaceholder), actions);
    }

    /// <summary>
    /// Sends a command to the player of the phone; a failure comes as a Snackbar
    /// </summary>
    /// <param name="command">The command</param>
    /// <param name="failure">The key of the text of the failure</param>
    private void Send(PlayerCommand command, string failure)
    {
        _ = this._commands.RunAsync(failure, () => this._server.SendAsync(command));
    }

    /// <summary>
    /// Tints the background with the colour of the cover, faded towards the bottom
    /// </summary>
    /// <param name="image">The cover</param>
    private void Tint(Android.Graphics.Bitmap image)
    {
        using Android.Graphics.Bitmap pixel = Android.Graphics.Bitmap.CreateScaledBitmap(image, 1, 1, true);
        Android.Graphics.Color average = new Android.Graphics.Color(pixel.GetPixel(0, 0));
        Color surface = Palette.Current(Palette.SurfaceBg);
        Color tint = Color.FromRgb(average.R, average.G, average.B);
        Color top = new Color(
            (float)(tint.Red * 0.6 + surface.Red * 0.4), (float)(tint.Green * 0.6 + surface.Green * 0.4), (float)(tint.Blue * 0.6 + surface.Blue * 0.4));
        this.Background = new LinearGradientBrush(
            new GradientStopCollection { new GradientStop(top, 0), new GradientStop(surface, 0.85f) }, new Point(0, 0), new Point(0, 1));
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

            return Math.Min(metrics.WidthPixels, metrics.HeightPixels) / metrics.Density - 2 * SIDE_MARGIN;
        }
    }

    #endregion
}
