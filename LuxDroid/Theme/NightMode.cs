// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.App;
using LuxDroid.Settings;

namespace LuxDroid.Theme;

/// <summary>
/// The theme of the app in Android and in the pages
/// </summary>
public static class NightMode
{
    #region Public methods

    /// <summary>
    /// Sets the theme of the app: MAUI gives it to AppCompat, which creates the activities again with it,
    /// and to the native pages; from Android 12 Android keeps it for the app too, splash screen
    /// included
    /// </summary>
    /// <param name="theme">The theme</param>
    public static void Apply(ThemeSetting theme)
    {
        Microsoft.Maui.Controls.Application.Current!.UserAppTheme = theme switch
        {
            ThemeSetting.Light => AppTheme.Light,
            ThemeSetting.Dark => AppTheme.Dark,
            _ => AppTheme.Unspecified,
        };
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            UiModeManager? modes = (UiModeManager?)Android.App.Application.Context.GetSystemService(Android.Content.Context.UiModeService);
            modes?.SetApplicationNightMode(theme switch
            {
                ThemeSetting.Light => (int)UiNightMode.No,
                ThemeSetting.Dark => (int)UiNightMode.Yes,
                _ => (int)UiNightMode.Auto,
            });
        }
    }

    #endregion
}
