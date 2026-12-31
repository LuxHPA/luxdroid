// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using LuxHPA.Output;
using LuxHPA.Player.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace LuxDroid.Tests;

/// <summary>
/// How the player of a driver sets its volume and which DSD it declares to LuxDSP: the DSD format the settings pick
/// among the formats of the driver, the volume plan of the driver and the configuration of the embedded player
/// </summary>
public class VolumePlanTests
{
    #region Public methods

    /// <summary>
    /// The built-in DAC of a player that takes native DSD declares it, at full scale under the music volume of
    /// Android
    /// </summary>
    [Fact]
    public void BuiltInDacWithNativeDsdDeclaresIt()
    {
        AppConfig config = Configured(Backend.AndroidBuiltInDac, [DsdFormat.U8], () => null);

        Assert.True(config.DeclaresDsd);
        Assert.Equal(DsdFormat.U8, config.Android.Bitstream);
        Assert.Equal(VolumeMode.Fixed, config.Volume);
    }

    /// <summary>
    /// The built-in DAC that carries DoP declares DSD as DoP
    /// </summary>
    [Fact]
    public void BuiltInDacWithDopDeclaresIt()
    {
        AppConfig config = Configured(Backend.AndroidBuiltInDac, [DsdFormat.DopS32LeftLe], () => null);

        Assert.True(config.DeclaresDsd);
        Assert.Equal(DsdFormat.DopS32LeftLe, config.Android.Bitstream);
    }

    /// <summary>
    /// The built-in DAC that carries no DSD declares none: LuxDSP converts DSD to PCM
    /// </summary>
    [Fact]
    public void BuiltInDacWithoutDsdDeclaresNone()
    {
        AppConfig config = Configured(Backend.AndroidBuiltInDac, [], () => null);

        Assert.False(config.Dop);
        Assert.False(config.DeclaresDsd);
        Assert.Equal(0u, config.DsdDelayMs);
    }

    /// <summary>
    /// A driver of Android without DSD formats declares none, and the music volume of Android attenuates
    /// </summary>
    [Fact]
    public void AndroidDriverWithoutDsdDeclaresNone()
    {
        VolumePlan plan = VolumePlan.Of(Backend.AndroidAAudioShared, () => null, true, "output", NullLogger.Instance);
        AppConfig config = Configured(Backend.AndroidAAudioShared, [], () => null);

        Assert.Equal(new VolumePlan(VolumeMode.Fixed, DeviceScale.Software, VolumeOwner.Android), plan);
        Assert.False(config.DeclaresDsd);
    }

    /// <summary>
    /// A USB DAC declares DSD with its volume control, or with none, and not with the volume on the samples
    /// </summary>
    [Fact]
    public void UsbDacDeclaresDsdUnlessTheSamplesCarryTheVolume()
    {
        DeviceQuery control = new DeviceQuery(null, null, [], true, -60.0, 0.0);
        DeviceQuery noControl = new DeviceQuery(null, null, [], false, null, null);

        Assert.Equal(
            new VolumePlan(VolumeMode.Hardware, new DeviceScale(-60.0, 0.0), VolumeOwner.Steps),
            VolumePlan.Of(Backend.AndroidUsb, () => control, true, "output", NullLogger.Instance));
        Assert.True(Configured(Backend.AndroidUsb, [DsdFormat.DopS32LeftLe], () => control).DeclaresDsd);
        Assert.Equal(
            new VolumePlan(VolumeMode.Fixed, DeviceScale.Software, VolumeOwner.Fixed),
            VolumePlan.Of(Backend.AndroidUsb, () => noControl, true, "output", NullLogger.Instance));
        Assert.True(Configured(Backend.AndroidUsb, [DsdFormat.DopS32LeftLe], () => noControl).DeclaresDsd);
        Assert.Equal(
            new VolumePlan(VolumeMode.Software, DeviceScale.Software, VolumeOwner.Steps),
            VolumePlan.Of(Backend.AndroidUsb, () => control, false, "output", NullLogger.Instance));
        Assert.False(
            Configured(Backend.AndroidUsb, [DsdFormat.DopS32LeftLe], () => control, hardwareVolume: false).DeclaresDsd);
        Assert.Equal(
            new VolumePlan(VolumeMode.Software, DeviceScale.Software, VolumeOwner.Steps),
            VolumePlan.Of(Backend.AndroidUsb, () => null, true, "output", NullLogger.Instance));
        Assert.False(Configured(Backend.AndroidUsb, [DsdFormat.DopS32LeftLe], () => null).DeclaresDsd);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The configuration of the embedded player on a driver of <paramref name="backend"/> that plays the DSD
    /// <paramref name="formats"/>, with DoP preferred
    /// </summary>
    /// <param name="backend">The backend of the driver</param>
    /// <param name="formats">The DSD formats of the driver</param>
    /// <param name="readDac">Reads the USB DAC</param>
    /// <param name="hardwareVolume">Whether the settings ask the DAC to set the volume</param>
    /// <returns>The configuration</returns>
    private static AppConfig Configured(
        Backend backend, IReadOnlyList<DsdFormat> formats, Func<DeviceQuery?> readDac, bool hardwareVolume = true)
    {
        AppConfig config = new AppConfig { Output = OutputTarget.Android };

        VolumePlan.Of(backend, readDac, hardwareVolume, "output", NullLogger.Instance)
            .Configure(config, DsdChoice.Pick(formats, preferDop: true), 50);
        return config;
    }

    #endregion
}
