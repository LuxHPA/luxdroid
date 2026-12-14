using LuxDroid.Core;

namespace LuxDroid.Tests;

/// <summary>
/// The scale of the music volume of Android, and its indexes for the neutral volumes
/// </summary>
public class MusicScaleTests
{
    #region Public methods

    /// <summary>
    /// Levels whose maximum is within a dB of 0 dB are kept as levels
    /// </summary>
    [Fact]
    public void LevelsWithTheMaximumNearZeroAreCredible()
    {
        List<double?> levels = [null, -60.0, -30.0, -0.5];
        MusicScale scale = MusicScale.OfLevels(2, levels);

        Assert.True(scale.Credible);
        Assert.Equal(2, scale.First);
        Assert.Same(levels, scale.Levels);
    }

    /// <summary>
    /// Levels whose maximum is far below 0 dB, above 0 dB, or silent, go by position from the same minimum
    /// </summary>
    [Fact]
    public void LevelsWithTheMaximumFarFromZeroGoByPosition()
    {
        MusicScale low = MusicScale.OfLevels(1, [-80.0, -60.0, -40.0]);
        MusicScale high = MusicScale.OfLevels(0, [null, -30.0, 1.0]);
        MusicScale silent = MusicScale.OfLevels(0, [null, null]);

        Assert.False(low.Credible);
        Assert.Equal(1, low.First);
        Assert.Equal([0.0, 1.0, 2.0], low.Levels);
        Assert.False(high.Credible);
        Assert.Equal([0.0, 1.0, 2.0], high.Levels);
        Assert.False(silent.Credible);
        Assert.Equal([0.0, 1.0], silent.Levels);
    }

    /// <summary>
    /// A scale without levels starts at 0 and goes by position
    /// </summary>
    [Fact]
    public void ScaleWithoutLevelsStartsAtZero()
    {
        MusicScale scale = MusicScale.ByPosition(4);

        Assert.Equal(new MusicScale(0, scale.Levels, false), scale);
        Assert.Equal([0.0, 1.0, 2.0, 3.0], scale.Levels);
    }

    /// <summary>
    /// A neutral volume takes the highest index not above it, never the maximum, and silence takes the minimum
    /// </summary>
    [Fact]
    public void VolumeTakesTheHighestIndexNotAboveItBelowTheMaximum()
    {
        MusicScale scale = MusicScale.OfLevels(1, [null, -60.0, -45.0, -30.0, -15.0, 0.0]);

        Assert.Equal(1, scale.IndexOf(null));
        Assert.Equal(3, scale.IndexOf(25));
        Assert.Equal(3, scale.IndexOf(49));
        Assert.Equal(5, scale.IndexOf(75));
        Assert.Equal(5, scale.IndexOf(100));
    }

    /// <summary>
    /// An index takes the neutral volume of its position, within the scale
    /// </summary>
    [Fact]
    public void IndexTakesTheVolumeOfItsPositionWithinTheScale()
    {
        MusicScale scale = MusicScale.OfLevels(1, [null, -60.0, -45.0, -30.0, -15.0, 0.0]);

        Assert.Equal(0, scale.VolumeOf(0));
        Assert.Equal(25, scale.VolumeOf(3));
        Assert.Equal(100, scale.VolumeOf(6));
        Assert.Equal(100, scale.VolumeOf(9));
    }

    /// <summary>
    /// A scale of one index takes that index for any volume
    /// </summary>
    [Fact]
    public void ScaleOfOneIndexTakesIt()
    {
        MusicScale scale = MusicScale.ByPosition(1);

        Assert.Equal(0, scale.IndexOf(100));
        Assert.Equal(0, scale.VolumeOf(5));
    }

    #endregion
}
