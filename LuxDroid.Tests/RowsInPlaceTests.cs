// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace LuxDroid.Tests;

/// <summary>
/// Rows read again, taken in place
/// </summary>
public class RowsInPlaceTests
{
    #region Public methods

    /// <summary>
    /// The rows become those read, and only the places that changed are touched
    /// </summary>
    /// <param name="read">The rows read, a letter each</param>
    /// <param name="touched">The places touched</param>
    [Theory]
    [InlineData("abcd", new int[0])]
    [InlineData("abxd", new[] { 2 })]
    [InlineData("acd", new[] { 1, 2, 3 })]
    [InlineData("abcdef", new[] { 4, 5 })]
    [InlineData("", new[] { 3, 2, 1, 0 })]
    public void OnlyThePlacesThatChangedAreTouched(string read, int[] touched)
    {
        ObservableCollection<char> rows = new ObservableCollection<char>("abcd");
        List<int> places = [];

        rows.CollectionChanged += (_, change) =>
        {
            Assert.NotEqual(NotifyCollectionChangedAction.Reset, change.Action);
            places.Add(
                change.Action == NotifyCollectionChangedAction.Remove ? change.OldStartingIndex : change.NewStartingIndex);
        };
        RowsInPlace.Take(rows, read.Length, at => rows[at] == read[at], at => read[at]);

        Assert.Equal(read, string.Concat(rows));
        Assert.Equal(touched, places);
    }

    #endregion
}
