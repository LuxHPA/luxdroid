// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Graphics;
using Microsoft.Extensions.Logging;
using LuxDroid.Pages.Player;
using LuxDroid.Server;
using LuxHPA.Api;
using LuxDroid.Design;

namespace LuxDroid.Platform;

/// <summary>
/// The player of the music server that is the phone, for the media session and the notification: its state as
/// <see cref="PhoneServer"/> follows it, the cover of its track, asked once per track, and its commands. The members
/// run on the main thread, where <c>changed</c> is called.
/// </summary>
internal sealed class NowPlayingFeed : IDisposable
{
    #region Class fields

    /// <summary>
    /// LuxDSP as the phone sees it, which follows the player of the phone
    /// </summary>
    private readonly PhoneServer _server;

    /// <summary>
    /// The HTTP API of LuxDSP, which gives the covers
    /// </summary>
    private readonly LuxDspClient _client;

    /// <summary>
    /// Called on the main thread when <see cref="Snapshot"/> or <see cref="Cover"/> may have changed
    /// </summary>
    private readonly Action _changed;

    /// <summary>
    /// The log
    /// </summary>
    private readonly ILogger<NowPlayingFeed> _logger;

    /// <summary>
    /// The side in pixels asked for a cover, the one of the player
    /// </summary>
    private readonly int _coverPixels = Android.App.Application.Context.Px(PlayerLayout.CoverSide);

    /// <summary>
    /// Cancelled by <see cref="Dispose"/>: the loadings and the commands on their way end without a trace
    /// </summary>
    private readonly CancellationTokenSource _closing = new CancellationTokenSource();

    /// <summary>
    /// The key of the cover asked for last
    /// </summary>
    private string? _coverKey;

    /// <summary>
    /// The track of the last snapshot, as its reference or else its title
    /// </summary>
    private string? _track;

    /// <summary>
    /// The cover of <see cref="_coverKey"/>, once it came
    /// </summary>
    private Bitmap? _cover;

    #endregion

    #region Constructor

    /// <summary>
    /// Follows the player of the phone
    /// </summary>
    /// <param name="services">The services of the app</param>
    /// <param name="changed">Called on the main thread when <see cref="Snapshot"/> or <see cref="Cover"/> may have
    /// changed</param>
    public NowPlayingFeed(IServiceProvider services, Action changed)
    {
        this._server = services.GetRequiredService<PhoneServer>();
        this._client = services.GetRequiredService<LuxDspClient>();
        this._logger = services.GetRequiredService<ILogger<NowPlayingFeed>>();
        this._changed = changed;
        this._server.NowPlayingChanged += this.OnChanged;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Sends <paramref name="command"/> to the player of the phone; a failure goes to the log
    /// </summary>
    /// <param name="command">The command</param>
    /// <returns>A task that tells whether LuxDSP took the command</returns>
    public async Task<bool> SendAsync(PlayerCommand command)
    {
        try
        {
            await Task.Run(() => this._server.SendAsync(command));
            return true;
        }
        catch (Exception error)
        {
            if (this._closing.IsCancellationRequested)
                throw;
            this._logger.LogWarning(error, "command {Command} not sent to the player of the phone", command.GetType().Name);
            return false;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        this._server.NowPlayingChanged -= this.OnChanged;
        this._closing.Cancel();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Logs a new track and asks for its cover, then tells the change
    /// </summary>
    private void OnChanged()
    {
        NowPlaying? playing = this.Snapshot?.NowPlaying;
        string? key = playing?.ImageKey;
        string? track = playing?.Ref ?? playing?.Line1;

        if (track is not null && track != this._track)
            this._logger.LogInformation("track: {Title} {Artist}", playing!.Line1, playing.Line2);
        this._track = track;

        if (key is not null && key != this._coverKey)
        {
            this._coverKey = key;
            this._cover = null;
            _ = Task.Run(() =>
            {
                Bitmap? loaded = null;
                try
                {
                    loaded = this._client.DecodeImage(key, this._coverPixels);
                }
                catch (Exception error)
                {
                    if (error is not IOException && error is not Java.IO.IOException)
                        throw;
                    this._logger.LogDebug("cover {Key} not loaded: {Error}", key, error.Message);
                }
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (this._closing.IsCancellationRequested || this._coverKey != key || loaded is null)
                        return;
                    this._cover = loaded;
                    this._changed();
                });
            });
        }
        this._changed();
    }

    #endregion

    #region Properties

    /// <summary>
    /// The state of the player of the phone; null while the music server does not list it
    /// </summary>
    public PlayerSnapshot? Snapshot => this._server.NowPlaying;

    /// <summary>
    /// <c>SystemClock.ElapsedRealtime</c> when <see cref="Snapshot"/> arrived, the time of its position
    /// </summary>
    public long ReceivedAt => this._server.ReceivedAt;

    /// <summary>
    /// The control of the music server is read, which takes the favorites of the current track
    /// </summary>
    public bool Favorites => this._server.Info is not null;

    /// <summary>
    /// The cover of the track of <see cref="Snapshot"/>, once loaded
    /// </summary>
    public Bitmap? Cover
    {
        get
        {
            string? key = this.Snapshot?.NowPlaying?.ImageKey;
            return key is not null && key == this._coverKey ? this._cover : null;
        }
    }

    #endregion
}
