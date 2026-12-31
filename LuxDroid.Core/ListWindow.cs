// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

namespace LuxDroid.Core;

/// <summary>
/// The items a list has read of those of the music server, a page at a time: where they start and where the next page
/// does. The headings the app puts among the rows count for nothing here.
/// </summary>
public sealed class ListWindow
{
    #region Public methods

    /// <summary>
    /// The list reads its items afresh from <paramref name="first"/>
    /// </summary>
    /// <param name="first">The index of the first item</param>
    public void Start(int first)
    {
        this.First = first;
        this.Next = first;
        this.More = false;
    }

    /// <summary>
    /// The next page is being read: no other one is asked meanwhile
    /// </summary>
    public void Ask()
    {
        this.More = false;
    }

    /// <summary>
    /// The next page came
    /// </summary>
    /// <param name="count">The items of the page</param>
    /// <param name="total">The items of the whole list</param>
    public void Add(int count, int total)
    {
        this.Next += count;
        this.More = this.Next < total && count > 0;
    }

    /// <summary>
    /// The next page did not come: it is asked again
    /// </summary>
    public void Fail()
    {
        this.More = true;
    }

    /// <summary>
    /// The page before the first item came
    /// </summary>
    /// <param name="first">The index of its first item</param>
    public void Precede(int first)
    {
        this.First = first;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The index of the first item read
    /// </summary>
    public int First { get; private set; }

    /// <summary>
    /// The index of the first item past those read, where the next page starts
    /// </summary>
    public int Next { get; private set; }

    /// <summary>
    /// The list has a next page to ask for
    /// </summary>
    public bool More { get; private set; }

    #endregion
}
