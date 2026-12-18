// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.App;
using Android.OS;

namespace LuxDroid.Platform;

/// <summary>
/// Whether a page of the app is on the screen, from the activities Android starts and stops: the screen turned off,
/// Home and another app in front all stop the activity. The callbacks and the events come on the main thread.
/// </summary>
public sealed class AppVisibility : Java.Lang.Object, Android.App.Application.IActivityLifecycleCallbacks
{
    #region Class fields

    /// <summary>
    /// The activities started and not stopped
    /// </summary>
    private int _started;

    #endregion

    #region Constructor

    /// <summary>
    /// Follows the activities of the application, from before the first one is created
    /// </summary>
    public AppVisibility()
    {
        ((Android.App.Application)Android.App.Application.Context).RegisterActivityLifecycleCallbacks(this);
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised when <see cref="Visible"/> changed
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Raised when an activity was created or came to the front, as after a dialog of the system over it
    /// </summary>
    public event Action? Entered;

    #endregion

    #region Public methods

    /// <inheritdoc />
    public void OnActivityCreated(Activity activity, Bundle? savedInstanceState)
    {
        this.Entered?.Invoke();
    }

    /// <inheritdoc />
    public void OnActivityStarted(Activity activity)
    {
        this._started++;
        if (this._started == 1)
            this.Changed?.Invoke();
    }

    /// <inheritdoc />
    public void OnActivityResumed(Activity activity)
    {
        this.Entered?.Invoke();
    }

    /// <inheritdoc />
    public void OnActivityPaused(Activity activity)
    {
    }

    /// <inheritdoc />
    public void OnActivityStopped(Activity activity)
    {
        this._started--;
        if (this._started == 0)
            this.Changed?.Invoke();
    }

    /// <inheritdoc />
    public void OnActivitySaveInstanceState(Activity activity, Bundle outState)
    {
    }

    /// <inheritdoc />
    public void OnActivityDestroyed(Activity activity)
    {
    }

    #endregion

    #region Properties

    /// <summary>
    /// A page of the app is on the screen
    /// </summary>
    public bool Visible => this._started > 0;

    #endregion
}
