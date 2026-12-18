// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;

namespace LuxDroid.Tests;

/// <summary>
/// The scale of the music volume of Android by position, and its indexes for the neutral volumes
/// </summary>
public class MusicScaleTests
{
    #region Public methods

    /// <summary>
    /// A neutral volume takes the highest index not above it, never the maximum, and silence takes the minimum
    /// </summary>
    [Fact]
    public void VolumeTakesTheHighestIndexNotAboveItBelowTheMaximum()
    {
        MusicScale scale = new MusicScale(0, 15);

        Assert.Equal(0, scale.IndexOf(null));
        Assert.Equal(0, scale.IndexOf(0));
        Assert.Equal(7, scale.IndexOf(50));
        Assert.Equal(3, scale.IndexOf(20));
        Assert.Equal(2, scale.IndexOf(19));
        Assert.Equal(14, scale.IndexOf(100));
    }

    /// <summary>
    /// The indexes count from the minimum of the music volume
    /// </summary>
    [Fact]
    public void IndexesCountFromTheMinimum()
    {
        MusicScale scale = new MusicScale(1, 5);

        Assert.Equal(1, scale.IndexOf(null));
        Assert.Equal(2, scale.IndexOf(39));
        Assert.Equal(3, scale.IndexOf(40));
        Assert.Equal(5, scale.IndexOf(100));
    }

    /// <summary>
    /// An index takes the neutral volume of its position, within the scale
    /// </summary>
    [Fact]
    public void IndexTakesTheVolumeOfItsPositionWithinTheScale()
    {
        MusicScale scale = new MusicScale(1, 5);

        Assert.Equal(0, scale.VolumeOf(0));
        Assert.Equal(0, scale.VolumeOf(1));
        Assert.Equal(40, scale.VolumeOf(3));
        Assert.Equal(100, scale.VolumeOf(6));
        Assert.Equal(100, scale.VolumeOf(9));
    }

    /// <summary>
    /// A scale of one index takes that index for any volume
    /// </summary>
    [Fact]
    public void ScaleOfOneIndexTakesIt()
    {
        MusicScale scale = new MusicScale(0, 0);

        Assert.Equal(0, scale.IndexOf(100));
        Assert.Equal(0, scale.VolumeOf(5));
    }

    #endregion
}
