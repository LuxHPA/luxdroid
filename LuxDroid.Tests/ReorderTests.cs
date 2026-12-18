// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;

namespace LuxDroid.Tests;

/// <summary>
/// The row a drag moved in a list
/// </summary>
public class ReorderTests
{
    #region Public methods

    /// <summary>
    /// A row dragged down is found at its index before the drag
    /// </summary>
    [Fact]
    public void ARowDraggedDownIsFound()
    {
        List<string> before = ["a", "b", "c", "d"];
        List<string> after = [before[1], before[2], before[0], before[3]];

        Assert.Equal(0, Reorder.Moved(before, after));
    }

    /// <summary>
    /// A row dragged up is found at its index before the drag
    /// </summary>
    [Fact]
    public void ARowDraggedUpIsFound()
    {
        List<string> before = ["a", "b", "c", "d"];
        List<string> after = [before[0], before[3], before[1], before[2]];

        Assert.Equal(3, Reorder.Moved(before, after));
    }

    /// <summary>
    /// A row dragged next to its neighbour is the first of the two whose removal leaves the order unchanged
    /// </summary>
    [Fact]
    public void ASwapOfNeighboursFindsTheFirstOfThem()
    {
        List<string> before = ["a", "b", "c"];
        List<string> after = [before[1], before[0], before[2]];

        Assert.Equal(0, Reorder.Moved(before, after));
    }

    /// <summary>
    /// The same order has no row moved
    /// </summary>
    [Fact]
    public void TheSameOrderHasNoRowMoved()
    {
        List<string> before = ["a", "b", "c"];
        List<string> after = [.. before];

        Assert.Equal(-1, Reorder.Moved(before, after));
    }

    #endregion
}
