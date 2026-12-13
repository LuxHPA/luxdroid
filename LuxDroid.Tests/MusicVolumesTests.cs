using LuxDroid.Core;

namespace LuxDroid.Tests;

/// <summary>
/// The neutral volume of the positions of the music volume of Android, and back
/// </summary>
public class MusicVolumesTests
{
    #region Public methods

    /// <summary>
    /// Credible levels go linear in dB from the lowest to the highest
    /// </summary>
    [Fact]
    public void CredibleLevelsGoLinearInDbFromTheLowestToTheHighest()
    {
        List<double?> levels = [null, -60.0, -45.0, -30.0, -15.0, 0.0];
        int[] volumes = MusicVolumes.Of(levels, credible: true);

        Assert.Equal([0, 0, 25, 50, 75, 100], volumes);
        for (int position = 1; position < levels.Count; position++)
            Assert.Equal(position, MusicVolumes.Position(volumes, volumes[position]));
        // Never above the volume asked for
        Assert.Equal(2, MusicVolumes.Position(volumes, 49));
    }

    /// <summary>
    /// Positions go to neutral volumes in proportion, and back
    /// </summary>
    [Fact]
    public void PositionsGoInProportionAndBack()
    {
        List<double?> positions = Enumerable.Range(0, 16).Select(position => (double?)position).ToList();
        int[] volumes = MusicVolumes.Of(positions, credible: false);

        Assert.Equal(0, volumes[0]);
        Assert.Equal(20, volumes[3]);
        Assert.Equal(100, volumes[15]);
        for (int position = 0; position < positions.Count; position++)
            Assert.Equal(position, MusicVolumes.Position(volumes, volumes[position]));
        Assert.Equal(3, MusicVolumes.Position(volumes, 20));
        Assert.Equal(2, MusicVolumes.Position(volumes, 19));
    }

    /// <summary>
    /// Credible levels that span no range go by position
    /// </summary>
    [Fact]
    public void CredibleLevelsWithoutARangeGoByPosition()
    {
        Assert.Equal([0, 100], MusicVolumes.Of([null, 0.0], credible: true));
    }

    #endregion
}
