// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using LuxHPA.Output;
using LuxHPA.Player.Configuration;
using LuxHPA.Protocol;
using Microsoft.Extensions.Logging.Abstractions;

namespace LuxDroid.Tests;

/// <summary>
/// The volume of the running player: where it starts, what the keys, the pages, the DAC and the music server change
/// </summary>
public class PlayerVolumeTests
{
    #region Constants

    /// <summary>
    /// The neutral volume of the lowest step
    /// </summary>
    private const int MIN = 20;

    /// <summary>
    /// The neutral volume of the top step
    /// </summary>
    private const int MAX = 80;

    /// <summary>
    /// The steps above the minimum, five neutral volumes apart
    /// </summary>
    private const int COUNT = 12;

    /// <summary>
    /// A gain between silence and unity, which the player takes as not muted
    /// </summary>
    private const int GAIN = ProtocolLimits.UnityGainQ16_16 / 2;

    #endregion

    #region Public methods

    /// <summary>
    /// The player that sets the level starts at the lowest step, aligned to the music server as well
    /// </summary>
    /// <param name="align">The steps align to the volume of the music server</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThePlayerStartsAtTheLowestStep(bool align)
    {
        PlayerVolume volume = Volume(VolumeOwner.Steps, align);

        Assert.Equal(0u, volume.Step);
        Assert.Equal(MIN, volume.Held);
        Assert.False(volume.Muted);
    }

    /// <summary>
    /// The keys move one step at a time and stop at the minimum and at the maximum
    /// </summary>
    [Fact]
    public void TheKeysStopAtTheMinimumAndAtTheMaximum()
    {
        PlayerVolume volume = Volume(VolumeOwner.Steps, false);

        Assert.Equal(0u, volume.Adjust(-1));
        Assert.Equal(1u, volume.Adjust(1));
        Assert.Equal(25, volume.Held);
        volume.Set(COUNT + 5);
        Assert.Equal(MAX, volume.Held);
        Assert.Equal((uint)COUNT, volume.Adjust(1));
        Assert.Equal(MAX, volume.Held);
    }

    /// <summary>
    /// The keys go on from the volume the music server asked for, away from its nearest step
    /// </summary>
    [Fact]
    public void TheKeysGoOnFromTheVolumeOfTheMusicServer()
    {
        PlayerVolume volume = Volume(VolumeOwner.Steps, true);

        volume.MusicServerAsked(GAIN, GAIN, 43, false);
        Assert.Equal(43, volume.Held);
        Assert.Equal(5u, volume.Step);

        Assert.Equal(5u, volume.Adjust(1));
        Assert.Equal(45, volume.Held);
        volume.MusicServerAsked(GAIN, GAIN, 43, false);
        Assert.Equal(4u, volume.Adjust(-1));
        Assert.Equal(40, volume.Held);
    }

    /// <summary>
    /// A volume of the music server, at a fixed output level as well, stays within the minimum and the maximum of the
    /// app
    /// </summary>
    /// <param name="asked">The neutral volume the music server asks for</param>
    /// <param name="levelFixed">The music server holds the output level fixed</param>
    /// <param name="held">The neutral volume the player holds</param>
    [Theory]
    [InlineData(5, false, MIN)]
    [InlineData(50, false, 50)]
    [InlineData(100, false, MAX)]
    [InlineData(100, true, MAX)]
    public void AVolumeOfTheMusicServerStaysWithinTheLimits(int asked, bool levelFixed, int held)
    {
        PlayerVolume volume = Volume(VolumeOwner.Steps, true);
        uint? followed = null;

        volume.Followed += step => followed = step;
        volume.MusicServerAsked(ProtocolLimits.UnityGainQ16_16, ProtocolLimits.UnityGainQ16_16, asked, levelFixed);

        Assert.Equal(held, volume.Held);
        Assert.Equal(volume.Step, followed);
    }

    /// <summary>
    /// Gain 0 of the music server mutes the player at its step, and the volume after it unmutes
    /// </summary>
    [Fact]
    public void GainZeroOfTheMusicServerMutes()
    {
        PlayerVolume volume = Volume(VolumeOwner.Steps, true);

        volume.Set(4);
        volume.MusicServerAsked(0, 0, 0, false);
        Assert.True(volume.Muted);
        Assert.Equal(4u, volume.Step);

        volume.MusicServerAsked(GAIN, GAIN, 50, false);
        Assert.False(volume.Muted);
        Assert.Equal(50, volume.Held);
    }

    /// <summary>
    /// The page mutes and unmutes the player at the volume it holds, and a key unmutes it
    /// </summary>
    [Fact]
    public void ThePageMutesAtTheVolumeHeld()
    {
        PlayerVolume volume = Volume(VolumeOwner.Steps, true);

        volume.MusicServerAsked(GAIN, GAIN, 43, false);
        volume.Mute(true);
        Assert.True(volume.Muted);
        Assert.Equal(43, volume.Held);
        volume.Mute(false);
        Assert.False(volume.Muted);
        Assert.Equal(43, volume.Held);

        volume.Mute(true);
        volume.Adjust(-1);
        Assert.False(volume.Muted);
        Assert.Equal(40, volume.Held);
    }

    /// <summary>
    /// The keys of a DAC move the volume held, and a control that reads no level leaves the step
    /// </summary>
    [Fact]
    public void TheKeysOfTheDacMoveTheVolumeHeld()
    {
        PlayerVolume volume = Volume(VolumeOwner.Steps, false);

        volume.DeviceChanged(Followed(LevelKind.Decibels, -4800));
        Assert.Equal(50, volume.Held);
        Assert.Equal(6u, volume.Step);

        volume.DeviceChanged(Followed(LevelKind.None, 0));
        Assert.Equal(6u, volume.Step);
        Assert.Equal(50, volume.Held);
    }

    /// <summary>
    /// Where Android attenuates the player keeps no step, and the volume of the music server goes to the music volume
    /// </summary>
    [Fact]
    public void WhereAndroidAttenuatesTheVolumeGoesToTheMusicVolume()
    {
        PlayerVolume volume = Volume(VolumeOwner.Android, true);
        List<int?> asked = [];

        volume.MusicAsked += asked.Add;
        volume.MusicServerAsked(GAIN, GAIN, 30, false);
        volume.MusicServerAsked(0, 0, 0, false);

        Assert.Null(volume.Step);
        Assert.Equal([30, null], asked);
    }

    /// <summary>
    /// A fixed volume takes nothing from the keys, the page and the music server
    /// </summary>
    [Fact]
    public void AFixedVolumeStaysAtFullScale()
    {
        PlayerVolume volume = Volume(VolumeOwner.Fixed, true);
        int changes = 0;

        volume.Changed += () => changes++;
        volume.MusicAsked += _ => changes++;
        volume.Key(3);
        volume.Set(3);
        volume.Adjust(-1);
        volume.MusicServerAsked(0, 0, 0, false);

        Assert.True(volume.Fixed);
        Assert.Null(volume.Step);
        Assert.Equal(0, changes);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The volume of a player on a DAC from -96 dB to 0 dB
    /// </summary>
    /// <param name="owner">Who sets the level</param>
    /// <param name="align">The steps align to the volume of the music server</param>
    /// <returns>The volume</returns>
    private static PlayerVolume Volume(VolumeOwner owner, bool align)
    {
        DeviceScale scale = new DeviceScale(VolumeSteps.GAIN_FLOOR_DB, 0.0);

        return new PlayerVolume(
            new VolumeSteps(COUNT, MIN, MAX, scale), new VolumePlan(VolumeMode.Hardware, scale, owner), align,
            NullLogger.Instance);
    }

    /// <summary>
    /// The level a control of the DAC took on its own
    /// </summary>
    /// <param name="kind">What the control reads</param>
    /// <param name="level">The level in hundredths of a dB</param>
    /// <returns>The level</returns>
    private static FollowedVolume Followed(LevelKind kind, int level)
    {
        return new FollowedVolume(new HardwareLevel(kind, level, level, -9600, 0, false), 0, 0, -9600, 0);
    }

    #endregion
}
