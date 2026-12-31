// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Output;
using LuxHPA.Player.Configuration;
using LuxHPA.Player.Domain;

namespace LuxDroid.Core;

/// <summary>
/// The DSD format the player sends a driver, among the formats the driver plays
/// </summary>
public static class DsdChoice
{
    #region Public methods

    /// <summary>
    /// The format of <paramref name="formats"/> the player sends: the first DoP one or the first native one, the way of
    /// <paramref name="preferDop"/> when the driver carries both
    /// </summary>
    /// <param name="formats">The DSD formats of the driver</param>
    /// <param name="preferDop">Whether DoP goes before native DSD when the driver carries both</param>
    /// <returns>The format; null for a driver that plays PCM only</returns>
    public static DsdFormat? Pick(IReadOnlyList<DsdFormat> formats, bool preferDop)
    {
        foreach (DsdFormat format in formats)
        {
            if (format.IsDop() == preferDop)
                return format;
        }
        return formats.Count > 0 ? formats[0] : null;
    }

    /// <summary>
    /// Whether <paramref name="format"/> is DoP; the others carry native DSD
    /// </summary>
    /// <param name="format">The DSD format</param>
    /// <returns>Whether it is DoP</returns>
    public static bool IsDop(this DsdFormat format)
    {
        return format.Mode == BitstreamMode.Dop;
    }

    #endregion
}
