// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Graphics;
using Android.Media;
using Android.Media.Session;
using Android.OS;
using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxDroid.Server;
using LuxHPA.Api;
using MediaPlaybackState = Android.Media.Session.PlaybackState;
using PlayState = LuxHPA.Api.PlayState;
using LuxDroid.Design;
using LuxHPA.Design.Icons;

namespace LuxDroid.Platform;

/// <summary>
/// What the media session shows Android Auto while the player of the phone is not followed in the control of LuxDSP,
/// and the problem that takes the place of the player followed
/// </summary>
/// <param name="Problem">Why the car cannot play, as the Home of the app words it; null while nothing stops it, the
/// player only off</param>
/// <param name="OpenApp">The problem is solved in the app, which the car offers to open once it is parked</param>
/// <param name="Starting">The player is on its way, which the car waits for</param>
internal sealed record CarStatus(string? Problem, bool OpenApp, bool Starting);

/// <summary>
/// Publishes the player of the playback service to its media session, again only when what the session shows
/// changed. While Android Auto is connected the session is never shown playing without a player that plays: it shows
/// the player off, which a command of the car turns on, or why the car cannot play, also in place of a player followed.
/// Main thread.
/// </summary>
internal sealed class SessionPublisher
{
    #region Constants

    /// <summary>
    /// The custom action that turns shuffle on, shown while it is off. Every state has its own action, so the car
    /// draws the icon of the state again
    /// </summary>
    internal const string ACTION_SHUFFLE_OFF = "io.github.luxhpa.luxdroid.SHUFFLE_OFF";

    /// <summary>
    /// The custom action that turns shuffle off, shown while it is on
    /// </summary>
    internal const string ACTION_SHUFFLE_ON = "io.github.luxhpa.luxdroid.SHUFFLE_ON";

    /// <summary>
    /// The custom action that moves to the next repeat mode, shown while repeat is off. Every mode has its own action,
    /// so the car draws the icon of the mode again
    /// </summary>
    internal const string ACTION_REPEAT_OFF = "io.github.luxhpa.luxdroid.REPEAT_OFF";

    /// <summary>
    /// The custom action that moves to the next repeat mode, shown while the whole queue repeats
    /// </summary>
    internal const string ACTION_REPEAT_ALL = "io.github.luxhpa.luxdroid.REPEAT_ALL";

    /// <summary>
    /// The custom action that moves to the next repeat mode, shown while the track repeats
    /// </summary>
    internal const string ACTION_REPEAT_ONE = "io.github.luxhpa.luxdroid.REPEAT_ONE";

    /// <summary>
    /// The custom action that adds the current track to the favorites, or removes it
    /// </summary>
    internal const string ACTION_FAVORITE = "io.github.luxhpa.luxdroid.FAVORITE";

    #endregion

    #region Class fields

    /// <summary>
    /// The context of the service, which names the player while none is followed
    /// </summary>
    private readonly Context _context;

    /// <summary>
    /// The media session
    /// </summary>
    private readonly MediaSession _session;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The library of the car, which gives the addresses of the covers
    /// </summary>
    private readonly CarLibrary _library;

    /// <summary>
    /// Something was published since the last <see cref="Reset"/>
    /// </summary>
    private bool _published;

    /// <summary>
    /// The state in the control of LuxDSP last published
    /// </summary>
    private Followed? _publishedSnapshot;

    /// <summary>
    /// The cover last published
    /// </summary>
    private Bitmap? _publishedCover;

    /// <summary>
    /// The metadata last published
    /// </summary>
    private SessionMetadata? _metadata;

    /// <summary>
    /// What the session last showed the car; null while no car was connected
    /// </summary>
    private CarStatus? _publishedCar;

    #endregion

    #region Constructor

    /// <summary>
    /// Publishes to <paramref name="session"/>
    /// </summary>
    /// <param name="context">The context of the service</param>
    /// <param name="session">The media session</param>
    /// <param name="texts">The texts of the app</param>
    /// <param name="library">The library of the car, which gives the addresses of the covers</param>
    public SessionPublisher(Context context, MediaSession session, IStringLocalizer<AppTexts> texts, CarLibrary library)
    {
        this._context = context;
        this._session = session;
        this._texts = texts;
        this._library = library;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Publishes <paramref name="attached"/>, and its state in the control of LuxDSP, to the session, when they changed
    /// since the last time: the metadata only when what it shows changed, the state of the session at every new state
    /// of the player
    /// </summary>
    /// <param name="attached">The player of the session; null for none</param>
    /// <param name="feed">The player of the phone in the control of LuxDSP, while followed</param>
    /// <param name="car">What the session shows Android Auto while it is connected; null without the car. Its problem
    /// takes the place of the player followed</param>
    /// <returns>Whether anything was published</returns>
    public bool Publish(RunningPlayer? attached, NowPlayingFeed? feed, CarStatus? car)
    {
        Followed? snapshot = attached is null || car?.Problem is not null ? null : feed?.Snapshot;
        Bitmap? cover = snapshot is null ? null : feed!.Cover;
        MediaPlaybackState.Builder state;
        SessionMetadata metadata;

        if (this._published && ReferenceEquals(snapshot, this._publishedSnapshot) && ReferenceEquals(cover, this._publishedCover) && car == this._publishedCar)
            return false;
        this._published = true;
        this._publishedSnapshot = snapshot;
        this._publishedCover = cover;
        this._publishedCar = car;

        if (snapshot is not null)
        {
            CurrentTrack? track = snapshot.NowPlaying;
            string? art = track?.ImageKey is null ? null : CarArt.Address(track.ImageKey, this._library.ArtPixels).ToString();

            metadata = new SessionMetadata(true, track?.Line1 ?? attached!.Name, track?.Line2, track?.Line3, track?.Duration, cover, art);
            this.Playing = snapshot.Player.State == PlayState.Playing || snapshot.Player.State == PlayState.Loading;
            state = this.FollowedState(snapshot, feed!, car is not null);
        }
        else if (car is not null)
        {
            metadata = new SessionMetadata(false, attached?.Name ?? this._context.GetString(Resource.String.luxdroid_playback_title), null, null, null, null, null);
            this.Playing = false;
            state = this.CarState(car);
        }
        else
        {
            metadata = new SessionMetadata(false, attached?.Name ?? this._context.GetString(Resource.String.luxdroid_playback_title), null, null, null, null, null);
            // Android gives the volume keys to the session only while it plays
            this.Playing = true;
            state = new MediaPlaybackState.Builder();
            state.SetState(PlaybackStateCode.Playing, MediaPlaybackState.PlaybackPositionUnknown, 0f, SystemClock.ElapsedRealtime())!.SetActions(0);
        }
        this.PublishMetadata(metadata);
        this._session.SetPlaybackState(state.Build());
        return true;
    }

    /// <summary>
    /// The session goes to another player: the next <see cref="Publish"/> publishes everything again
    /// </summary>
    public void Reset()
    {
        this._published = false;
        this._metadata = null;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The state of the session for the player of <paramref name="snapshot"/>, with the buttons it takes now
    /// </summary>
    /// <param name="snapshot">The player followed</param>
    /// <param name="feed">The feed of the player followed</param>
    /// <param name="car">Android Auto is connected, which also takes stop, seek, the queue, items, searches, shuffle,
    /// repeat and favorite</param>
    /// <returns>The state of the session</returns>
    private MediaPlaybackState.Builder FollowedState(Followed snapshot, NowPlayingFeed feed, bool car)
    {
        MediaPlaybackState.Builder state = new MediaPlaybackState.Builder();
        CurrentTrack? track = snapshot.NowPlaying;
        List<TransportCommand> takes = snapshot.Player.Commands;
        long actions = 0;
        PlaybackStateCode code = snapshot.Player.State switch
        {
            PlayState.Playing => PlaybackStateCode.Playing,
            PlayState.Paused => PlaybackStateCode.Paused,
            PlayState.Loading => PlaybackStateCode.Buffering,
            _ => PlaybackStateCode.Stopped,
        };
        float speed = snapshot.Player.State == PlayState.Playing ? 1f : 0f;

        if (takes.Contains(TransportCommand.Play))
            actions |= MediaPlaybackState.ActionPlay;
        if (takes.Contains(TransportCommand.Pause))
            actions |= MediaPlaybackState.ActionPause;
        if (takes.Contains(this.Playing ? TransportCommand.Pause : TransportCommand.Play))
            actions |= MediaPlaybackState.ActionPlayPause;
        if (takes.Contains(TransportCommand.Next))
            actions |= MediaPlaybackState.ActionSkipToNext;
        if (takes.Contains(TransportCommand.Previous))
            actions |= MediaPlaybackState.ActionSkipToPrevious;
        if (!car)
        {
            state.SetState(code, (long)((track?.Position ?? 0) * 1000), speed, feed.ReceivedAt)!.SetActions(actions);
            return state;
        }
        if (takes.Contains(TransportCommand.Pause))
            actions |= MediaPlaybackState.ActionStop;
        if (takes.Contains(TransportCommand.Seek) && track?.Duration is not null)
            actions |= MediaPlaybackState.ActionSeekTo;
        if (snapshot.Queue.Count > 0)
            actions |= MediaPlaybackState.ActionSkipToQueueItem;
        actions |= MediaPlaybackState.ActionPlayFromMediaId | MediaPlaybackState.ActionPlayFromSearch;
        state.SetState(code, (long)((track?.Position ?? 0) * 1000), speed, feed.ReceivedAt)!.SetActions(actions);
        if (snapshot.Queue.CurrentIndex.HasValue)
            state.SetActiveQueueItemId(snapshot.Queue.CurrentIndex.Value);
        // The car draws the icons in one color: the icons of the off states carry their own transparency
        state.AddCustomAction(snapshot.Player.Shuffle
            ? new MediaPlaybackState.CustomAction.Builder(ACTION_SHUFFLE_ON, this._texts["car.shuffleOn"], Icons.Drawable(LuxIcons.Shuffle)).Build()
            : new MediaPlaybackState.CustomAction.Builder(ACTION_SHUFFLE_OFF, this._texts["car.shuffleOff"], Icons.Drawable(LuxIcons.Shuffle, off: true)).Build());
        state.AddCustomAction(snapshot.Player.Repeat switch
        {
            RepeatMode.One => new MediaPlaybackState.CustomAction.Builder(ACTION_REPEAT_ONE, this._texts["car.repeatOne"], Icons.Drawable(LuxIcons.RepeatOne)).Build(),
            RepeatMode.All => new MediaPlaybackState.CustomAction.Builder(ACTION_REPEAT_ALL, this._texts["car.repeatAll"], Icons.Drawable(LuxIcons.Repeat)).Build(),
            _ => new MediaPlaybackState.CustomAction.Builder(ACTION_REPEAT_OFF, this._texts["car.repeatOff"], Icons.Drawable(LuxIcons.Repeat, off: true)).Build(),
        });
        // The favorite, as the player of the app offers it: with the control of the music server, for a track that can be one
        if (snapshot.NowPlaying?.Favorite is not null && feed.Favorites)
        {
            state.AddCustomAction(new MediaPlaybackState.CustomAction.Builder(
                ACTION_FAVORITE, this._texts["car.favorite"], Icons.Drawable(snapshot.NowPlaying.Favorite.Value ? LuxIcons.FavoriteSelected : LuxIcons.Favorite)).Build());
        }
        return state;
    }

    /// <summary>
    /// The state of the session for Android Auto without a player followed: why the car cannot play, with the opening
    /// of the app for a problem solved there, the player on its way, or the player off, which play, an item or a search turn on
    /// </summary>
    /// <param name="car">What the session shows the car</param>
    /// <returns>The state of the session</returns>
    private MediaPlaybackState.Builder CarState(CarStatus car)
    {
        MediaPlaybackState.Builder state = new MediaPlaybackState.Builder();
        long actions = MediaPlaybackState.ActionPlay | MediaPlaybackState.ActionPlayFromMediaId | MediaPlaybackState.ActionPlayFromSearch;

        if (car.Starting)
        {
            state.SetState(PlaybackStateCode.Connecting, MediaPlaybackState.PlaybackPositionUnknown, 0f, SystemClock.ElapsedRealtime())!.SetActions(actions);
            return state;
        }
        if (car.Problem is null)
        {
            state.SetState(PlaybackStateCode.Stopped, MediaPlaybackState.PlaybackPositionUnknown, 0f, SystemClock.ElapsedRealtime())!.SetActions(actions);
            return state;
        }
        state.SetState(PlaybackStateCode.Error, MediaPlaybackState.PlaybackPositionUnknown, 0f, SystemClock.ElapsedRealtime())!.SetActions(actions)!
            .SetErrorMessage(car.Problem);
        if (car.OpenApp)
        {
            Intent? launch = this._context.PackageManager!.GetLaunchIntentForPackage(this._context.PackageName!);
            Bundle extras = new Bundle();

            extras.PutString(AndroidX.Media.Utils.MediaConstants.PlaybackStateExtrasKeyErrorResolutionActionLabel, this._texts["car.openApp"]);
            if (launch is not null)
                extras.PutParcelable(AndroidX.Media.Utils.MediaConstants.PlaybackStateExtrasKeyErrorResolutionActionIntent,
                    Android.App.PendingIntent.GetActivity(this._context, 0, launch, Android.App.PendingIntentFlags.Immutable));
            state.SetExtras(extras);
        }
        return state;
    }

    /// <summary>
    /// Publishes <paramref name="metadata"/> to the session when it changed
    /// </summary>
    /// <param name="metadata">What the session shows</param>
    private void PublishMetadata(SessionMetadata metadata)
    {
        if (metadata != this._metadata)
        {
            MediaMetadata.Builder builder = new MediaMetadata.Builder().PutString(MediaMetadata.MetadataKeyTitle, metadata.Title)!;
            if (metadata.Track)
            {
                builder.PutString(MediaMetadata.MetadataKeyArtist, metadata.Artist)!.PutString(MediaMetadata.MetadataKeyAlbum, metadata.Album);
                if (metadata.Duration.HasValue)
                    builder.PutLong(MediaMetadata.MetadataKeyDuration, (long)(metadata.Duration.Value * 1000));
                if (metadata.Cover is not null)
                    builder.PutBitmap(MediaMetadata.MetadataKeyAlbumArt, metadata.Cover);
                if (metadata.ArtUri is not null)
                    builder.PutString(MediaMetadata.MetadataKeyAlbumArtUri, metadata.ArtUri);
            }
            this._session.SetMetadata(builder.Build());
            this._metadata = metadata;
        }
    }

    #endregion

    #region Properties

    /// <summary>
    /// The session shows the player playing: Android gives the volume keys to the session only then
    /// </summary>
    public bool Playing { get; private set; }

    #endregion

    #region Nested types

    /// <summary>
    /// What the metadata of the session shows
    /// </summary>
    /// <param name="Track">The player is followed in the control of LuxDSP: the metadata carries its track</param>
    /// <param name="Title">The title of the track, or the name of the player</param>
    /// <param name="Artist">The artist of the track</param>
    /// <param name="Album">The album of the track</param>
    /// <param name="Duration">The duration of the track in seconds</param>
    /// <param name="Cover">The cover of the track</param>
    /// <param name="ArtUri">The address of the cover for Android Auto</param>
    private readonly record struct SessionMetadata(bool Track, string Title, string? Artist, string? Album, double? Duration, Bitmap? Cover, string? ArtUri);

    #endregion
}
