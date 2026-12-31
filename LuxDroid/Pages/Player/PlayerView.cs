// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Pages.Music;
using LuxDroid.Platform;
using LuxDroid.Playback;
using LuxDroid.Server;
using LuxHPA.Api;
using LuxHPA.Api.Presentation;
using LuxDroid.Design;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Player;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Pages.Player;

/// <summary>
/// The player of the phone, on the layout of the player: the album, the heart and «…», which opens the action sheet, on
/// top; the cover, the title and the artist; the wings, which play, pause and move the position; the line of the
/// signal path, which opens it; the transport, the volume with the mute, the queue, the chip of the signal path, which
/// opens it, and LuxDSP. Without a server it is
/// Home: the state of the player, which opens the signal path, the cover and why the music tabs cannot work, in place
/// of the title. It follows the state while it is on screen, and moves the position on while the app is visible.
/// </summary>
public sealed class PlayerView : ContentView
{
    #region Constants

    /// <summary>
    /// The drag down on the cover that closes the player
    /// </summary>
    private const double CLOSE_DRAG = 120;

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
    /// The images of the music server
    /// </summary>
    private readonly MusicServerImages _images;

    /// <summary>
    /// The layout of the player
    /// </summary>
    private readonly PlayerLayout _layout;

    /// <summary>
    /// The cover of the track
    /// </summary>
    private readonly Cover _cover;

    /// <summary>
    /// The wings, which play, pause and move the position; none at home without a server
    /// </summary>
    private readonly Wings? _wings;

    /// <summary>
    /// At home, the address of LuxDSP and the buttons that try again and open its settings, while it is out of reach;
    /// null in the player
    /// </summary>
    private readonly VerticalStackLayout? _remedy;

    /// <summary>
    /// At home, the address of LuxDSP, in <c>type.mono</c>
    /// </summary>
    private readonly Label _address = new Label().Typed(LuxType.Mono).Themed(Label.TextColorProperty, Palette.Text2);

    /// <summary>
    /// The line of the signal path
    /// </summary>
    private readonly SignalLine _signal;

    /// <summary>
    /// The chip of the signal path, between the queue and LuxDSP; none at home without a server
    /// </summary>
    private readonly SignalChip? _chip;

    /// <summary>
    /// The repeat mode
    /// </summary>
    private readonly IconButton _repeat;

    /// <summary>
    /// The previous track
    /// </summary>
    private readonly IconButton _previous;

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
    /// The volume
    /// </summary>
    private readonly PlayerVolumeRow _volumeRow;

    /// <summary>
    /// The timer that moves the position on while the view is on screen and the app is visible
    /// </summary>
    private VisibleTicker? _ticker;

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
        this._serverless = close is null;
        this._server = services.GetRequiredService<PhoneServer>();
        this._status = services.GetRequiredService<PhoneStatus>();
        this._visibility = services.GetRequiredService<AppVisibility>();
        this._navigator = services.GetRequiredService<MusicNavigator>();
        this._commands = services.GetRequiredService<MusicCommands>();
        this._texts = services.GetRequiredService<IStringLocalizer<AppTexts>>();
        this._host = services.GetRequiredService<LuxDroidHost>();
        this._images = services.GetRequiredService<MusicServerImages>();

        this._cover = new Cover(this._images, PlayerLayout.CoverSide);
        if (!this._serverless)
        {
            this._wings = new Wings(() => this.Send(
                this._server.Current?.Player.State == PlayState.Playing ? new PlayerCommand.Pause() : new PlayerCommand.Play()));
            this._wings.Seeked += position => this.Send(new PlayerCommand.Seek(position));
        }
        else
        {
            LuxDroid.Settings.AppSettingsStore settings = services.GetRequiredService<LuxDroid.Settings.AppSettingsStore>();
            LuxDroid.Design.Button retry = new LuxDroid.Design.Button(this._texts["common.retry"]) { Icon = LuxIcons.Retry };
            LuxDroid.Design.Button open = new LuxDroid.Design.Button(this._texts["tabs.settings"]) { Ghost = true };

            // At home the wings stand dead while LuxDSP is out of reach, with its address, a new attempt and its settings
            this._wings = new Wings(() => { });
            this._wings.Show(new WingsTrack(FootState.Unreachable));
            retry.Clicked += (_, _) => this._server.Wake();
            open.Clicked += (_, _) => _ = TabsPage.Shown.OpenAsync(services.GetRequiredService<Settings.SourcePage>());
            this._address.Text = settings.Source.Server?.Authority;
            this._remedy = new VerticalStackLayout { Spacing = LuxSpace.Space28 };
            this._remedy.Add(this._address);
            this._remedy.Add(new ActionRow(retry, open));
        }
        this._signal = new SignalLine(() => SignalPathSheet.Show(services), tag: this._serverless);
        if (!this._serverless)
            this._chip = new SignalChip(() => SignalPathSheet.Show(services));
        this._shuffle = new IconButton(LuxIcons.Shuffle, this._texts["car.shuffleOff"], () => this.Send(new PlayerCommand.SetShuffle(this._server.Current?.Player.Shuffle != true)));
        this._previous = new IconButton(LuxIcons.Previous, this._texts["player.previous"], () => this.Send(new PlayerCommand.Previous())) { Main = true };
        this._next = new IconButton(LuxIcons.Next, this._texts["player.next"], () => this.Send(new PlayerCommand.Next())) { Main = true };
        this._repeat = new IconButton(LuxIcons.Repeat, this._texts["car.repeatOff"], () => this.Send(new PlayerCommand.SetRepeat(this._server.Current?.Player.Repeat.Next() ?? RepeatMode.Off)));
        this._favorite = new IconButton(LuxIcons.Favorite, this._texts["player.favorite"], () => this.Send(
            this._server.Current?.NowPlaying?.Favorite == true ? new PlayerCommand.RemoveFavorite() : new PlayerCommand.AddFavorite()));
        this._more = new IconButton(LuxIcons.More, this._texts["player.more"], this.ShowMenu);
        this._volumeRow = new PlayerVolumeRow(
            services.GetRequiredService<LuxDroidPlayer>(), this._host, this._server, this._commands, services.GetRequiredService<ILogger<PhoneVolume>>());

        this._layout = new PlayerLayout(this._serverless
            ? new PlayerParts(this._cover, this._signal, this._wings, Remedy: this._remedy)
            : new PlayerParts(
                this._cover, this._signal, this._wings,
                Close: new IconButton(LuxIcons.ClosePlayer, this._texts["player.close"], close!),
                Favorite: this._favorite,
                More: this._more,
                Transport: [this._shuffle, this._previous, this._next, this._repeat],
                Volume: this._volumeRow,
                Actions: [new IconButton(LuxIcons.Queue, this._texts["player.queueTitle"], () => QueueSheet.Show(services)), this._chip!, Settings.LuxDspAdminPage.Button(this._texts)]),
            this._serverless);
        // Without a server, the cause that asks for the sign-in opens it, and the one that asks for the local network
        // asks for it, or opens the settings of Android once Android no longer asks
        this._layout.TitleTapped += () =>
        {
            if (!this._serverless)
                return;
            if (this._server.Link == ServerLink.LoginNeeded)
                SignInSheet.Show(services);
            else if (this._status.Problem == PhoneProblem.WaitingForLocalNetwork)
                this._host.RequestLocalNetwork();
        };
        this._layout.ArtistTapped += () =>
        {
            NowPlaying? track = this._server.Current?.NowPlaying;
            if (track is not null)
                _ = this._navigator.GoToArtistAsync(track);
        };
        this.Content = this._layout;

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

    #region Public methods

    /// <summary>
    /// Opens the player from the foot: see <see cref="PlayerLayout.Converge"/>
    /// </summary>
    /// <param name="page">The page of the player</param>
    public void Converge(Page page)
    {
        this._layout.Converge(page);
    }

    #endregion

    #region Private methods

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
    /// Shows the state of the player on the music server and of the phone
    /// </summary>
    private void Update()
    {
        PlayerSnapshot? current;
        NowPlaying? track;
        List<TransportCommand>? commands;
        RepeatMode? repeat;
        RadioState? radio;
        PhoneProblem problem;
        SignalOutput? output;

        // At home the line is the tag with the state of the player; in the player the chip carries the indicator
        if (this._chip is null)
        {
            this._signal.Indicator = this._status.Indicator;
            this._signal.Reconnecting = this._status.Reconnecting;
        }
        else
        {
            output = this._status.SignalOutput;
            this._signal.Output = output;
            this._chip.Indicator = this._status.Indicator;
            this._chip.Format = output?.Format;
            this._chip.Reconnecting = this._status.Reconnecting;
        }
        if (this._serverless)
        {
            problem = this._status.Problem;
            this._cover.Key = null;
            this._layout.Dead = problem == PhoneProblem.Unreachable;
            this._layout.Show(this._status.Cause ?? string.Empty, problem switch
            {
                PhoneProblem.Connecting => PlayerCause.Waiting,
                PhoneProblem.Rejected => PlayerCause.Message,
                PhoneProblem.SignIn or PhoneProblem.WaitingForLocalNetwork => PlayerCause.Action,
                _ => PlayerCause.Title,
            });
            return;
        }

        current = this._server.Current;
        track = current?.NowPlaying;
        commands = current?.Player.Commands;
        this._cover.Key = track?.ImageKey;
        this._layout.Show(track?.Line3, track?.Line1, track?.Line2);
        this._previous.IsEnabled = commands?.Contains(TransportCommand.Previous) == true;
        this._next.IsEnabled = commands?.Contains(TransportCommand.Next) == true;

        repeat = current?.Player.Repeat;
        this._repeat.Icon = repeat == RepeatMode.One ? LuxIcons.RepeatOne : LuxIcons.Repeat;
        this._repeat.Selected = repeat != RepeatMode.Off;
        this._repeat.Name = this._texts[repeat switch
        {
            RepeatMode.All => "car.repeatAll",
            RepeatMode.One => "car.repeatOne",
            _ => "car.repeatOff",
        }];
        this._shuffle.Selected = current?.Player.Shuffle == true;
        this._shuffle.Name = this._texts[current?.Player.Shuffle == true ? "car.shuffleOn" : "car.shuffleOff"];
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
        PlayerSnapshot? current = this._server.Current;
        NowPlaying? track = current?.NowPlaying;
        List<TransportCommand>? commands = current?.Player.Commands;
        double at = 0;
        double length = 0;

        if (this._serverless)
            return;

        if (track is not null)
        {
            at = this._status.TrackPosition;
            length = track.Duration ?? 0;
            if (length > 0)
                at = Math.Min(at, length);
        }
        this._signal.Elapsed = track is null ? null : Formats.TrackTimeLabel(at);
        this._signal.Duration = length > 0 ? Formats.TrackTimeLabel(length) : null;
        this._wings?.Show(new WingsTrack(
            this._status.Playback,
            this._status.Reconnecting,
            commands?.Contains(current?.Player.State == PlayState.Playing ? TransportCommand.Pause : TransportCommand.Play) == true,
            at,
            length,
            commands?.Contains(TransportCommand.Seek) == true,
            this._status.Envelope));
    }

    /// <summary>
    /// Opens the action sheet of the track: Go to album, Go to artist, Start radio where the track offers it, and Auto
    /// radio where the music server offers it; without a track its head is the player
    /// </summary>
    private void ShowMenu()
    {
        List<RowAction> actions = new List<RowAction>();
        PlayerSnapshot? current = this._server.Current;
        NowPlaying? track = current?.NowPlaying;
        RadioState? radio = current?.Player.Radio;

        if (track is not null)
        {
            actions.AddRange(MusicActions.Of(track).Select(action => action switch
            {
                MusicAction.GoToAlbum => new RowAction(this._texts["music.goToAlbum"], () => this._navigator.GoToAlbumAsync(track), Icon: MusicIcons.Of(action)),
                MusicAction.GoToArtist => new RowAction(this._texts["music.goToArtist"], () => this._navigator.GoToArtistAsync(track), Icon: MusicIcons.Of(action), Detail: track.Line2),
                _ => this._commands.ItemRow(action, track.Ref!),
            }));
        }
        if (radio == RadioState.On || radio == RadioState.Off)
        {
            bool on = radio == RadioState.On;
            actions.Add(new RowAction(
                this._texts["player.radio"], () => this.SendAsync(new PlayerCommand.SetRadio(!on)), on));
        }
        ActionSheet.Show(this._images, track is null
            ? new ActionHead(current?.Player.Name ?? string.Empty, null, null, LuxIcons.Players)
            : new ActionHead(track.Line1, track.Line2, track.ImageKey, LuxIcons.TrackPlaceholder), actions);
    }

    /// <summary>
    /// Sends a command to the player of the phone; a failure comes as a Snackbar
    /// </summary>
    /// <param name="command">The command</param>
    private void Send(PlayerCommand command)
    {
        _ = this.SendAsync(command);
    }

    /// <summary>
    /// Sends a command to the player of the phone; a failure comes as a Snackbar
    /// </summary>
    /// <param name="command">The command</param>
    /// <returns>A task that completes once the music server answered</returns>
    private Task SendAsync(PlayerCommand command)
    {
        return this._commands.RunAsync("player.commandFailed", () => this._server.SendAsync(command));
    }

    #endregion
}
