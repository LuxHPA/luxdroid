// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using AndroidX.Core.View;

namespace LuxDroid.Design;

/// <summary>
/// What covers the window or a page, in dp
/// </summary>
/// <param name="Bars">The room of the bars of the system on each edge</param>
/// <param name="Keyboard">The height of the keyboard; 0 without it</param>
public sealed record WindowCover(Thickness Bars, double Keyboard);

/// <summary>
/// The bars of the system and the keyboard over the window, in dp
/// </summary>
public static class WindowEdges
{
    /// <summary>
    /// The bars and the keyboard as the window of <paramref name="view"/> has them now, the display cutout counted with
    /// the bars
    /// </summary>
    /// <param name="view">A view on the window; null for the window of the activity in front</param>
    /// <returns>The bars and the keyboard; null before the window has them</returns>
    public static WindowCover? Read(Android.Views.View? view = null)
    {
        Android.Views.View? decor = view?.RootView ?? Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.Window?.DecorView;
        WindowInsetsCompat? insets = decor is null ? null : ViewCompat.GetRootWindowInsets(decor);
        double density = decor?.Context?.Density() ?? 0;
        AndroidX.Core.Graphics.Insets? bars = insets?.GetInsets(WindowInsetsCompat.Type.SystemBars() | WindowInsetsCompat.Type.DisplayCutout());
        AndroidX.Core.Graphics.Insets? keyboard = insets?.GetInsets(WindowInsetsCompat.Type.Ime());

        if (insets is null || bars is null || keyboard is null || density <= 0)
            return null;

        return new WindowCover(
            new Thickness(bars.Left / density, bars.Top / density, bars.Right / density, bars.Bottom / density),
            insets.IsVisible(WindowInsetsCompat.Type.Ime()) ? keyboard.Bottom / density : 0);
    }

    /// <summary>
    /// Calls <paramref name="changed"/> each time the window is laid out again while <paramref name="view"/> is on
    /// it: a turn of the screen moves the navigation bar, the keyboard takes the bottom
    /// </summary>
    /// <param name="view">The view</param>
    /// <param name="changed">What follows the bars and the keyboard</param>
    public static void Follow(VisualElement view, Action changed)
    {
        EventHandler laidOut = (_, _) => changed();

        view.Loaded += (_, _) => Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.Window?.DecorView.ViewTreeObserver?.GlobalLayout += laidOut;
        view.Unloaded += (_, _) => Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.Window?.DecorView.ViewTreeObserver?.GlobalLayout -= laidOut;
    }
}
