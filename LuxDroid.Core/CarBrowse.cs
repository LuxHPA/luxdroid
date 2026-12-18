// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Globalization;
using System.Text;

namespace LuxDroid.Core;

/// <summary>
/// What a media item of the car stands for: the root, a tab, a list of the library, a letter of a list, an item of the
/// library or of a catalog
/// </summary>
public enum CarNode
{
    /// <summary>
    /// The root, which the car does not show: its children are the tabs
    /// </summary>
    Root,

    /// <summary>
    /// The tab Home: the albums added and played of late, in two groups, as the shelves of the Home of the app
    /// </summary>
    Home,

    /// <summary>
    /// The tab Library: the lists of the library
    /// </summary>
    Library,

    /// <summary>
    /// The tab Favorites: the favorites of the music server
    /// </summary>
    Favorites,

    /// <summary>
    /// The tab Services and Radio: the online services and the radio
    /// </summary>
    ServicesAndRadio,

    /// <summary>
    /// The artists of the library
    /// </summary>
    Artists,

    /// <summary>
    /// The albums of the library
    /// </summary>
    Albums,

    /// <summary>
    /// The tracks of the library
    /// </summary>
    Tracks,

    /// <summary>
    /// The genres of the library
    /// </summary>
    Genres,

    /// <summary>
    /// The saved playlists
    /// </summary>
    Playlists,

    /// <summary>
    /// The items of a list of the library with an initial letter: the reference is the list, the index the offset of
    /// its first item
    /// </summary>
    Letter,

    /// <summary>
    /// An artist: its albums
    /// </summary>
    Artist,

    /// <summary>
    /// An album: its tracks; with an index it plays from that track
    /// </summary>
    Album,

    /// <summary>
    /// A genre: its albums
    /// </summary>
    Genre,

    /// <summary>
    /// A playlist: its tracks; with an index it plays from that track
    /// </summary>
    Playlist,

    /// <summary>
    /// A track, which plays alone
    /// </summary>
    Track,

    /// <summary>
    /// An online service: the top of its catalog
    /// </summary>
    Service,

    /// <summary>
    /// The radio: the top of its catalog
    /// </summary>
    Radio,

    /// <summary>
    /// A folder of a catalog: its items
    /// </summary>
    Folder,

    /// <summary>
    /// A content or a station of a catalog, which plays
    /// </summary>
    Item,
}

/// <summary>
/// The opaque id of a media item of the car, <c>node|ref|index</c>: the reference is escaped, and the parts the item
/// does not have are left out from the end
/// </summary>
/// <param name="Node">What the item stands for</param>
/// <param name="Ref">The reference of the item for the music server, or the list of a letter; null for none</param>
/// <param name="Index">The index of the track an album or a playlist plays from, or the offset of a letter; null for
/// none</param>
public sealed record CarMediaId(CarNode Node, string? Ref = null, int? Index = null)
{
    #region Constants

    /// <summary>
    /// The separator of the parts
    /// </summary>
    private const char SEPARATOR = '|';

    #endregion

    #region Public methods

    /// <inheritdoc />
    public override string ToString()
    {
        string id = this.Node.ToString().ToLowerInvariant();

        if (this.Ref is not null || this.Index.HasValue)
            id += SEPARATOR + (this.Ref is null ? "" : Uri.EscapeDataString(this.Ref));
        if (this.Index.HasValue)
            id += SEPARATOR + this.Index.Value.ToString(CultureInfo.InvariantCulture);
        return id;
    }

    /// <summary>
    /// Reads an id of <see cref="ToString"/>
    /// </summary>
    /// <param name="id">The id</param>
    /// <returns>The id read; null when it is not an id of the car</returns>
    public static CarMediaId? Parse(string? id)
    {
        string[] parts;
        int index;

        if (string.IsNullOrEmpty(id))
            return null;
        parts = id.Split(SEPARATOR);
        if (parts.Length > 3 || !Enum.TryParse(parts[0], true, out CarNode node) || !Enum.IsDefined(node) || parts[0] != node.ToString().ToLowerInvariant())
            return null;
        if (parts.Length < 3)
            return new CarMediaId(node, parts.Length == 2 ? Uri.UnescapeDataString(parts[1]) : null);
        if (!int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out index))
            return null;
        return new CarMediaId(node, parts[1].Length == 0 ? null : Uri.UnescapeDataString(parts[1]), index);
    }

    #endregion
}

/// <summary>
/// The letters of a list of the library in the car, as Android Auto takes them: a list up to the limit of the car goes
/// whole, where the car shows its A–Z bar; a longer one first shows the letters with items, each opening the items
/// with it
/// </summary>
/// <param name="Letter">The initial letter</param>
/// <param name="Offset">The index in the list of the first item with the letter</param>
/// <param name="Count">The items with the letter</param>
public readonly record struct CarLetter(char Letter, int Offset, int Count)
{
    #region Public methods

    /// <summary>
    /// The letters a list of <paramref name="total"/> items opens on
    /// </summary>
    /// <param name="index">The letters with items and the index of the first item of each, in the order of the list,
    /// as the server tells them</param>
    /// <param name="total">The items of the list</param>
    /// <param name="limit">The items the car shows in a list</param>
    /// <returns>The letters, each with its items; null when the list goes whole, as it fits the limit or the server
    /// tells no letters</returns>
    public static IReadOnlyList<CarLetter>? Split(IReadOnlyList<LetterOffset> index, int total, int limit)
    {
        List<CarLetter> letters;

        if (total <= limit || index.Count == 0)
            return null;
        letters = new List<CarLetter>(index.Count);
        for (int at = 0; at < index.Count; at++)
        {
            int end = at + 1 < index.Count ? index[at + 1].Offset : total;
            letters.Add(new CarLetter(index[at].Letter, index[at].Offset, end - index[at].Offset));
        }
        return letters;
    }

    /// <summary>
    /// Where each initial letter starts in a list in the order of its names, for a list the server tells no letters
    /// of: the initial of a name is its first character without accents, <c>#</c> when it is not a letter from A to Z;
    /// a letter starts at the first name with it that comes after the letters before it, and a name out of that order
    /// stays with the letter before it
    /// </summary>
    /// <param name="names">The names, in the order of the list</param>
    /// <returns>The letters with items and the index of the first item of each, in the order of the list</returns>
    public static IReadOnlyList<LetterOffset> IndexOf(IReadOnlyList<string> names)
    {
        List<LetterOffset> index = new List<LetterOffset>();

        for (int at = 0; at < names.Count; at++)
        {
            Rune first;
            char initial;
            char letter;

            // The whole first character, also past the basic plane; an empty name or a broken one gives the
            // replacement character, which is no letter
            Rune.DecodeFromUtf16(names[at].TrimStart(), out first, out _);
            initial = char.ToUpperInvariant(first.ToString().Normalize(NormalizationForm.FormD)[0]);
            letter = initial >= 'A' && initial <= 'Z' ? initial : '#';
            if (index.Count == 0 || letter > index[index.Count - 1].Letter)
                index.Add(new LetterOffset(letter, at));
        }
        return index;
    }

    #endregion
}

/// <summary>
/// The tree of the car, in four tabs as the app arranges the library
/// </summary>
public static class CarTree
{
    #region Public methods

    /// <summary>
    /// The tabs, in their order: Home, Library, Favorites, Services and Radio
    /// </summary>
    /// <returns>The tabs</returns>
    public static IReadOnlyList<CarNode> Tabs()
    {
        return new CarNode[] { CarNode.Home, CarNode.Library, CarNode.Favorites, CarNode.ServicesAndRadio };
    }

    /// <summary>
    /// The lists of the tab Library, as the app shows them: the tracks and the playlists only with the control of the
    /// music server
    /// </summary>
    /// <param name="control">The control of the music server is read</param>
    /// <returns>The lists, in their order</returns>
    public static IReadOnlyList<CarNode> LibraryLists(bool control)
    {
        return control
            ? new CarNode[] { CarNode.Artists, CarNode.Albums, CarNode.Tracks, CarNode.Genres, CarNode.Playlists }
            : new CarNode[] { CarNode.Artists, CarNode.Albums, CarNode.Genres };
    }

    /// <summary>
    /// The list of the library API a list of the tab Library reads
    /// </summary>
    /// <param name="list">A list of <see cref="LibraryLists"/></param>
    /// <returns>The list, as <c>api/library/{list}</c> names it</returns>
    /// <exception cref="ArgumentOutOfRangeException">The node is not a list of the library</exception>
    public static string ApiList(CarNode list)
    {
        return list switch
        {
            CarNode.Artists => "artists",
            CarNode.Albums => "albums",
            CarNode.Tracks => "tracks",
            CarNode.Genres => "genres",
            CarNode.Playlists => "playlists",
            _ => throw new ArgumentOutOfRangeException(nameof(list), list, null),
        };
    }

    #endregion
}

/// <summary>
/// The Binder transaction that carries a list to the car. The media browser answers Android Auto through its
/// Messenger, whose interface is one-way, with the whole list in one message; the one-way transactions to a process
/// share half of its Binder buffer of 1 MB less two pages, 508 KB, and one that does not fit fails.
/// </summary>
public static class CarTransaction
{
    #region Constants

    /// <summary>
    /// The bytes of the items of a list sent at most: three quarters of the one-way space of the car, which leaves
    /// 124 KB to the rest of the message and to the other one-way transactions to the car on their way
    /// </summary>
    public const int BUDGET = 384 * 1024;

    #endregion

    #region Public methods

    /// <summary>
    /// The items of a list that fit <paramref name="budget"/>, from the first
    /// </summary>
    /// <param name="sizes">The bytes of each item in the transaction, in the order of the list</param>
    /// <param name="budget">The bytes of the items at most</param>
    /// <returns>The items that fit; all of them when the list fits</returns>
    public static int Fit(IReadOnlyList<int> sizes, int budget)
    {
        long used = 0;

        for (int count = 0; count < sizes.Count; count++)
        {
            used += sizes[count];
            if (used > budget)
                return count;
        }
        return sizes.Count;
    }

    #endregion
}
