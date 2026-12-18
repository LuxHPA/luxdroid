// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using LuxHPA.Protocol;

namespace LuxDroid.Tests;

/// <summary>
/// The steps of the volume keys on the neutral volume, and the levels of the neutral volume on the device scale
/// </summary>
public class VolumeStepsTests
{
    #region Public methods

    /// <summary>
    /// The bottom of the volume of the music server is the minimum of the DAC
    /// </summary>
    [Fact]
    public void TheBottomOfTheMusicServerIsTheMinimumOfTheDac()
    {
        // The V20 reads back -97 dB to 0 dB: the device scale stops at the lowest level a gain tells apart from mute
        VolumeSteps steps = new VolumeSteps(15, 0, 100, new DeviceScale(-97.0, 0.0));

        Assert.Equal(VolumeSteps.GAIN_FLOOR_DB, steps.BottomDb);
        Assert.Equal(0u, steps.Nearest(0));
        Assert.Equal(VolumeSteps.GAIN_FLOOR_DB, steps.Db(0));
        Assert.Equal(1, steps.Gain(0));
        Assert.Equal(0, steps.VolumeOf(-97.0));
        Assert.Equal(0, steps.VolumeOf(VolumeSteps.GAIN_FLOOR_DB));
        Assert.Equal(0, steps.VolumeOf(double.NegativeInfinity));
        Assert.Equal(ProtocolLimits.UnityGainQ16_16, steps.Gain(ProtocolLimits.MaxVolume));
    }

    /// <summary>
    /// Every step goes to its neutral volume and back
    /// </summary>
    /// <param name="min">The neutral volume of step 0</param>
    /// <param name="max">The neutral volume of the top step</param>
    [Theory]
    [InlineData(0, 100)]
    [InlineData(20, 80)]
    public void EveryStepGoesToItsNeutralVolumeAndBack(int min, int max)
    {
        VolumeSteps steps = new VolumeSteps(15, min, max, new DeviceScale(-97.0, 0.0));

        Assert.Equal(min, steps.Volume(0));
        Assert.Equal(max, steps.Volume(15));
        Assert.Equal(max, steps.Volume(20));
        for (uint step = 0; step <= 15; step++)
        {
            Assert.Equal(step, steps.Nearest(steps.Volume(step)));
            if (step > 0)
                Assert.True(steps.Volume(step) > steps.Volume(step - 1));
        }
    }

    /// <summary>
    /// A neutral volume takes the nearest step within the minimum and the maximum
    /// </summary>
    [Fact]
    public void ANeutralVolumeTakesTheNearestStepWithinTheMinimumAndTheMaximum()
    {
        VolumeSteps steps = new VolumeSteps(15, 20, 80, new DeviceScale(-97.0, 0.0));

        Assert.Equal(0u, steps.Nearest(0));
        Assert.Equal(0u, steps.Nearest(21));
        Assert.Equal(1u, steps.Nearest(23));
        Assert.Equal(15u, steps.Nearest(100));
        Assert.Equal(0u, new VolumeSteps(15, 50, 50, new DeviceScale(-97.0, 0.0)).Nearest(70));
    }

    /// <summary>
    /// A volume key goes to the first step past the volume held
    /// </summary>
    [Fact]
    public void AKeyGoesToTheFirstStepPastTheVolumeHeld()
    {
        VolumeSteps steps = new VolumeSteps(15, 0, 100, new DeviceScale(-97.0, 0.0));

        Assert.Equal(3u, steps.Past(steps.Volume(2), 1));
        Assert.Equal(1u, steps.Past(steps.Volume(2), -1));
        Assert.Equal(3u, steps.Past(15, 1));
        Assert.Equal(2u, steps.Past(15, -1));
        Assert.Null(steps.Past(100, 1));
        Assert.Null(steps.Past(0, -1));
    }

    /// <summary>
    /// Every neutral volume goes to its level and back
    /// </summary>
    /// <param name="bottom">The level of neutral volume 0 in dB</param>
    /// <param name="top">The level of the top neutral volume in dB</param>
    [Theory]
    [InlineData(-97.0, 0.0)]
    [InlineData(ProtocolLimits.SoftwareVolumeMinDb, 0.0)]
    [InlineData(-80.5, -2.0)]
    public void EveryNeutralVolumeGoesToItsLevelAndBack(double bottom, double top)
    {
        VolumeSteps steps = new VolumeSteps(15, 0, 100, new DeviceScale(bottom, top));

        for (int volume = 0; volume <= ProtocolLimits.MaxVolume; volume++)
            Assert.Equal(volume, steps.VolumeOf(steps.Db(volume)));
    }

    /// <summary>
    /// The software scale runs from its minimum to unity
    /// </summary>
    [Fact]
    public void TheSoftwareScaleRunsFromItsMinimumToUnity()
    {
        VolumeSteps steps = new VolumeSteps(15, 0, 100, VolumeSteps.SoftwareScale);

        Assert.Equal(ProtocolLimits.SoftwareVolumeMinDb, steps.Db(0));
        Assert.Equal(-24.0, steps.Db(steps.Volume(9)));
        Assert.Equal(0.0, steps.Db(steps.Volume(15)));
        Assert.Equal(65, steps.Gain(0));
    }

    /// <summary>
    /// The settings and the scale stay within their limits
    /// </summary>
    [Fact]
    public void TheSettingsAndTheScaleStayWithinTheirLimits()
    {
        VolumeSteps steps = new VolumeSteps(0, 90, 40, new DeviceScale(-120.0, 6.0));

        Assert.Equal(1u, steps.Count);
        Assert.Equal(90, steps.MinVolume);
        Assert.Equal(90, steps.MaxVolume);
        Assert.Equal(VolumeSteps.GAIN_FLOOR_DB, steps.BottomDb);
        Assert.Equal(0.0, steps.TopDb);
        Assert.Equal(ProtocolLimits.MaxVolume, new VolumeSteps(15, 0, 100, new DeviceScale(-20.0, -20.0)).VolumeOf(-30.0));
    }

    /// <summary>
    /// A volume of the music server is capped within the steps, and a fixed level passes the cap
    /// </summary>
    [Fact]
    public void AMusicServerVolumeIsCappedWithinTheStepsButAFixedLevelPassesTheCap()
    {
        VolumeSteps steps = new VolumeSteps(15, 20, 80, new DeviceScale(-97.0, 0.0));

        Assert.Equal(80, steps.Held(100, false));
        Assert.Equal(20, steps.Held(5, false));
        Assert.Equal(50, steps.Held(50, false));
        Assert.Equal(100, steps.Held(100, true));
    }

    #endregion
}
