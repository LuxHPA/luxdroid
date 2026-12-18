// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// What the frame of the window shows
/// </summary>
public enum FrameMode
{
    /// <summary>
    /// The stem with the destinations of the app, and the foot
    /// </summary>
    Tabs,

    /// <summary>
    /// The stem without destinations, and the foot without a track: the first run
    /// </summary>
    FirstRun,

    /// <summary>
    /// No frame: a page that draws its own, as the administration of LuxDSP
    /// </summary>
    Hidden,
}

/// <summary>
/// A destination on the stem
/// </summary>
/// <param name="Icon">The icon</param>
/// <param name="Name">The name, for assistive technologies</param>
/// <param name="Go">Shows the destination</param>
public sealed record FrameDestination(LuxIcon Icon, string Name, Action Go);

/// <summary>
/// The way back of the page in front, at the top of the stem
/// </summary>
/// <param name="Name">The name of the button, for assistive technologies</param>
/// <param name="Go">Goes back one page</param>
public sealed record FrameBack(string Name, Func<Task> Go);

/// <summary>
/// The state of what the foot plays
/// </summary>
public enum FootState
{
    /// <summary>
    /// No track, neither playing nor loaded: a thin thread and an empty chip in <c>line</c>
    /// </summary>
    NoTrack,

    /// <summary>
    /// The track plays: the chip lit, with pause, and the light after it
    /// </summary>
    Playing,

    /// <summary>
    /// The track is paused or stopped: the chip outlined, with play, the light off
    /// </summary>
    Paused,

    /// <summary>
    /// The track loads: the chip outlined and empty, until it plays
    /// </summary>
    Loading,

    /// <summary>
    /// LuxDSP cannot be reached: a dashed chip in <c>error</c>, neither the track nor its thread
    /// </summary>
    Unreachable,
}

/// <summary>
/// What the foot shows
/// </summary>
/// <param name="State">The state of the track</param>
/// <param name="Title">The title of the track; null without a track</param>
/// <param name="Artist">The artist of the track; null without one</param>
/// <param name="Progress">How far the track played, from 0 to 1</param>
/// <param name="Reconnecting">The link to LuxDSP is opening again: the chip outlined in <c>warning</c></param>
/// <param name="Envelope">The envelope of the track; null for the plain thread</param>
public sealed record FootTrack(
    FootState State,
    string? Title = null,
    string? Artist = null,
    double Progress = 0,
    bool Reconnecting = false,
    TrackEnvelope? Envelope = null);

/// <summary>
/// The envelope of the current track, as LuxDSP measured it so far: the peaks of each channel along the whole track,
/// one point every <paramref name="Step"/>, 0 where a peak is not known
/// </summary>
/// <param name="Left">The peaks of the left channel</param>
/// <param name="Right">The peaks of the right channel</param>
/// <param name="Step">The length of a point, as a share of the track</param>
public sealed record TrackEnvelope(byte[] Left, byte[] Right, double Step);

/// <summary>
/// The L frame of the window: the stem on the left with the way back and the destinations, bending at the bottom into
/// the foot with what plays. It is one Android view over the pages of the activity, attached once to each activity
/// (a new theme creates the activity again), and it stays still while the pages enter and leave under it. This service
/// keeps what the frame shows, so a new activity shows it as the one before: the mode, the destinations and the one
/// shown, the way back of the page in front and the track of the foot. The pages leave the frame the room it covers:
/// <c>content.left</c> and <c>content.right</c> at the sides, <see cref="Reserved"/> at the bottom.
/// </summary>
public sealed class LFrame
{
    #region Constants

    /// <summary>
    /// The distance of the axis of the foot from the bottom bar of the system
    /// </summary>
    internal const double FOOT_AXIS = 35;

    /// <summary>
    /// The height of the gesture bar of the system the reserved room of the foot (<c>foot.height</c>) includes: a taller
    /// bar raises the foot and its room together
    /// </summary>
    private const double GESTURE_BAR = 24;

    #endregion

    #region Class fields

    /// <summary>
    /// What the frame shows
    /// </summary>
    private FrameMode _mode = FrameMode.Hidden;

    /// <summary>
    /// The destinations on the stem
    /// </summary>
    private IReadOnlyList<FrameDestination> _destinations = [];

    /// <summary>
    /// The index of the destination shown
    /// </summary>
    private int _selected;

    /// <summary>
    /// The way back of the page in front; null for the first page of a destination
    /// </summary>
    private FrameBack? _back;

    /// <summary>
    /// What the foot shows
    /// </summary>
    private FootTrack _foot = new FootTrack(FootState.NoTrack);

    /// <summary>
    /// The player at full screen is open
    /// </summary>
    private bool _playerOpen;

    #endregion

    #region Events

    /// <summary>
    /// Raised when the mode, the destinations, the one shown or the way back change
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Raised when what the foot shows changes
    /// </summary>
    public event Action? FootChanged;

    /// <summary>
    /// Raised by a tap or a drag up on the track of the foot: the player opens
    /// </summary>
    public event Action? FootOpened;

    /// <summary>
    /// Raised by a tap on the chip of the foot: the track plays or pauses
    /// </summary>
    public event Action? FootToggled;

    /// <summary>
    /// Raised when the player at full screen opens or closes
    /// </summary>
    public event Action? PlayerOpenChanged;

    #endregion

    #region Public methods

    /// <summary>
    /// Puts the frame over the pages of <paramref name="activity"/>, once, and keeps it over them when the window
    /// changes its root page, as at the end of the first run
    /// </summary>
    /// <param name="activity">The activity</param>
    public void Attach(Android.App.Activity activity)
    {
        Android.Views.ViewGroup? content = activity.FindViewById<Android.Views.ViewGroup>(Android.Resource.Id.Content);

        if (content is null)
            return;

        content.ChildViewAdded += (_, args) =>
        {
            if (args.Child is not LFrameView)
                this.Cover(content);
        };
        this.Cover(content);
    }

    /// <summary>
    /// The room the foot reserves at the bottom of the window: <c>foot.height</c> above a gesture bar, raised by a
    /// taller bar of the system
    /// </summary>
    /// <param name="edges">The bars of the system over the window</param>
    /// <param name="frame">The measures of the frame of the window</param>
    /// <returns>The room, in dp from the bottom of the window</returns>
    public static double Reserved(WindowCover edges, LuxFrame frame)
    {
        return edges.Bars.Bottom + frame.FootHeight - GESTURE_BAR;
    }

    #endregion

    #region Internal methods

    /// <summary>
    /// The track of the foot was tapped or dragged up
    /// </summary>
    internal void OpenFoot()
    {
        this.FootOpened?.Invoke();
    }

    /// <summary>
    /// The chip of the foot was tapped
    /// </summary>
    internal void ToggleFoot()
    {
        this.FootToggled?.Invoke();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Lays the frame over the pages in <paramref name="content"/>: a new one the first time, otherwise the one there,
    /// brought back over a root page laid over it
    /// </summary>
    /// <param name="content">The content of the activity</param>
    private void Cover(Android.Views.ViewGroup content)
    {
        for (int index = 0; index < content.ChildCount; index++)
        {
            if (content.GetChildAt(index) is not LFrameView frame)
                continue;

            if (index < content.ChildCount - 1)
                frame.BringToFront();
            return;
        }

        content.AddView(new LFrameView(content.Context!, this), new Android.Views.ViewGroup.LayoutParams(
            Android.Views.ViewGroup.LayoutParams.MatchParent, Android.Views.ViewGroup.LayoutParams.MatchParent));
    }

    #endregion

    #region Properties

    /// <summary>
    /// What the frame shows
    /// </summary>
    public FrameMode Mode
    {
        get { return this._mode; }
        set
        {
            this._mode = value;
            this.Changed?.Invoke();
        }
    }

    /// <summary>
    /// The destinations on the stem, in their order
    /// </summary>
    public IReadOnlyList<FrameDestination> Destinations
    {
        get { return this._destinations; }
        set
        {
            this._destinations = value;
            this.Changed?.Invoke();
        }
    }

    /// <summary>
    /// The index of the destination shown
    /// </summary>
    public int Selected
    {
        get { return this._selected; }
        set
        {
            this._selected = value;
            this.Changed?.Invoke();
        }
    }

    /// <summary>
    /// The way back of the page in front; null for the first page of a destination
    /// </summary>
    public FrameBack? Back
    {
        get { return this._back; }
        set
        {
            this._back = value;
            this.Changed?.Invoke();
        }
    }

    /// <summary>
    /// What the foot shows
    /// </summary>
    public FootTrack Foot
    {
        get { return this._foot; }
        set
        {
            this._foot = value;
            this.FootChanged?.Invoke();
        }
    }

    /// <summary>
    /// Whether the player at full screen is open: the foot fades out while the player opens from it, and comes back as
    /// the player closes
    /// </summary>
    public bool PlayerOpen
    {
        get { return this._playerOpen; }
        set
        {
            if (value == this._playerOpen)
                return;
            this._playerOpen = value;
            this.PlayerOpenChanged?.Invoke();
        }
    }

    #endregion
}
