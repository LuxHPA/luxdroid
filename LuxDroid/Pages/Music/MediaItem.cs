// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Design;
using LuxHPA.Api;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages.Music;

/// <summary>
/// A row of a list of the music tabs: an artist, an album, a track, a folder of a catalog and the like, or the
/// heading of a section
/// </summary>
/// <param name="Title">The title</param>
/// <param name="Subtitle">The line under the title</param>
public sealed record MediaItem(string Title, string? Subtitle = null)
{
    /// <summary>
    /// The key of the image of the music server
    /// </summary>
    public string? ImageKey { get; init; }

    /// <summary>
    /// The icon shown without the image; null for a row without an image, as a track of an album
    /// </summary>
    public LuxIcon? Icon { get; init; } = LuxIcons.TrackPlaceholder;

    /// <summary>
    /// The image is of a person, as an artist
    /// </summary>
    public bool Person { get; init; }

    /// <summary>
    /// The number of a track of an album, shown before its title; null for any other row
    /// </summary>
    public string? Number { get; init; }

    /// <summary>
    /// The text at the right: the duration of a track, the format of an album
    /// </summary>
    public string? Trailing { get; init; }

    /// <summary>
    /// The album whose format the music server reads apart from the page of the row; null for a row that has its
    /// format, or none to read
    /// </summary>
    public string? FormatRef { get; init; }

    /// <summary>
    /// A heading of a section: only the title
    /// </summary>
    public bool Heading { get; init; }

    /// <summary>
    /// The current item, highlighted
    /// </summary>
    public bool Current { get; init; }

    /// <summary>
    /// The item was already played, as an item of the queue before the current one
    /// </summary>
    public bool Played { get; init; }

    /// <summary>
    /// Tells whether the track of the player is the item, or is on it, as the album of a track; null for an item the
    /// player does not mark
    /// </summary>
    public Func<NowPlaying, bool>? Plays { get; init; }

    /// <summary>
    /// The time played of the track, shown before its duration while the item is current; null for an item whose datum is
    /// not a duration
    /// </summary>
    public Func<string>? Elapsed { get; init; }

    /// <summary>
    /// The item of a master whose page stands in the detail, marked with the thread of light
    /// </summary>
    public bool Chosen { get; init; }

    /// <summary>
    /// What a tap does: opens the item, or plays it; a row with a page to open and without actions shows the arrow
    /// </summary>
    public Func<Task>? Open { get; init; }

    /// <summary>
    /// The row opens a page; false for a row that plays
    /// </summary>
    public bool Opens { get; init; }

    /// <summary>
    /// The entries of its action sheet; none hides «…»
    /// </summary>
    public IReadOnlyList<RowAction> Actions { get; init; } = Array.Empty<RowAction>();

    /// <summary>
    /// Takes the row out of an editable list; null when it cannot be
    /// </summary>
    public Func<Task>? Remove { get; init; }

    /// <summary>
    /// Reads the data shown after the subtitle in the head of its action sheet, as the tracks and the format of an
    /// album; null for an item without them
    /// </summary>
    public Func<CancellationToken, Task<DetailFacts>>? ActionFacts { get; init; }

    /// <summary>
    /// Opens the action sheet of the item, under its cover, title and subtitle
    /// </summary>
    /// <param name="covers">Where the cover comes from</param>
    public void ShowActions(ICoverSource covers)
    {
        ActionSheet.Show(covers, new ActionHead(this.Title, this.Subtitle, this.ImageKey, this.Icon ?? LuxIcons.TrackPlaceholder, this.Person, this.ActionFacts), this.Actions);
    }

    /// <summary>
    /// The card of the item in a shelf: a tap does what a tap on its row does, a long press opens its action sheet
    /// </summary>
    /// <param name="covers">Where the cover comes from</param>
    /// <returns>The card</returns>
    public CardContent Card(ICoverSource covers)
    {
        return new CardContent(
            this.Title, this.Subtitle, this.ImageKey, this.Icon ?? LuxIcons.TrackPlaceholder, () => this.Open?.Invoke(),
            this.Actions.Count > 0 ? () => this.ShowActions(covers) : null);
    }
}

/// <summary>
/// A page of a list of the music tabs
/// </summary>
/// <param name="Items">The rows of the page</param>
/// <param name="Total">The items of the whole list on the music server</param>
/// <param name="Header">The heading of a detail, on the first page</param>
/// <param name="Shelves">Reads the shelves of a detail, shown under its last row, on the first page; null for none</param>
/// <param name="Headings">The headings the app put among the rows, which <paramref name="Total"/> does not
/// count</param>
public sealed record MediaPage(
    IReadOnlyList<MediaItem> Items, int Total, DetailHeader? Header = null,
    Func<CancellationToken, Task<IReadOnlyList<ShelfItems>>>? Shelves = null, int Headings = 0);

/// <summary>
/// A shelf of Home: the first items of a list of the music server, as cards in a row, and «see all» for the whole list
/// </summary>
/// <param name="Title">The title</param>
/// <param name="Load">Reads the items of the shelf</param>
/// <param name="SeeAll">Opens the whole list</param>
public sealed record Shelf(string Title, Func<CancellationToken, Task<List<MediaItem>>> Load, Func<Task> SeeAll);

/// <summary>
/// A shelf of a detail, read with its items: the first items of a list about the item, as cards in a row
/// </summary>
/// <param name="Title">The title</param>
/// <param name="Items">The items</param>
/// <param name="SeeAll">Opens the whole list; null for a shelf without one</param>
public sealed record ShelfItems(string Title, IReadOnlyList<MediaItem> Items, Func<Task>? SeeAll);

/// <summary>
/// The heading of the page of an artist, an album, a genre or a playlist
/// </summary>
/// <param name="Title">The name</param>
/// <param name="Subtitle">The artist of an album, or what else describes the item</param>
/// <param name="ImageKey">The cover or the image</param>
/// <param name="Icon">The icon shown without the image</param>
/// <param name="PlayNowText">The text of the button that plays the item now</param>
/// <param name="PlayNow">Plays the item now; null when it does not play</param>
/// <param name="Actions">The entries of its action sheet</param>
/// <param name="Person">The image is of a person, as an artist</param>
public sealed record DetailHeader(
    string Title, string? Subtitle, string? ImageKey, LuxIcon Icon, string PlayNowText, Func<Task>? PlayNow,
    IReadOnlyList<RowAction> Actions, bool Person = false)
{
    /// <summary>
    /// Reads the data of the item shown beside its image, as the year, the tracks, the duration and the format of an
    /// album; null for an item without them
    /// </summary>
    public Func<CancellationToken, Task<DetailFacts>>? Facts { get; init; }

    /// <summary>
    /// Reads the data shown after the subtitle in the head of its action sheet, as the tracks and the format of an
    /// album; null for an item without them
    /// </summary>
    public Func<CancellationToken, Task<DetailFacts>>? ActionFacts { get; init; }

    /// <summary>
    /// Opens the action sheet of the item, under its image, title and subtitle
    /// </summary>
    /// <param name="covers">Where the image comes from</param>
    public void ShowActions(ICoverSource covers)
    {
        ActionSheet.Show(covers, new ActionHead(this.Title, this.Subtitle, this.ImageKey, this.Icon, this.Person, this.ActionFacts), this.Actions);
    }
}
