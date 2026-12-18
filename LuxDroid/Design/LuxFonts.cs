// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Concurrent;
using Android.Graphics;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// The typefaces of Geist and Geist Mono, one for each weight in use, from the variable fonts packed as assets: Android
/// builds a weight of a variable font from its <c>wght</c> axis
/// </summary>
public static class LuxFonts
{
    #region Constants

    /// <summary>
    /// The asset of Geist, as the build packs the fonts of the app
    /// </summary>
    private const string SANS_ASSET = "Geist[wght].ttf";

    /// <summary>
    /// The asset of Geist Mono
    /// </summary>
    private const string MONO_ASSET = "GeistMono[wght].ttf";

    #endregion

    #region Static fields

    /// <summary>
    /// The typefaces built, by family and weight
    /// </summary>
    private static readonly ConcurrentDictionary<(LuxFontFamily Family, int Weight), Typeface> s_typefaces =
        new ConcurrentDictionary<(LuxFontFamily Family, int Weight), Typeface>();

    #endregion

    #region Public methods

    /// <summary>
    /// The typeface of <paramref name="family"/> at <paramref name="weight"/>, built once
    /// </summary>
    /// <param name="family">The family</param>
    /// <param name="weight">The weight, from 100 to 900</param>
    /// <returns>The typeface</returns>
    public static Typeface Get(LuxFontFamily family, int weight)
    {
        return s_typefaces.GetOrAdd((family, weight), key =>
            new Typeface.Builder(Android.App.Application.Context.Assets!, key.Family == LuxFontFamily.Mono ? MONO_ASSET : SANS_ASSET)
                .SetFontVariationSettings($"'wght' {key.Weight}")!
                .Build()!);
    }

    #endregion
}
