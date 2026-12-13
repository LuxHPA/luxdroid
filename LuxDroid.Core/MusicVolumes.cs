using LuxHPA.Protocol;

namespace LuxDroid.Core;

/// <summary>
/// The neutral volume, 0 to <see cref="ProtocolLimits.MaxVolume"/>, of each position of the music volume of Android,
/// from its minimum: linear in dB between the lowest and the highest level where Android gives credible levels, in
/// proportion to the positions otherwise. Each position takes the neutral volume its level reaches, rounded up, and a
/// neutral volume takes back the highest position not above it, so that a position goes to its neutral volume and back
/// to itself whenever the next position has a higher one
/// </summary>
public static class MusicVolumes
{
    #region Public methods

    /// <summary>
    /// The neutral volume of each position of the scale of <paramref name="levels"/>. With <paramref name="credible"/>
    /// levels in dB, silence at null, a position goes from 0 at the lowest level to the top at the highest one, silence
    /// at 0; levels that are not credible, or that span no range, go by position
    /// </summary>
    /// <param name="levels">The level of each position in dB, null for silence; or its position, from 0</param>
    /// <param name="credible">Whether the levels are levels in dB</param>
    /// <returns>The neutral volume of each position</returns>
    public static int[] Of(IReadOnlyList<double?> levels, bool credible)
    {
        int[] volumes = new int[levels.Count];
        double lowest = levels.Min() ?? 0.0;
        double highest = levels[levels.Count - 1] ?? 0.0;
        int last = Math.Max(levels.Count - 1, 1);
        bool byLevel = credible && highest > lowest;

        for (int position = 0; position < levels.Count; position++)
        {
            if (byLevel)
            {
                double? level = levels[position];
                volumes[position] = level.HasValue
                    ? (int)Math.Clamp(Math.Ceiling((level.Value - lowest) / (highest - lowest) * ProtocolLimits.MaxVolume), 0, ProtocolLimits.MaxVolume)
                    : 0;
            }
            else
            {
                // Integer arithmetic: 3 of 15 positions is exactly 20
                volumes[position] = (position * ProtocolLimits.MaxVolume + last - 1) / last;
            }
        }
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
