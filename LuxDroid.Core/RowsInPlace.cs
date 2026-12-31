// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

namespace LuxDroid.Core;

/// <summary>
/// Rows read again, taken in place: the rows that stay are left as they are, so the list keeps where it scrolled
/// </summary>
public static class RowsInPlace
{
    #region Public methods

    /// <summary>
    /// Makes <paramref name="rows"/> the <paramref name="count"/> rows read, replacing only those that changed
    /// </summary>
    /// <typeparam name="T">The rows</typeparam>
    /// <param name="rows">The rows shown</param>
    /// <param name="count">The rows read</param>
    /// <param name="stays">Whether the row shown at a place is still the one of that place</param>
    /// <param name="row">The row read at a place</param>
    public static void Take<T>(IList<T> rows, int count, Func<int, bool> stays, Func<int, T> row)
    {
        for (int at = 0; at < count; at++)
        {
            if (at >= rows.Count)
                rows.Add(row(at));
            else if (!stays(at))
                rows[at] = row(at);
        }
        while (rows.Count > count)
            rows.RemoveAt(rows.Count - 1);
    }

    #endregion
}
