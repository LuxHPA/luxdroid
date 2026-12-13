using LuxDroid.Core;

namespace LuxDroid.Tests;

/// <summary>
/// Where each letter of the strip of a list of the library jumps to
/// </summary>
public class LetterJumpsTests
{
    #region Public methods

    /// <summary>
    /// A letter with items jumps to its first item
    /// </summary>
    [Fact]
    public void ALetterWithItemsJumpsToItsFirstItem()
    {
        int[] offsets = LetterJumps.Of(new LetterOffset[] { new LetterOffset('#', 0), new LetterOffset('A', 3), new LetterOffset('C', 10), new LetterOffset('M', 40) });

        Assert.Equal(0, offsets[LetterJumps.LETTERS.IndexOf('#')]);
        Assert.Equal(3, offsets[LetterJumps.LETTERS.IndexOf('A')]);
        Assert.Equal(10, offsets[LetterJumps.LETTERS.IndexOf('C')]);
        Assert.Equal(40, offsets[LetterJumps.LETTERS.IndexOf('M')]);
    }

    /// <summary>
    /// A letter without items jumps to the next letter with items
    /// </summary>
    [Fact]
    public void ALetterWithoutItemsJumpsToTheNextLetterWithItems()
    {
        int[] offsets = LetterJumps.Of(new LetterOffset[] { new LetterOffset('A', 0), new LetterOffset('C', 10), new LetterOffset('M', 40) });

        Assert.Equal(0, offsets[LetterJumps.LETTERS.IndexOf('#')]);
        Assert.Equal(10, offsets[LetterJumps.LETTERS.IndexOf('B')]);
        Assert.Equal(40, offsets[LetterJumps.LETTERS.IndexOf('D')]);
        Assert.Equal(40, offsets[LetterJumps.LETTERS.IndexOf('L')]);
    }

    /// <summary>
    /// The letters after the last one with items jump to it
    /// </summary>
    [Fact]
    public void TheLettersAfterTheLastJumpToIt()
    {
        int[] offsets = LetterJumps.Of(new LetterOffset[] { new LetterOffset('#', 0), new LetterOffset('B', 7), new LetterOffset('T', 90) });

        Assert.Equal(90, offsets[LetterJumps.LETTERS.IndexOf('U')]);
        Assert.Equal(90, offsets[LetterJumps.LETTERS.IndexOf('Z')]);
    }

    /// <summary>
    /// The strip is divided in equal parts, one per letter
    /// </summary>
    [Fact]
    public void TheStripIsDividedInEqualPartsOnePerLetter()
    {
        double height = LetterJumps.LETTERS.Length * 20.0;

        Assert.Equal(0, LetterJumps.LetterAt(0, height));
        Assert.Equal(0, LetterJumps.LetterAt(19.9, height));
        Assert.Equal(1, LetterJumps.LetterAt(20, height));
        Assert.Equal(LetterJumps.LETTERS.Length - 1, LetterJumps.LetterAt(height - 0.1, height));
        Assert.Equal(0, LetterJumps.LetterAt(-50, height));
        Assert.Equal(LetterJumps.LETTERS.Length - 1, LetterJumps.LetterAt(height + 50, height));
    }

    #endregion
}
