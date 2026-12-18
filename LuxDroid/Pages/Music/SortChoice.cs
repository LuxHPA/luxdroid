// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Api;
using LuxHPA.Api.Json;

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

    /// <summary>
    /// The preference of the list
    /// </summary>
    private readonly string _key;

    /// <summary>
    /// The items of the list have a title, as albums and tracks; the others have a name
    /// </summary>
    private readonly bool _titled;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the choice of a list
    /// </summary>
    /// <param name="preferences">The preferences of the app</param>
    /// <param name="list">The list, as the API names it</param>
    /// <param name="offered">The orders the music server sorts the list by, the first its own; none when it takes no
    /// choice</param>
    public SortChoice(IPreferences preferences, string list, IReadOnlyList<LibrarySort> offered)
    {
        string? kept;

        this._preferences = preferences;
        this._key = KEY_PREFIX + list;
        this._titled = list == "albums" || list == "tracks";
        this.Offered = offered;
        kept = preferences.Get<string?>(this._key, null);
        if (offered.Count > 0)
            this.Current = offered.FirstOrDefault(sort => sort.ToString() == kept, offered[0]);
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
        this._preferences.Set(this._key, sort.ToString());
    }

    /// <summary>
    /// The key of the text of <paramref name="sort"/> in the menu of the order: by name is by title for albums and
    /// tracks
    /// </summary>
    /// <param name="sort">The order</param>
    /// <returns>The key of the text</returns>
    public string TextKey(LibrarySort sort)
    {
        if (sort == LibrarySort.Name && this._titled)
            return "music.sort.title";
        return "music.sort." + SnakeCaseEnumConverter<LibrarySort>.Name(sort);
    }

    #endregion

    #region Properties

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
