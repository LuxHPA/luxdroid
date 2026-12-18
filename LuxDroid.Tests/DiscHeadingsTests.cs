// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;

namespace LuxDroid.Tests;

/// <summary>
/// The headings of the discs of an album read a page at a time
/// </summary>
public class DiscHeadingsTests
{
    #region Public methods

    /// <summary>
    /// An album of one disc has no headings
    /// </summary>
    [Fact]
    public void AnAlbumOfOneDiscHasNoHeadings()
    {
        DiscHeadings headings = new DiscHeadings();
        List<int?> discs = [1, 1, 1];

        headings.Start(discs);

        Assert.Equal([false, false, false], Heads(headings, discs));
    }

    /// <summary>
    /// An album of more discs has the heading of each disc before its first track
    /// </summary>
    [Fact]
    public void AnAlbumOfMoreDiscsHasAHeadingPerDisc()
    {
        DiscHeadings headings = new DiscHeadings();
        List<int?> discs = [1, 1, 2, 2, 3];

        headings.Start(discs);

        Assert.Equal([true, false, true, false, true], Heads(headings, discs));
    }

    /// <summary>
    /// An album whose first track is on a disc past the first has the heading of that disc
    /// </summary>
    [Fact]
    public void AnAlbumStartingPastTheFirstDiscHasItsHeading()
    {
        DiscHeadings headings = new DiscHeadings();
        List<int?> discs = [2, 2];

        headings.Start(discs);

        Assert.Equal([true, false], Heads(headings, discs));
    }

    /// <summary>
    /// A track without a disc has no heading, and the next one of the same disc as before has none either
    /// </summary>
    [Fact]
    public void ATrackWithoutADiscHasNoHeading()
    {
        DiscHeadings headings = new DiscHeadings();
        List<int?> discs = [1, null, 1, 2];

        headings.Start(discs);

        Assert.Equal([true, false, false, true], Heads(headings, discs));
    }

    /// <summary>
    /// A page after the first goes on from the disc of the page before, and a new start begins again
    /// </summary>
    [Fact]
    public void ThePagesAfterTheFirstGoOnFromThePageBefore()
    {
        DiscHeadings headings = new DiscHeadings();
        List<int?> first = [1, 2];
        List<int?> second = [2, 3];

        headings.Start(first);
        Assert.Equal([true, true], Heads(headings, first));
        Assert.Equal([false, true], Heads(headings, second));

        headings.Start(first);
        Assert.Equal([true, true], Heads(headings, first));
    }

    /// <summary>
    /// An empty first page shows no headings on the pages after it
    /// </summary>
    [Fact]
    public void AnEmptyFirstPageShowsNoHeadings()
    {
        DiscHeadings headings = new DiscHeadings();

        headings.Start([]);

        Assert.False(headings.Heads(2));
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Whether each track of a page has the heading of its disc, in the order of the page
    /// </summary>
    /// <param name="headings">The headings of the album</param>
    /// <param name="discs">The disc of each track of the page</param>
    /// <returns>Whether each track has the heading</returns>
    private static List<bool> Heads(DiscHeadings headings, List<int?> discs)
    {
        List<bool> heads = new List<bool>();

        foreach (int? disc in discs)
            heads.Add(headings.Heads(disc));
        return heads;
    }

    #endregion
}
