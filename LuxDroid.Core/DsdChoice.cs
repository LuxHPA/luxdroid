// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Output;

namespace LuxDroid.Core;

/// <summary>
/// The DSD format the player sends a driver, among the formats the driver plays by their configuration names: DoP is
/// <c>dop</c> or <c>dop24_3</c>, native DSD any other name
/// </summary>
public static class DsdChoice
{
    #region Public methods

    /// <summary>
    /// The format of <paramref name="formats"/> the player sends: the first DoP one or the first native one, the way of
    /// <paramref name="preferDop"/> when the driver carries both
    /// </summary>
    /// <param name="formats">The DSD formats of the driver, by their configuration names</param>
    /// <param name="preferDop">Whether DoP goes before native DSD when the driver carries both</param>
    /// <returns>The format; null for a driver that plays PCM only</returns>
    public static DsdFormat? Pick(IReadOnlyList<string> formats, bool preferDop)
    {
        string? dop = null;
        string? native = null;
        string? picked;

        foreach (string format in formats)
        {
            bool overPcm = format == "dop" || format == "dop24_3";
            if (overPcm && dop is null)
            {
                dop = format;
            }
            else if (!overPcm && native is null)
            {
                native = format;
            }
        }
        if (dop is not null && native is not null)
        {
            picked = preferDop ? dop : native;
        }
        else
        {
            picked = dop ?? native;
        }
        return picked switch
        {
            null => null,
            "dop" => DsdFormat.DopS32LeftLe,
            "dop24_3" => DsdFormat.DopPacked24Le,
            "u8" => DsdFormat.U8,
            "u16le" => DsdFormat.U16Le,
            "u16be" => DsdFormat.U16Be,
            "u32le" => DsdFormat.U32Le,
            _ => DsdFormat.U32Be,
        };
    }

    #endregion
}
