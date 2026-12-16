using LuxDroid.Core;
using LuxDroid.Design;
using LuxDroid.Pages.Music;
using LuxDroid.Platform;
using LuxDroid.Server;
using LuxHPA.Api;

namespace LuxDroid.Pages.Player;

/// <summary>
/// What the foot of the frame plays: the track of the player of the phone on the music server, with its title, artist
/// and position, the state of LuxDSP while it is opening again or out of reach, and no track without one, playing or
/// loaded. The position moves on while the app is visible. A tap or a drag up on the track opens the player, a tap on
/// the chip plays or pauses, with the failure of the command as a Snackbar.
/// </summary>
public sealed class FootPlayer
{
    #region Static fields

    /// <summary>
    /// The period of the position moving on
    /// </summary>
    private static readonly TimeSpan s_tick = TimeSpan.FromMilliseconds(500);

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
    /// What the music tabs do on the music server, which runs the commands and shows their failures
    /// </summary>
    private readonly MusicCommands _commands;

    /// <summary>
    /// The frame of the window
    /// </summary>
    private readonly LFrame _frame;

    /// <summary>
    /// The timer that moves the position on while the app is visible
    /// </summary>
    private readonly VisibleTicker _ticker;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the player of the foot
    /// </summary>
    /// <param name="services">The services of the app</param>
    /// <param name="server">LuxDSP as the phone sees it</param>
    /// <param name="status">The state of the phone and of LuxDSP</param>
    /// <param name="visibility">Whether a page of the app is on the screen</param>
    /// <param name="commands">What the music tabs do on the music server</param>
    /// <param name="frame">The frame of the window</param>
    public FootPlayer(IServiceProvider services, PhoneServer server, PhoneStatus status, AppVisibility visibility, MusicCommands commands, LFrame frame)
    {
        this._services = services;
        this._server = server;
        this._status = status;
        this._commands = commands;
        this._frame = frame;
        this._ticker = new VisibleTicker(Application.Current!.Dispatcher, visibility, s_tick, this.Show);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Follows the player of the phone in the foot
    /// </summary>
    public void Start()
    {
        this._server.Changed += this.Show;
        this._frame.FootOpened += this.Open;
        this._frame.FootToggled += this.Toggle;
        this._ticker.Start();
        this.Show();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the track, its state and its position in the foot
    /// </summary>
    private void Show()
    {
        Followed? current = this._server.Current;
        CurrentTrack? track = current?.NowPlaying;
        double length = track?.Duration ?? 0;
        FootState state;

        if (this._status.Problem == PhoneProblem.Unreachable)
            state = FootState.Unreachable;
        else if (current is null || track is null)
            state = FootState.NoTrack;
        else
            state = current.Player.State switch
            {
                PlayState.Playing => FootState.Playing,
                PlayState.Loading => FootState.Loading,
                _ => FootState.Paused,
            };

        this._frame.Foot = new FootTrack(
            state,
            track?.Line1,
            track?.Line2,
            length > 0 ? Math.Min(this._status.TrackPosition / length, 1) : 0,
            this._status.Reconnecting);
    }

    /// <summary>
    /// Opens the player at full screen
    /// </summary>
    private async void Open()
    {
        await Application.Current!.Windows[0].Page!.Navigation.PushModalAsync(new PlayerPage(this._services));
    }

    /// <summary>
    /// Plays or pauses the track
    /// </summary>
    private void Toggle()
    {
        _ = this._commands.RunAsync("player.commandFailed", () => this._server.SendAsync(
            this._server.Current?.Player.State == PlayState.Playing ? new PlayerCommand.Pause() : new PlayerCommand.Play()));
    }

    #endregion
}
