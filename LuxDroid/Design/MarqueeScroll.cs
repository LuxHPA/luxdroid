// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Runtime.CompilerServices;
using Android.Animation;
using Android.Widget;

namespace LuxDroid.Design;

/// <summary>
/// The scroll of a line whose text does not fit, the same in the whole app: the text stands at its start for
/// <see cref="PAUSE"/> milliseconds, scrolls at <see cref="SPEED"/> dp a second until its end reaches the end of the
/// line, stands there for <see cref="PAUSE"/> milliseconds and starts again from its start. It moves the scroll of the
/// line only, so it costs no layout. The line starts again from its start when its text changes; a text set again
/// equal keeps the scroll where it is. A text that fits, a line cut otherwise and a line out of the window stand still,
/// at their start. While a sheet or a dialog covers the window of the line, the line pauses where it is, and goes on
/// once it closes.
/// </summary>
internal sealed class MarqueeScroll
{
    #region Constants

    /// <summary>
    /// How long the text stands at its start and at its end, in milliseconds: at its start the eye reads it, also when
    /// the sheet or the page that shows it has just opened
    /// </summary>
    private const long PAUSE = 1200;

    /// <summary>
    /// The speed of the scroll, in dp a second
    /// </summary>
    private const double SPEED = 20;

    #endregion

    #region Static fields

    /// <summary>
    /// The scroll of each line, so that a line has one however many times it is made to scroll
    /// </summary>
    private static readonly ConditionalWeakTable<TextView, MarqueeScroll> s_lines = new ConditionalWeakTable<TextView, MarqueeScroll>();

    #endregion

    #region Class fields

    /// <summary>
    /// The line
    /// </summary>
    private readonly TextView _line;

    /// <summary>
    /// The loop of the scroll; null while the line stands still
    /// </summary>
    private ValueAnimator? _loop;

    /// <summary>
    /// The text the loop scrolls
    /// </summary>
    private string? _text;

    /// <summary>
    /// The observer of the window the line is on, which tells when a sheet or a dialog takes the window and gives it
    /// back; null while the line is out of a window
    /// </summary>
    private Android.Views.ViewTreeObserver? _window;

    /// <summary>
    /// The scroll of the line with the start of the text at its start, in pixels
    /// </summary>
    private int _from;

    /// <summary>
    /// The scroll of the line with the end of the text at its end, in pixels
    /// </summary>
    private int _to;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the scroll of a line
    /// </summary>
    /// <param name="line">The line</param>
    private MarqueeScroll(TextView line)
    {
        this._line = line;
        line.ViewAttachedToWindow += (_, _) =>
        {
            this.Watch();
            this.Follow();
        };
        line.ViewDetachedFromWindow += (_, _) =>
        {
            this._window?.WindowFocusChange -= this.FollowFocus;
            this._window = null;
            this.Stop();
        };
        line.LayoutChange += (_, _) => this.Follow();
        line.AfterTextChanged += (_, _) => this.Follow();
        if (line.IsAttachedToWindow)
            this.Watch();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Makes <paramref name="line"/> scroll when its text does not fit
    /// </summary>
    /// <param name="line">The line</param>
    public static void Follow(TextView line)
    {
        s_lines.GetValue(line, created => new MarqueeScroll(created)).Follow();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Follows the focus of the window the line is on
    /// </summary>
    private void Watch()
    {
        this._window = this._line.ViewTreeObserver;
        this._window?.WindowFocusChange += this.FollowFocus;
    }

    /// <summary>
    /// Pauses the loop while a sheet or a dialog has the focus of the window, and lets it go on once the window has it
    /// back
    /// </summary>
    /// <param name="sender">The observer of the window</param>
    /// <param name="args">Whether the window has the focus</param>
    private void FollowFocus(object? sender, Android.Views.ViewTreeObserver.WindowFocusChangeEventArgs args)
    {
        if (args.HasFocus)
            this._loop?.Resume();
        else
            this._loop?.Pause();
    }

    /// <summary>
    /// Starts the loop where the text does not fit, from the start of the text when the text or the room changed, and
    /// stops it where the text fits
    /// </summary>
    private void Follow()
    {
        TextView line = this._line;
        Android.Text.Layout? layout = line.Layout;
        string text = line.Text ?? string.Empty;
        int room = line.Width - line.CompoundPaddingLeft - line.CompoundPaddingRight;
        int left;
        int right;
        int from;
        int to;

        if (!line.IsAttachedToWindow || line.Ellipsize is not null || layout is null || layout.LineCount != 1 || room <= 0)
        {
            this.Stop();
            return;
        }

        left = (int)Math.Floor(layout.GetLineLeft(0));
        right = (int)Math.Ceiling(layout.GetLineRight(0));
        // A text short of the line by less than a dp, as a label of MAUI rounded down to its pixels, stands still
        if (right - left - room < line.Context!.Density())
        {
            this.Stop();
            return;
        }

        // A text from right to left starts at the right
        from = layout.GetParagraphDirection(0) < 0 ? right - room : left;
        to = layout.GetParagraphDirection(0) < 0 ? left : right - room;
        if (this._loop is not null && text == this._text && from == this._from && to == this._to)
            return;

        this.Stop();
        this._text = text;
        this._from = from;
        this._to = to;
        this.Start(Math.Abs(to - from) / (SPEED * line.Context!.Density()) * 1000);
    }

    /// <summary>
    /// Starts the loop of the scroll: an animation of Android alone, which runs no code of .NET at each frame
    /// </summary>
    /// <param name="scroll">How long the scroll from the start to the end takes, in milliseconds</param>
    private void Start(double scroll)
    {
        long cycle = 2 * PAUSE + (long)scroll;
        float start = (float)PAUSE / cycle;
        float end = (float)(PAUSE + scroll) / cycle;
        PropertyValuesHolder scrollX = PropertyValuesHolder.OfKeyframe("scrollX",
            Keyframe.OfInt(0, this._from)!, Keyframe.OfInt(start, this._from)!, Keyframe.OfInt(end, this._to)!, Keyframe.OfInt(1, this._to)!)!;
        ObjectAnimator loop = ObjectAnimator.OfPropertyValuesHolder(this._line, scrollX)!;

        loop.SetDuration(cycle);
        loop.SetInterpolator(new Android.Views.Animations.LinearInterpolator());
        loop.RepeatCount = ValueAnimator.Infinite;
        this._loop = loop;
        loop.Start();
        // A line that starts under a sheet or a dialog waits for it to close
        if (!this._line.HasWindowFocus)
            loop.Pause();
    }

    /// <summary>
    /// Stops the loop of the scroll, with the line back at its start
    /// </summary>
    private void Stop()
    {
        if (this._loop is null)
            return;

        this._loop.Cancel();
        this._loop = null;
        this._line.ScrollX = 0;
    }

    #endregion
}
