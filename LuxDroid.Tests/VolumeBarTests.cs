// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;

namespace LuxDroid.Tests;

/// <summary>
/// The bar of a volume control of the phone
/// </summary>
public class VolumeBarTests
{
    #region Public methods

    /// <summary>
    /// Neighbouring positions with the same level are one position of the bar, at the last of the run
    /// </summary>
    [Fact]
    public void ARunOfTheSameLevelIsOnePositionAtItsEnd()
    {
        VolumeBar bar = VolumeBar.Of([null, -40.0, -40.0, -20.0, 0.0], 2, 4);

        Assert.Equal([2, 4, 5, 6], bar.Indices);
        Assert.Equal([null, -40.0, -20.0, 0.0], bar.Scale);
        Assert.Equal(-40.0, bar.Level);
    }

    /// <summary>
    /// The level set is the one of the position set, taken within the positions of the control
    /// </summary>
    [Fact]
    public void ThePositionSetIsTakenWithinTheControl()
    {
        List<double?> levels = [-30.0, -20.0, -10.0];

        Assert.Equal(-30.0, VolumeBar.Of(levels, 1, 0).Level);
        Assert.Equal(-20.0, VolumeBar.Of(levels, 1, 2).Level);
        Assert.Equal(-10.0, VolumeBar.Of(levels, 1, 9).Level);
    }

    /// <summary>
    /// A position inside a run shows the level of the run
    /// </summary>
    [Fact]
    public void APositionInsideARunShowsItsLevel()
    {
        VolumeBar bar = VolumeBar.Of([-6.0, -6.0, -6.0, 0.0], 0, 1);

        Assert.Equal([2, 3], bar.Indices);
        Assert.Equal(-6.0, bar.Level);
    }

    /// <summary>
    /// A control with one level is a bar of one position
    /// </summary>
    [Fact]
    public void OneLevelIsOnePosition()
    {
        VolumeBar bar = VolumeBar.Of([0.0], 5, 5);

        Assert.Equal([5], bar.Indices);
        Assert.Equal([0.0], bar.Scale);
        Assert.Equal(0.0, bar.Level);
    }

    #endregion
}
