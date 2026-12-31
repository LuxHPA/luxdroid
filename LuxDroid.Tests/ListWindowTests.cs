// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;

namespace LuxDroid.Tests;

/// <summary>
/// The items a list has read, and where its next page starts
/// </summary>
public class ListWindowTests
{
    #region Public methods

    /// <summary>
    /// Pages of items follow each other up to the last one, from the first item or from the one of a letter
    /// </summary>
    /// <param name="first">The index of the first item read</param>
    [Theory]
    [InlineData(0)]
    [InlineData(40)]
    public void ThePagesFollowEachOtherUpToTheLastOne(int first)
    {
        ListWindow window = new ListWindow();

        window.Start(first);
        window.Add(100, first + 150);
        Assert.Equal(first + 100, window.Next);
        Assert.True(window.More);

        window.Ask();
        Assert.False(window.More);
        window.Add(50, first + 150);
        Assert.False(window.More);
        Assert.Equal(first, window.First);
    }

    /// <summary>
    /// The page before the first item leaves the next page where it was
    /// </summary>
    [Fact]
    public void ThePageBeforeLeavesTheNextOne()
    {
        ListWindow window = new ListWindow();

        window.Start(120);
        window.Add(100, 300);
        window.Precede(20);

        Assert.Equal(20, window.First);
        Assert.Equal(220, window.Next);
        Assert.True(window.More);
    }

    /// <summary>
    /// A next page that did not come is asked again from the same item, and an empty one ends the list
    /// </summary>
    [Fact]
    public void ANextPageThatDidNotComeIsAskedAgain()
    {
        ListWindow window = new ListWindow();

        window.Start(0);
        window.Add(100, 200);
        window.Ask();
        window.Fail();
        Assert.True(window.More);
        Assert.Equal(100, window.Next);

        window.Ask();
        window.Add(0, 200);
        Assert.False(window.More);
    }

    #endregion
}
