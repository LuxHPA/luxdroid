// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

namespace LuxDroid.Core;

/// <summary>
/// The music volume of Android on an output, by position, as the volume bar of the system shows it: the indexes from
/// <paramref name="First"/>, its minimum, to <paramref name="Positions"/> indexes above it, its maximum
/// </summary>
/// <param name="First">The minimum index of the music volume</param>
/// <param name="Positions">How many indexes the music volume has above its minimum</param>
public readonly record struct MusicScale(int First, int Positions)
{
    #region Public methods

    /// <summary>
    /// The index of the music volume for the neutral <paramref name="volume"/>: the highest index whose neutral volume
    /// is not above it, below the maximum; the minimum for none
    /// </summary>
    /// <param name="volume">The neutral volume, 0 to 100; null for silence</param>
    /// <returns>The index</returns>
    public int IndexOf(int? volume)
    {
        int position = volume.HasValue ? MusicVolumes.Position(MusicVolumes.Of(this.Positions), volume.Value) : 0;

        return this.First + Math.Min(position, Math.Max(this.Positions - 1, 0));
    }

    /// <summary>
    /// The neutral volume of the index <paramref name="index"/> of the music volume, which is taken within the scale
    /// </summary>
    /// <param name="index">The index</param>
    /// <returns>The neutral volume, 0 to 100</returns>
    public int VolumeOf(int index)
    {
        int position = Math.Clamp(index - this.First, 0, this.Positions);

        return MusicVolumes.Of(this.Positions)[position];
    }

    #endregion
}
