// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Media.Session;
using LuxDroid.Server;
using LuxHPA.Api;
using System.Numerics;
using PlayState = LuxHPA.Api.PlayState;
using LuxDroid.Design;
using LuxHPA.Design.Icons;

namespace LuxDroid.Platform;

/// <summary>
/// The notification of the playback service, in the media style of its session: the track the player plays, with
/// its cover and the commands the player takes now, or the player and its output. It is published again only when
/// what it shows changed. Main thread.
/// </summary>
internal sealed class PlaybackNotification
{
    #region Constants

    /// <summary>
    /// The notification channel of the playback service
    /// </summary>
    internal const string CHANNEL_ID = "luxdroid_playback";

    /// <summary>
    /// The id of the notification of the playback service
    /// </summary>
    internal const int NOTIFICATION_ID = 1;

    /// <summary>
    /// The action of the play button of the notification, which starts the service
    /// </summary>
    internal const string ACTION_PLAY = "io.github.luxhpa.luxdroid.PLAY";

    /// <summary>
    /// The action of the pause button of the notification, which starts the service
    /// </summary>
    internal const string ACTION_PAUSE = "io.github.luxhpa.luxdroid.PAUSE";

    /// <summary>
    /// The action of the next button of the notification, which starts the service
    /// </summary>
    internal const string ACTION_NEXT = "io.github.luxhpa.luxdroid.NEXT";

    /// <summary>
    /// The action of the previous button of the notification, which starts the service
    /// </summary>
    internal const string ACTION_PREVIOUS = "io.github.luxhpa.luxdroid.PREVIOUS";

    #endregion

    #region Class fields

    /// <summary>
    /// The context of the service
    /// </summary>
    private readonly Context _context;

    /// <summary>
    /// The media session whose style the notification takes
    /// </summary>
    private readonly MediaSession _session;

    /// <summary>
    /// The notification manager
    /// </summary>
    private readonly NotificationManager _notifications;

    /// <summary>
    /// The button of the previous track
    /// </summary>
    private readonly Notification.Action _previousButton;

    /// <summary>
    /// The button of pause
    /// </summary>
    private readonly Notification.Action _pauseButton;

    /// <summary>
    /// The button of play
    /// </summary>
    private readonly Notification.Action _playButton;

    /// <summary>
    /// The button of the next track
    /// </summary>
    private readonly Notification.Action _nextButton;

    /// <summary>
    /// What the notification last published shows
    /// </summary>
    private NotificationContent? _shown;

    #endregion

    #region Constructor

    /// <summary>
    /// Prepares the buttons of the notification of <paramref name="session"/>
    /// </summary>
    /// <param name="context">The context of the service</param>
    /// <param name="session">The media session</param>
    /// <param name="notifications">The notification manager</param>
    public PlaybackNotification(Context context, MediaSession session, NotificationManager notifications)
    {
        this._context = context;
        this._session = session;
        this._notifications = notifications;
        this._previousButton = this.Button(Icons.Drawable(LuxIcons.Previous), Resource.String.luxdroid_playback_previous, ACTION_PREVIOUS);
        this._pauseButton = this.Button(Icons.Drawable(LuxIcons.Pause), Resource.String.luxdroid_playback_pause, ACTION_PAUSE);
        this._playButton = this.Button(Icons.Drawable(LuxIcons.Play), Resource.String.luxdroid_playback_play, ACTION_PLAY);
        this._nextButton = this.Button(Icons.Drawable(LuxIcons.Next), Resource.String.luxdroid_playback_next, ACTION_NEXT);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// The notification of <paramref name="attached"/> the service enters the foreground with, as published
    /// </summary>
    /// <param name="attached">The player of the session; null for none</param>
    /// <param name="feed">The player of the phone in the control of LuxDSP, while followed</param>
    /// <returns>The notification</returns>
    public Notification Foreground(RunningPlayer? attached, NowPlayingFeed? feed)
    {
        NotificationContent content = this.Content(attached, feed);
        Notification notification = this.Build(content);

        this._shown = content;
        return notification;
    }

    /// <summary>
    /// Publishes the notification of <paramref name="attached"/> when what it shows changed
    /// </summary>
    /// <param name="attached">The player of the session; null for none</param>
    /// <param name="feed">The player of the phone in the control of LuxDSP, while followed</param>
    public void Show(RunningPlayer? attached, NowPlayingFeed? feed)
    {
        NotificationContent content = this.Content(attached, feed);
        if (content != this._shown)
        {
            this._notifications.Notify(NOTIFICATION_ID, this.Build(content));
            this._shown = content;
        }
    }

    #endregion

    #region Private methods

    /// <summary>
    /// What the notification shows now: the track the player plays, with the commands the player takes now, or the
    /// player and its output without its state in the control of LuxDSP
    /// </summary>
    /// <param name="attached">The player of the session; null for none</param>
    /// <param name="feed">The player of the phone in the control of LuxDSP, while followed</param>
    /// <returns>The content of the notification</returns>
    private NotificationContent Content(RunningPlayer? attached, NowPlayingFeed? feed)
    {
        Followed? snapshot = attached is null ? null : feed?.Snapshot;
        CurrentTrack? track;
        List<TransportCommand> takes;
        NotificationButtons buttons = NotificationButtons.None;
        string text;

        if (snapshot is null)
        {
            return new NotificationContent(
                attached?.Name ?? this._context.GetString(Resource.String.luxdroid_playback_title),
                attached?.Output ?? this._context.GetString(Resource.String.luxdroid_playback_playing), null, null, NotificationButtons.None);
        }
        track = snapshot.NowPlaying;
        takes = snapshot.Player.Commands;
        if (takes.Contains(TransportCommand.Previous))
            buttons |= NotificationButtons.Previous;
        if (snapshot.Player.State == PlayState.Playing || snapshot.Player.State == PlayState.Loading)
        {
            if (takes.Contains(TransportCommand.Pause))
                buttons |= NotificationButtons.Pause;
        }
        else if (takes.Contains(TransportCommand.Play))
        {
            buttons |= NotificationButtons.Play;
        }
        if (takes.Contains(TransportCommand.Next))
            buttons |= NotificationButtons.Next;
        if (track?.Line2 is not null && track.Line3 is not null)
        {
            text = track.Line2 + " · " + track.Line3;
        }
        else
        {
            text = track?.Line2 ?? track?.Line3 ?? "";
        }
        return new NotificationContent(track?.Line1 ?? attached!.Name, text, attached!.Name, feed!.Cover, buttons);
    }

    /// <summary>
    /// The notification of <paramref name="content"/>, with the media style of the session
    /// </summary>
    /// <param name="content">What the notification shows</param>
    /// <returns>The notification</returns>
    private Notification Build(NotificationContent content)
    {
        Notification.Builder builder = new Notification.Builder(this._context, CHANNEL_ID)
            .SetSmallIcon(Resource.Drawable.ic_luxdsp_glyph)!
            .SetOngoing(true)!
            .SetShowWhen(false)!
            .SetVisibility(NotificationVisibility.Public)!
            .SetContentIntent(this._session.Controller.SessionActivity)!
            .SetContentTitle(content.Title)!
            .SetContentText(content.Text)!;
        Notification.MediaStyle style = new Notification.MediaStyle().SetMediaSession(this._session.SessionToken)!;
        int[] compact;

        if (content.SubText is not null)
        {
            builder.SetSubText(content.SubText)!.SetLargeIcon(content.Cover);
            if ((content.Buttons & NotificationButtons.Previous) != 0)
                builder.AddAction(this._previousButton);
            if ((content.Buttons & NotificationButtons.Pause) != 0)
                builder.AddAction(this._pauseButton);
            if ((content.Buttons & NotificationButtons.Play) != 0)
                builder.AddAction(this._playButton);
            if ((content.Buttons & NotificationButtons.Next) != 0)
                builder.AddAction(this._nextButton);
            compact = new int[BitOperations.PopCount((uint)content.Buttons)];
            for (int index = 0; index < compact.Length; index++)
                compact[index] = index;
            style.SetShowActionsInCompactView(compact);
        }
        return builder.SetStyle(style)!.Build()!;
    }

    /// <summary>
    /// A button of the notification that starts the service with <paramref name="action"/>
    /// </summary>
    /// <param name="icon">The icon</param>
    /// <param name="title">The string of the title</param>
    /// <param name="action">The action of the intent</param>
    /// <returns>The button</returns>
    private Notification.Action Button(int icon, int title, string action)
    {
        PendingIntent intent = PendingIntent.GetService(this._context, 0, new Intent(this._context, typeof(PlaybackService)).SetAction(action), PendingIntentFlags.Immutable)!;
        return new Notification.Action.Builder(Icon.CreateWithResource(this._context, icon), this._context.GetString(title), intent).Build()!;
    }

    #endregion

    #region Nested types

    /// <summary>
    /// What the notification shows
    /// </summary>
    /// <param name="Title">The title of the track, or the name of the player</param>
    /// <param name="Text">The artist and the album of the track, or the output of the player</param>
    /// <param name="SubText">The name of the player while it is followed in the control of LuxDSP; null
    /// otherwise</param>
    /// <param name="Cover">The cover of the track</param>
    /// <param name="Buttons">The commands of the notification</param>
    private readonly record struct NotificationContent(string Title, string Text, string? SubText, Bitmap? Cover, NotificationButtons Buttons);

    /// <summary>
    /// The commands of the notification, in the order it shows them
    /// </summary>
    [Flags]
    private enum NotificationButtons
    {
        /// <summary>
        /// No command
        /// </summary>
        None = 0,

        /// <summary>
        /// The previous track
        /// </summary>
        Previous = 1,

        /// <summary>
        /// Pause
        /// </summary>
        Pause = 2,

        /// <summary>
        /// Play
        /// </summary>
        Play = 4,

        /// <summary>
        /// The next track
        /// </summary>
        Next = 8,
    }

    #endregion
}
