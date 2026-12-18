// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Concurrent;
using LuxHPA.Design.Icons;

namespace LuxDroid.Design;

/// <summary>
/// The drawables of the icons of the design system, generated from the original Lucide files: the only place that
/// knows their names. They are white, to be tinted where they are shown.
/// </summary>
public static class Icons
{
    #region Static fields

    /// <summary>
    /// The identifiers of the drawables found, by name
    /// </summary>
    private static readonly ConcurrentDictionary<string, int> s_drawables = new ConcurrentDictionary<string, int>();

    #endregion

    #region Public methods

    /// <summary>
    /// The name of the drawable of <paramref name="icon"/>
    /// </summary>
    /// <param name="icon">The icon</param>
    /// <param name="off">The drawable of the off state, which carries its own transparency for the screens that draw
    /// every icon in one colour; only the toggles of Android Auto have it</param>
    /// <returns>The name of the drawable</returns>
    public static string Name(LuxIcon icon, bool off = false)
    {
        return $"lux_{icon.Lucide.Replace('-', '_')}{(icon.Filled ? "_filled" : string.Empty)}{(off ? "_off" : string.Empty)}";
    }

    /// <summary>
    /// The identifier of the drawable of <paramref name="icon"/>
    /// </summary>
    /// <param name="icon">The icon</param>
    /// <param name="off">The drawable of the off state, see <see cref="Name"/></param>
    /// <returns>The identifier of the drawable</returns>
    public static int Drawable(LuxIcon icon, bool off = false)
    {
        Android.Content.Context context = Android.App.Application.Context;

        return s_drawables.GetOrAdd(Name(icon, off), name => context.Resources!.GetIdentifier(name, "drawable", context.PackageName));
    }

    /// <summary>
    /// The image of <paramref name="icon"/> for a control of MAUI
    /// </summary>
    /// <param name="icon">The icon</param>
    /// <returns>The image</returns>
    public static ImageSource Source(LuxIcon icon)
    {
        return ImageSource.FromFile(Name(icon));
    }

    #endregion
}
