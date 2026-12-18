// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

namespace LuxDroid.Core;

/// <summary>
/// The row a drag moved in a list
/// </summary>
public static class Reorder
{
    #region Public methods

    /// <summary>
    /// The index before the drag of the row the drag moved: the one without which the order is the same as
    /// before; -1 when none moved
    /// </summary>
    /// <param name="before">The rows before the drag</param>
    /// <param name="after">The rows after the drag</param>
    /// <typeparam name="T">The rows</typeparam>
    /// <returns>The index</returns>
    public static int Moved<T>(IReadOnlyList<T> before, IList<T> after) where T : class
    {
        for (int index = 0; index < before.Count; index++)
        {
            T row = before[index];
            if (after.IndexOf(row) != index && before.Where((_, other) => other != index).SequenceEqual(after.Where(item => item != row)))
                return index;
        }
        return -1;
    }

    #endregion
}
