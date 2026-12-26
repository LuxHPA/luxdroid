// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Api;
using LuxHPA.Api.Presentation;

namespace LuxDroid.Pages.Music;

/// <summary>
/// The order of a list of the library: the orders the music server sorts it by and the one chosen, which the phone
/// keeps for the list. An order kept that the music server does not offer gives way to the first one.
/// </summary>
public sealed class SortChoice
{
    #region Constants

    /// <summary>
    /// The start of the preference that keeps the order of a list
    /// </summary>
    private const string KEY_PREFIX = "librarySort.";

    #endregion

    #region Class fields

    /// <summary>
    /// The preferences of the app
    /// </summary>
    private readonly IPreferences _preferences;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the choice of a list
    /// </summary>
    /// <param name="preferences">The preferences of the app</param>
    /// <param name="list">The list, as the API names it</param>
    /// <param name="tools">What the music server offers for the list</param>
    public SortChoice(IPreferences preferences, string list, LibraryTools tools)
    {
        this._preferences = preferences;
        this.List = list;
        this.Offered = tools.Sorts;
        this.Current = tools.Sort(preferences.Get<string?>(KEY_PREFIX + list, null));
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Chooses <paramref name="sort"/> and keeps it for the list
    /// </summary>
    /// <param name="sort">The order, one of <see cref="Offered"/></param>
    public void Choose(LibrarySort sort)
    {
        this.Current = sort;
        this._preferences.Set(KEY_PREFIX + this.List, sort.ToString());
    }

    #endregion

    #region Properties

    /// <summary>
    /// The list, as the API names it
    /// </summary>
    public string List { get; }

    /// <summary>
    /// The orders the music server sorts the list by
    /// </summary>
    public IReadOnlyList<LibrarySort> Offered { get; }

    /// <summary>
    /// The order chosen; null for a list that takes no choice
    /// </summary>
    public LibrarySort? Current { get; private set; }

    #endregion
}
