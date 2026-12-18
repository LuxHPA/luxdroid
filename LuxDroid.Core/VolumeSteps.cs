// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Protocol;

namespace LuxDroid.Core;

/// <summary>
/// The levels of a device scale in dB: at neutral volume 0 and at the top neutral volume
/// </summary>
/// <param name="Bottom">The level of neutral volume 0, in dB</param>
/// <param name="Top">The level of the top neutral volume, in dB</param>
public readonly record struct DeviceScale(double Bottom, double Top);

/// <summary>
/// The steps of the volume keys on the neutral volume, 0 to <see cref="ProtocolLimits.MaxVolume"/>: step 0 is the
/// minimum, step <see cref="Count"/> the maximum. A neutral volume stands for a level on the device scale, linear in dB
/// from <see cref="BottomDb"/> at 0 to <see cref="TopDb"/> at <see cref="ProtocolLimits.MaxVolume"/>, which a USB DAC
/// applies on its Feature Unit, the player on the samples otherwise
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
    /// scale of <paramref name="scale"/>: the range of the Feature Unit, or <see cref="SoftwareScale"/> for the player on
    /// the samples. The scale goes down to <see cref="GAIN_FLOOR_DB"/> at most and up to 0 dB at most
    /// </summary>
    /// <param name="count">Steps above the minimum; at least one</param>
    /// <param name="minVolume">The neutral volume of step 0</param>
    /// <param name="maxVolume">The neutral volume of the top step</param>
    /// <param name="scale">The levels of the device scale in dB, at neutral 0 and at its top</param>
    public VolumeSteps(uint count, int minVolume, int maxVolume, DeviceScale scale)
    {
        this.Count = Math.Max(count, 1);
        this.MinVolume = Math.Clamp(minVolume, 0, ProtocolLimits.MaxVolume);
        this.MaxVolume = Math.Clamp(maxVolume, this.MinVolume, ProtocolLimits.MaxVolume);
        this.TopDb = Math.Min(scale.Top, 0.0);
        this.BottomDb = Math.Min(Math.Max(scale.Bottom, GAIN_FLOOR_DB), this.TopDb);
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
    /// The level of the neutral <paramref name="volume"/> on the device scale
    /// </summary>
    /// <param name="volume">The neutral volume, 0 to <see cref="ProtocolLimits.MaxVolume"/></param>
    /// <returns>The level in dB</returns>
    public double Db(int volume)
    {
        return this.BottomDb + volume * (this.TopDb - this.BottomDb) / ProtocolLimits.MaxVolume;
    }

    /// <summary>
    /// The neutral volume the player plays at for the neutral <paramref name="volume"/> of the music server: capped
    /// within <see cref="MinVolume"/> and <see cref="MaxVolume"/>, or as it is at the output level the music server holds
    /// fixed
    /// </summary>
    /// <param name="volume">The neutral volume of the music server, 0 to <see cref="ProtocolLimits.MaxVolume"/></param>
    /// <param name="levelFixed">The music server holds the output level fixed</param>
    /// <returns>The neutral volume played</returns>
    public int Held(int volume, bool levelFixed)
    {
        return levelFixed ? volume : Math.Clamp(volume, this.MinVolume, this.MaxVolume);
    }

    /// <summary>
    /// The 16.16 fixed point gain of the neutral <paramref name="volume"/> on the device scale, rounded down: never above
    /// its level
    /// </summary>
    /// <param name="volume">The neutral volume, 0 to <see cref="ProtocolLimits.MaxVolume"/></param>
    /// <returns>The gain</returns>
    public int Gain(int volume)
    {
        return (int)Math.Floor(Math.Pow(10.0, this.Db(volume) / 20.0) * ProtocolLimits.UnityGainQ16_16);
    }

    /// <summary>
    /// The neutral volume of <paramref name="db"/> on the device scale: where it lies between its bottom and its top,
    /// rounded, within 0 and <see cref="ProtocolLimits.MaxVolume"/>. Minus infinity is 0; on a scale of a single level
    /// any other level is the top
    /// </summary>
    /// <param name="db">The level in dB</param>
    /// <returns>The neutral volume</returns>
    public int VolumeOf(double db)
    {
        double volume;

        if (double.IsNegativeInfinity(db))
            return 0;
        if (this.TopDb <= this.BottomDb)
            return ProtocolLimits.MaxVolume;
        volume = Math.Round((db - this.BottomDb) / (this.TopDb - this.BottomDb) * ProtocolLimits.MaxVolume, MidpointRounding.AwayFromZero);
        return (int)Math.Clamp(volume, 0, ProtocolLimits.MaxVolume);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The device scale of the player on the samples, from <see cref="ProtocolLimits.SoftwareVolumeMinDb"/> to 0 dB
    /// </summary>
    public static DeviceScale SoftwareScale => new DeviceScale(ProtocolLimits.SoftwareVolumeMinDb, 0.0);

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
    /// The level of neutral volume 0 on the device scale, in dB
    /// </summary>
    public double BottomDb { get; }

    /// <summary>
    /// The level of the top neutral volume on the device scale, in dB
    /// </summary>
    public double TopDb { get; }

    #endregion
}
