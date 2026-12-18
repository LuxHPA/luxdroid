// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Protocol;

namespace LuxDroid.Core;

/// <summary>
/// The neutral volume, 0 to <see cref="ProtocolLimits.MaxVolume"/>, of each position of the music volume of Android,
/// from its minimum, in proportion to the positions. Each position takes its neutral volume rounded up, and a neutral
/// volume takes back the highest position not above it, so that a position goes to its neutral volume and back to
/// itself whenever the next position has a higher one
/// </summary>
public static class MusicVolumes
{
    #region Public methods

    /// <summary>
    /// The neutral volume of each position of a scale with <paramref name="positions"/> positions above its minimum:
    /// position p of N takes ⌈p·100/N⌉, the minimum 0 and the maximum 100; a scale without positions above its minimum
    /// takes 0
    /// </summary>
    /// <param name="positions">How many positions the scale has above its minimum</param>
    /// <returns>The neutral volume of each position, from the minimum</returns>
    public static int[] Of(int positions)
    {
        int[] volumes = new int[positions + 1];
        int last = Math.Max(positions, 1);

        // Integer arithmetic: 3 of 15 positions is exactly 20
        for (int position = 0; position <= positions; position++)
            volumes[position] = (position * ProtocolLimits.MaxVolume + last - 1) / last;
        return volumes;
    }

    /// <summary>
    /// The highest position whose neutral volume is not above <paramref name="volume"/>; the first one when none is
    /// </summary>
    /// <param name="volumes">The neutral volume of each position, from <see cref="Of"/></param>
    /// <param name="volume">The neutral volume</param>
    /// <returns>The position</returns>
    public static int Position(IReadOnlyList<int> volumes, int volume)
    {
        int position = 0;

        for (int at = 1; at < volumes.Count; at++)
        {
            if (volumes[at] <= volume)
                position = at;
        }
        return position;
    }

    #endregion
}
