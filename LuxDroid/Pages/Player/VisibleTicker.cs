// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Platform;

namespace LuxDroid.Pages.Player;

/// <summary>
/// A timer of the dispatcher that ticks while the app is visible, from <see cref="Start"/> to <see cref="Stop"/>
/// </summary>
public sealed class VisibleTicker
{
    #region Class fields

    /// <summary>
    /// Whether a page of the app is on the screen
    /// </summary>
    private readonly AppVisibility _visibility;

    /// <summary>
    /// The timer
    /// </summary>
    private readonly IDispatcherTimer _timer;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the ticker, stopped
    /// </summary>
    /// <param name="dispatcher">The dispatcher the timer ticks on</param>
    /// <param name="visibility">Whether a page of the app is on the screen</param>
    /// <param name="period">The time between two ticks</param>
    /// <param name="tick">What a tick does</param>
    public VisibleTicker(IDispatcher dispatcher, AppVisibility visibility, TimeSpan period, Action tick)
    {
        this._visibility = visibility;
        this._timer = dispatcher.CreateTimer();
        this._timer.Interval = period;
        this._timer.Tick += (_, _) => tick();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Ticks while the app is visible
    /// </summary>
    public void Start()
    {
        this._visibility.Changed += this.Follow;
        this.Follow();
    }

    /// <summary>
    /// Stops ticking
    /// </summary>
    public void Stop()
    {
        this._visibility.Changed -= this.Follow;
        this._timer.Stop();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Runs the timer while the app is visible
    /// </summary>
    private void Follow()
    {
        if (this._visibility.Visible)
        {
            this._timer.Start();
        }
        else
        {
            this._timer.Stop();
        }
    }

    #endregion
}
