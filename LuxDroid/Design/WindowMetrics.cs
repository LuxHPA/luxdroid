// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Logging;
using LuxHPA.Design.Geometry;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// The class of the window of the app and the measures of its frame, as the window is now: the activity turns by
/// itself, so a turn comes as a new size of the window. The frame and the pages read the measures only from here.
/// </summary>
public sealed class WindowMetrics
{
    #region Class fields

    /// <summary>
    /// The log of the app
    /// </summary>
    private readonly ILogger<WindowMetrics> _logger;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the metrics of a portrait phone, until the window has a size
    /// </summary>
    /// <param name="logger">The log of the app</param>
    public WindowMetrics(ILogger<WindowMetrics> logger)
    {
        this._logger = logger;
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised when the window changes class
    /// </summary>
    public event Action? Changed;

    #endregion

    #region Public methods

    /// <summary>
    /// Follows the size of <paramref name="window"/>, which a new theme replaces with a new one
    /// </summary>
    /// <param name="window">The window of the app</param>
    public void Follow(Window window)
    {
        window.SizeChanged += (_, _) => this.Measure(window.Width, window.Height);
    }

    /// <summary>
    /// Takes the class of the window from its size now: on a turn of the screen the window has the new size before it
    /// tells it, and the content laid out in between measures within the margins of the new class
    /// </summary>
    public void Refresh()
    {
        Android.Views.View? decor = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.Window?.DecorView;
        double density = decor?.Context?.Density() ?? 0;

        if (decor is null || decor.Width == 0 || density <= 0)
            return;

        this.Measure(decor.Width / density, decor.Height / density);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Takes the class of a window of <paramref name="width"/> by <paramref name="height"/>
    /// </summary>
    /// <param name="width">The width of the window, in dp</param>
    /// <param name="height">The height of the window, in dp</param>
    private void Measure(double width, double height)
    {
        WindowClass measured = WindowClasses.ForApp(width, height);

        this.Width = width;
        if (measured == this.Class)
            return;

        this.Class = measured;
        this._logger.LogInformation("window of {Width}x{Height} dp: {Class}", width, height, measured);
        this.Changed?.Invoke();
    }

    #endregion

    #region Properties

    /// <summary>
    /// The class of the window
    /// </summary>
    public WindowClass Class { get; private set; } = WindowClass.PhonePortrait;

    /// <summary>
    /// The width of the window, in dp
    /// </summary>
    public double Width { get; private set; }

    /// <summary>
    /// The window is a tablet, upright or sideways
    /// </summary>
    public bool IsTablet
    {
        get { return this.Class is WindowClass.TabletPortrait or WindowClass.TabletLandscape; }
    }

    /// <summary>
    /// The measures of the frame for the class of the window
    /// </summary>
    public LuxFrame Frame
    {
        get { return LuxFrame.For(this.Class); }
    }

    #endregion
}
