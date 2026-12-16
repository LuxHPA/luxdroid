using Microsoft.Maui.Platform;
using LuxDroid.Pages.Music;
using LuxDroid.Platform;
using LuxDroid.Server;
using LuxHPA.Api;
using LuxDroid.Design;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Pages.Player;

/// <summary>
/// The bar of the track at the bottom of the pages of the music tabs: the cover, title and artist, play and pause, a
/// thin line of the position on top and a yellow dot while the hub is opening again. A tap or a swipe up opens the
/// player. The bar shows only with a track, playing or loaded, and steps aside while the keyboard is on the screen. It
/// follows the state while it is on screen, and moves the position on while the app is visible.
/// </summary>
public sealed class TrackBar : NativeView
{
    #region Constants

    /// <summary>
    /// The steps of the line of the position
    /// </summary>
    private const int PROGRESS_STEPS = 1000;

    #endregion

    #region Class fields

    /// <summary>
    /// The services of the app, for the player it opens
    /// </summary>
    private readonly IServiceProvider _services;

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
    /// What the music tabs do on the music server, which runs the commands and shows their failures
    /// </summary>
    private readonly MusicCommands _commands;

    /// <summary>
    /// The images of the music server
    /// </summary>
    private readonly MusicServerImages _images;

    /// <summary>
    /// The timer that moves the position on while the bar is on screen and the app is visible
    /// </summary>
    private VisibleTicker? _ticker;

    /// <summary>
    /// The cover of Android, once built
    /// </summary>
    private CoverView? _cover;

    /// <summary>
    /// The title of Android, once built
    /// </summary>
    private Android.Widget.TextView? _title;

    /// <summary>
    /// The artist of Android, once built
    /// </summary>
    private Android.Widget.TextView? _artist;

    /// <summary>
    /// The dot shown while the hub is opening again, once built
    /// </summary>
    private Android.Views.View? _reconnecting;

    /// <summary>
    /// Play and pause, once built
    /// </summary>
    private Android.Widget.ImageButton? _playPause;

    /// <summary>
    /// The wheel in place of play while the track loads, once built
    /// </summary>
    private Android.Widget.ProgressBar? _loading;

    /// <summary>
    /// The line of the position, once built
    /// </summary>
    private Android.Widget.ProgressBar? _progress;

    /// <summary>
    /// The keyboard is on the screen: the bar leaves its room to the page
    /// </summary>
    private bool _typing;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the bar
    /// </summary>
    /// <param name="services">The services of the app</param>
    public TrackBar(IServiceProvider services)
    {
        this._services = services;
        this._server = services.GetRequiredService<PhoneServer>();
        this._status = services.GetRequiredService<PhoneStatus>();
        this._visibility = services.GetRequiredService<AppVisibility>();
        this._commands = services.GetRequiredService<MusicCommands>();
        this._images = services.GetRequiredService<MusicServerImages>();
        this.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(this.Open) });
        this.GestureRecognizers.Add(new SwipeGestureRecognizer { Direction = SwipeDirection.Up, Command = new Command(this.Open) });
        // The bar follows the changes while it is on the screen
        this.Loaded += (_, _) =>
        {
            this._server.Changed += this.Update;
            this._ticker = new VisibleTicker(this.Dispatcher, this._visibility, TimeSpan.FromMilliseconds(500), this.ShowProgress);
            this._ticker.Start();
            this.Update();
        };
        this.Unloaded += (_, _) =>
        {
            this._server.Changed -= this.Update;
            this._ticker?.Stop();
        };
        // Without a track the bar does not show from the first frame
        this.Update();
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Android.Content.Context android = context.Context!;
        Android.Widget.FrameLayout bar = new Android.Widget.FrameLayout(android);
        WideLayout row = new WideLayout(android);
        Android.Widget.LinearLayout texts = new Android.Widget.LinearLayout(android) { Orientation = Android.Widget.Orientation.Vertical };
        Android.Widget.FrameLayout play = new Android.Widget.FrameLayout(android);
        Android.Graphics.Drawables.GradientDrawable dot = new Android.Graphics.Drawables.GradientDrawable();

        bar.SetBackgroundColor(Natives.Native(Palette.Surface1));
        row.SetPadding(android.Px(12), android.Px(8), android.Px(4), android.Px(8));
        this._cover = new CoverView(android, this._images, MusicServerImages.ROW_SIDE, 6);
        row.AddView(this._cover, new Android.Widget.LinearLayout.LayoutParams(android.Px(44), android.Px(44)) { MarginEnd = android.Px(12) });

        this._title = android.Text(LuxType.BodyStrong);
        this._title.SetTextColor(Natives.Native(Palette.Text1));
        this._artist = android.Text(LuxType.Secondary);
        this._artist.SetTextColor(Natives.Native(Palette.Text2));
        texts.AddView(this._title);
        texts.AddView(this._artist);
        row.AddView(texts, new Android.Widget.LinearLayout.LayoutParams(0, Android.Views.ViewGroup.LayoutParams.WrapContent, 1) { MarginEnd = android.Px(12) });

        dot.SetShape(Android.Graphics.Drawables.ShapeType.Oval);
        dot.SetColor(Natives.Native(Palette.Warning));
        this._reconnecting = new Android.Views.View(android) { Background = dot };
        row.AddView(this._reconnecting, new Android.Widget.LinearLayout.LayoutParams(android.Px(8), android.Px(8)) { MarginEnd = android.Px(12) });

        this._playPause = android.IconButton(LuxIcons.Play, () => _ = this._commands.RunAsync("player.commandFailed", () => this._server.SendAsync(
            this._server.Current?.Player.State == PlayState.Playing ? new PlayerCommand.Pause() : new PlayerCommand.Play())));
        play.AddView(this._playPause, new Android.Widget.FrameLayout.LayoutParams(android.Px(48), android.Px(48)));
        this._loading = new Android.Widget.ProgressBar(android) { Indeterminate = true };
        this._loading.IndeterminateTintList = Android.Content.Res.ColorStateList.ValueOf(Natives.Native(Palette.Accent));
        play.AddView(this._loading, new Android.Widget.FrameLayout.LayoutParams(android.Px(28), android.Px(28), Android.Views.GravityFlags.Center));
        row.AddView(play, new Android.Widget.LinearLayout.LayoutParams(android.Px(48), android.Px(48)));
        bar.AddView(row);

        this._progress = new Android.Widget.ProgressBar(android, null, Android.Resource.Attribute.ProgressBarStyleHorizontal) { Max = PROGRESS_STEPS };
        this._progress.ProgressTintList = Android.Content.Res.ColorStateList.ValueOf(Natives.Native(Palette.Accent));
        bar.AddView(this._progress, new Android.Widget.FrameLayout.LayoutParams(Android.Views.ViewGroup.LayoutParams.MatchParent, android.Px(2), Android.Views.GravityFlags.Top));

        // The bar shows the track from its first frame
        this.Update();
        return bar;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Opens the player at full screen
    /// </summary>
    private async void Open()
    {
        await this.Navigation.PushModalAsync(new PlayerPage(this._services));
    }

    /// <summary>
    /// Shows the track and its position, or hides the bar without a track
    /// </summary>
    private void Update()
    {
        Followed? current = this._server.Current;
        CurrentTrack? track = current?.NowPlaying;
        PlayState state = current is null || track is null ? PlayState.Stopped : current.Player.State;

        this.IsVisible = track is not null && !this._typing;
        if (this._playPause is null)
            return;

        this._reconnecting!.Visibility = this._status.Reconnecting ? Android.Views.ViewStates.Visible : Android.Views.ViewStates.Gone;
        this._cover!.Show(track?.ImageKey, LuxIcons.TrackPlaceholder);
        this._title!.Text = track?.Line1;
        this._artist!.Text = track?.Line2;
        this._playPause.Enabled = track is not null;
        this._playPause.Alpha = track is not null ? 1 : (float)DisabledFade.OPACITY;
        this._playPause.Show(state == PlayState.Playing ? LuxIcons.Pause : LuxIcons.Play, Palette.Text1);
        this._playPause.Visibility = state == PlayState.Loading ? Android.Views.ViewStates.Invisible : Android.Views.ViewStates.Visible;
        this._loading!.Visibility = state == PlayState.Loading ? Android.Views.ViewStates.Visible : Android.Views.ViewStates.Gone;
        this.ShowProgress();
    }

    /// <summary>
    /// Moves the line of the position on from the one of the last state, while the track plays
    /// </summary>
    private void ShowProgress()
    {
        double length = this._server.Current?.NowPlaying?.Duration ?? 0;

        this._progress?.SetProgress(length > 0 ? (int)(Math.Min(this._status.TrackPosition / length, 1) * PROGRESS_STEPS) : 0, false);
    }

    #endregion

    #region Properties

    /// <summary>
    /// Whether the keyboard is on the screen: the bar steps aside while it is
    /// </summary>
    public bool Typing
    {
        set
        {
            this._typing = value;
            this.Update();
        }
    }

    #endregion
}
