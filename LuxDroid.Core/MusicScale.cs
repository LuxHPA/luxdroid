namespace LuxDroid.Core;

/// <summary>
/// The music volume of Android on an output, from <paramref name="First"/>, its minimum: with
/// <paramref name="Credible"/> levels, <paramref name="Levels"/> holds the level of each index in dB, null for silence;
/// otherwise the position of each index, from 0 at the minimum
/// </summary>
/// <param name="First">The minimum index of the music volume</param>
/// <param name="Levels">The level of each index from the minimum, or its position</param>
/// <param name="Credible">Whether <paramref name="Levels"/> holds levels in dB</param>
public readonly record struct MusicScale(int First, List<double?> Levels, bool Credible)
{
    #region Constants

    /// <summary>
    /// How far below 0 dB the level Android gives the maximum of the music volume can be for its levels to be credible.
    /// Android maps the maximum index to full scale, 0 dB, on the outputs it describes with its volume curves; a phone
    /// that reports the maximum tens of dB below, as the LG V20 does at −40 dB and below, gives levels that do not tell
    /// what the output plays. One dB leaves room for the rounding of the curves, and is far from any such report.
    /// </summary>
    private const double CREDIBLE_DB = 1.0;

    #endregion

    #region Public methods

    /// <summary>
    /// The scale of the levels Android gives from <paramref name="first"/>: credible when no level is above 0 dB, which
    /// the music volume never plays, and the level of the maximum is within <see cref="CREDIBLE_DB"/> below 0 dB; by
    /// position otherwise
    /// </summary>
    /// <param name="first">The minimum index of the music volume</param>
    /// <param name="levels">The level of each index from the minimum in dB, null for silence; at least one</param>
    /// <returns>The scale</returns>
    public static MusicScale OfLevels(int first, List<double?> levels)
    {
        double? top = levels[levels.Count - 1];

        if (top >= -CREDIBLE_DB && levels.All(level => level is null or <= 0.0))
            return new MusicScale(first, levels, true);
        return new MusicScale(first, Positions(levels.Count), false);
    }

    /// <summary>
    /// The scale of <paramref name="count"/> indexes from 0 that Android gives no level of
    /// </summary>
    /// <param name="count">The indexes of the music volume</param>
    /// <returns>The scale by position</returns>
    public static MusicScale ByPosition(int count)
    {
        return new MusicScale(0, Positions(count), false);
    }

    /// <summary>
    /// The index of the music volume for the neutral <paramref name="volume"/>: the highest index whose neutral volume
    /// is not above it, below the maximum; the minimum for none
    /// </summary>
    /// <param name="volume">The neutral volume, 0 to 100; null for silence</param>
    /// <returns>The index</returns>
    public int IndexOf(int? volume)
    {
        int position = volume.HasValue ? MusicVolumes.Position(MusicVolumes.Of(this.Levels, this.Credible), volume.Value) : 0;

        return this.First + Math.Min(position, Math.Max(this.Levels.Count - 2, 0));
    }

    /// <summary>
    /// The neutral volume of the index <paramref name="index"/> of the music volume, which is taken within the scale
    /// </summary>
    /// <param name="index">The index</param>
    /// <returns>The neutral volume, 0 to 100</returns>
    public int VolumeOf(int index)
    {
        int position = Math.Clamp(index - this.First, 0, this.Levels.Count - 1);

        return MusicVolumes.Of(this.Levels, this.Credible)[position];
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The positions of a scale of <paramref name="count"/> indexes, from 0 at the minimum
    /// </summary>
    /// <param name="count">The indexes of the scale</param>
    /// <returns>The position of each index</returns>
    private static List<double?> Positions(int count)
    {
        List<double?> positions = new List<double?>(count);

        for (int position = 0; position < count; position++)
            positions.Add(position);
        return positions;
    }

    #endregion
}
