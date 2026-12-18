// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Output;
using LuxHPA.Player.Configuration;
using Microsoft.Extensions.Logging;

namespace LuxDroid.Core;

/// <summary>
/// Who sets the level of the running player
/// </summary>
public enum VolumeOwner
{
    /// <summary>
    /// The player, in the steps of the volume keys, on the control of a USB DAC or on the samples
    /// </summary>
    Steps,

    /// <summary>
    /// The music volume of Android, with the player at full scale
    /// </summary>
    Android,

    /// <summary>
    /// Nobody: a USB DAC with no volume control plays at full scale, and the level is set after it, by an analog
    /// control or an amplifier
    /// </summary>
    Fixed,
}

/// <summary>
/// How the player sets its volume
/// </summary>
/// <param name="Mode">How the player applies the volume</param>
/// <param name="Scale">The device scale of the neutral volume of the steps</param>
/// <param name="Owner">Who sets the level</param>
public readonly record struct VolumePlan(VolumeMode Mode, DeviceScale Scale, VolumeOwner Owner)
{
    #region Public methods

    /// <summary>
    /// Who sets the volume of the player on a driver of <paramref name="backend"/>, which the volume keys act on. On a
    /// USB DAC with a volume control the DAC sets the volume, or the player on the samples when
    /// <paramref name="hardwareVolume"/> is off, in the steps of the keys; a USB DAC with no volume control, or none
    /// with a range, is fixed at full scale, and the level is set after it. On a driver of Android the player is fixed
    /// at full scale and the music volume of Android attenuates after it, so that DSD goes out unchanged where the
    /// driver carries it.
    /// </summary>
    /// <param name="backend">The backend of the driver</param>
    /// <param name="readDac">Reads the USB DAC, null when it was not read; called only for the USB driver</param>
    /// <param name="hardwareVolume">Whether the settings ask the DAC to set the volume</param>
    /// <param name="device">The name of the output, for the log</param>
    /// <param name="logger">Where the plan is logged</param>
    /// <returns>How the player sets the volume</returns>
    public static VolumePlan Of(Backend backend, Func<DeviceQuery?> readDac, bool hardwareVolume, string device, ILogger logger)
    {
        DeviceQuery? query;

        if (backend != Backend.AndroidUsb)
        {
            logger.LogInformation("volume: the music volume of Android attenuates {Device}", device);
            return new VolumePlan(VolumeMode.Fixed, VolumeSteps.SoftwareScale, VolumeOwner.Android);
        }
        query = readDac();
        // A DAC that was not read keeps the volume on the samples
        if (query is null)
            return new VolumePlan(VolumeMode.Software, VolumeSteps.SoftwareScale, VolumeOwner.Steps);
        // A control without a range takes no level
        if (!query.HardwareVolume || !query.HardwareVolumeMinDb.HasValue || !query.HardwareVolumeMaxDb.HasValue)
        {
            logger.LogInformation("volume: {Device} has no volume control, fixed at full scale", device);
            return new VolumePlan(VolumeMode.Fixed, VolumeSteps.SoftwareScale, VolumeOwner.Fixed);
        }
        if (!hardwareVolume)
            return new VolumePlan(VolumeMode.Software, VolumeSteps.SoftwareScale, VolumeOwner.Steps);
        return new VolumePlan(
            VolumeMode.Hardware, new DeviceScale(query.HardwareVolumeMinDb.Value, query.HardwareVolumeMaxDb.Value), VolumeOwner.Steps);
    }

    /// <summary>
    /// Sets in <paramref name="config"/> the volume mode of the plan and DSD in <paramref name="dsd"/>, the format the
    /// driver takes, with <paramref name="dsdDelayMs"/> before it
    /// </summary>
    /// <param name="config">The configuration of the embedded player</param>
    /// <param name="dsd">The DSD format of the driver; null for a driver that plays PCM only</param>
    /// <param name="dsdDelayMs">The delay before DSD, in milliseconds</param>
    public void Configure(AppConfig config, DsdFormat? dsd, uint dsdDelayMs)
    {
        config.Volume = this.Mode;
        config.Dop = dsd is not null;
        config.DsdDelayMs = dsd is null ? 0 : dsdDelayMs;
        if (dsd.HasValue)
            config.Android.Bitstream = dsd.Value;
    }

    #endregion
}
