// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;

namespace LuxDroid.Tests;

/// <summary>
/// The neutral volume of the positions of the music volume of Android, and back
/// </summary>
public class MusicVolumesTests
{
    #region Public methods

    /// <summary>
    /// Positions go to neutral volumes in proportion, rounded up, and back
    /// </summary>
    [Fact]
    public void PositionsGoInProportionAndBack()
    {
        int[] volumes = MusicVolumes.Of(15);

        Assert.Equal(16, volumes.Length);
        Assert.Equal(0, volumes[0]);
        Assert.Equal(7, volumes[1]);
        Assert.Equal(20, volumes[3]);
        Assert.Equal(100, volumes[15]);
        for (int position = 0; position < volumes.Length; position++)
            Assert.Equal(position, MusicVolumes.Position(volumes, volumes[position]));
        Assert.Equal(3, MusicVolumes.Position(volumes, 20));
        Assert.Equal(2, MusicVolumes.Position(volumes, 19));
    }

    #endregion
}
