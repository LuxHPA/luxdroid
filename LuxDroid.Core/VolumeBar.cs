// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

namespace LuxDroid.Core;

/// <summary>
/// The bar of a volume control of the phone: one position for each run of neighbouring positions of the control with
/// the same level, at the last of the run
/// </summary>
/// <param name="Indices">The position of the control of each position of the bar</param>
/// <param name="Scale">The level of each position of the bar</param>
/// <param name="Level">The level of the position of the control that is set</param>
public sealed record VolumeBar(int[] Indices, List<double?> Scale, double? Level)
{
    #region Public methods

    /// <summary>
    /// The bar of a control whose positions from <paramref name="first"/> have <paramref name="levels"/>, set at
    /// <paramref name="current"/>, which is taken within them
    /// </summary>
    /// <param name="levels">The level of each position of the control from the first one; at least one</param>
    /// <param name="first">The first position of the control</param>
    /// <param name="current">The position of the control that is set</param>
    /// <returns>The bar</returns>
    public static VolumeBar Of(IReadOnlyList<double?> levels, int first, int current)
    {
        int at = Math.Clamp(current - first, 0, levels.Count - 1);
        List<int> indices = new List<int>();
        List<double?> scale = new List<double?>();
        int shown = -1;

        for (int position = 0; position < levels.Count; position++)
        {
            if (position != levels.Count - 1 && levels[position] == levels[position + 1])
                continue;
            indices.Add(first + position);
            scale.Add(levels[position]);
            if (shown < 0 && position >= at)
                shown = position;
        }
        return new VolumeBar(indices.ToArray(), scale, levels[shown]);
    }

    #endregion
}
