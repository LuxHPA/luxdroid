// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Player.Configuration;
using LuxHPA.Protocol;

namespace LuxDroid.Core;

/// <summary>
/// The steps of the volume keys on the neutral volume, 0 to <see cref="ProtocolLimits.MaxVolume"/>: step 0 is the
/// minimum, step <see cref="Count"/> the maximum. A neutral volume stands for a level on <see cref="Scale"/>, which a
/// USB DAC applies on its Feature Unit, the player on the samples otherwise
/// </summary>
public readonly record struct VolumeSteps
{
    #region Constants

    /// <summary>
    /// The lowest level a gain of the player tells apart from mute: one unit of its 16.16 fixed point
    /// </summary>
    internal const double GAIN_FLOOR_DB = -96.0;

    #endregion

    #region Constructor

    /// <summary>
    /// The steps the settings ask for, from <paramref name="minVolume"/> to <paramref name="maxVolume"/>, on the device
    /// scale of <paramref name="scale"/>: the range of the Feature Unit, or <see cref="DeviceScale.Software"/> for the
    /// player on the samples. The scale goes down to <see cref="GAIN_FLOOR_DB"/> at most and up to 0 dB at most
    /// </summary>
    /// <param name="count">Steps above the minimum; at least one</param>
    /// <param name="minVolume">The neutral volume of step 0</param>
    /// <param name="maxVolume">The neutral volume of the top step</param>
    /// <param name="scale">The levels of the device scale in dB, at neutral 0 and at its top</param>
    public VolumeSteps(uint count, int minVolume, int maxVolume, DeviceScale scale)
    {
        double top;

        this.Count = Math.Max(count, 1);
        this.MinVolume = Math.Clamp(minVolume, 0, ProtocolLimits.MaxVolume);
        this.MaxVolume = Math.Clamp(maxVolume, this.MinVolume, ProtocolLimits.MaxVolume);
        top = Math.Min(scale.Top, 0.0);
        this.Scale = new DeviceScale(Math.Min(Math.Max(scale.Bottom, GAIN_FLOOR_DB), top), top);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// The neutral volume of <paramref name="step"/>, rounded; a step past the top takes its volume
    /// </summary>
    /// <param name="step">The step</param>
    /// <returns>The neutral volume</returns>
    public int Volume(uint step)
    {
        long span = this.MaxVolume - this.MinVolume;

        return this.MinVolume + (int)((2 * Math.Min(step, this.Count) * span + this.Count) / (2 * this.Count));
    }

    /// <summary>
    /// The step whose neutral volume is nearest to <paramref name="volume"/>, the higher one halfway: the step itself for
    /// the volume of a step, when the steps are no more than the neutral volumes between the minimum and the maximum
    /// </summary>
    /// <param name="volume">The neutral volume</param>
    /// <returns>The step</returns>
    public uint Nearest(int volume)
    {
        long span = this.MaxVolume - this.MinVolume;
        long above = Math.Clamp(volume, this.MinVolume, this.MaxVolume) - this.MinVolume;

        return span == 0 ? 0 : (uint)((2 * above * this.Count + span) / (2 * span));
    }

    /// <summary>
    /// The first step past <paramref name="volume"/> in <paramref name="direction"/>: the lowest step above it going up,
    /// the highest step below it going down
    /// </summary>
    /// <param name="volume">The neutral volume the player holds</param>
    /// <param name="direction">Up when positive, down when negative</param>
    /// <returns>The step, or null when no step lies that way</returns>
    public uint? Past(int volume, int direction)
    {
        uint? past = null;

        for (uint step = 0; step <= this.Count; step++)
        {
            int at = this.Volume(step);
            if (direction > 0 && at > volume)
                return step;
            if (direction < 0 && at < volume)
                past = step;
        }
        return past;
    }

    /// <summary>
    /// The neutral volume the player plays at for the neutral <paramref name="volume"/> of the music server: capped
    /// within <see cref="MinVolume"/> and <see cref="MaxVolume"/>
    /// </summary>
    /// <param name="volume">The neutral volume of the music server, 0 to <see cref="ProtocolLimits.MaxVolume"/></param>
    /// <returns>The neutral volume played</returns>
    public int Held(int volume)
    {
        return Math.Clamp(volume, this.MinVolume, this.MaxVolume);
    }

    #endregion

    #region Properties

    /// <summary>
    /// Steps above the minimum
    /// </summary>
    public uint Count { get; }

    /// <summary>
    /// The neutral volume of step 0
    /// </summary>
    public int MinVolume { get; }

    /// <summary>
    /// The neutral volume of the top step
    /// </summary>
    public int MaxVolume { get; }

    /// <summary>
    /// The device scale of the neutral volume
    /// </summary>
    public DeviceScale Scale { get; }

    #endregion
}
