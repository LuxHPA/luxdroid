using LuxHPA.Design.Icons;

namespace LuxDroid.Pages.Music;

/// <summary>
/// An entry of the «…» menu of a row, or of the player
/// </summary>
/// <param name="Text">What it says</param>
/// <param name="Run">What it does</param>
/// <param name="Group">The group: a new group starts after a divider</param>
/// <param name="Checked">For an entry with a check mark, whether it is checked</param>
public sealed record RowAction(string Text, Func<Task> Run, int Group = 0, bool? Checked = null);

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
    /// The text at the right: the duration of a track
    /// </summary>
    public string? Trailing { get; init; }

    /// <summary>
    /// A heading of a section: only the title
    /// </summary>
    public bool Heading { get; init; }

    /// <summary>
    /// The current item, highlighted
    /// </summary>
    public bool Current { get; init; }

    /// <summary>
    /// What a tap does: opens the item, or plays it; a row with a page to open shows the arrow
    /// </summary>
    public Func<Task>? Open { get; init; }

    /// <summary>
    /// The row opens a page; false for a row that plays
    /// </summary>
    public bool Opens { get; init; }

    /// <summary>
    /// The entries of the «…» menu; none hides the button
    /// </summary>
    public IReadOnlyList<RowAction> Actions { get; init; } = Array.Empty<RowAction>();

    /// <summary>
    /// Takes the row out of an editable list; null when it cannot be
    /// </summary>
    public Func<Task>? Remove { get; init; }
}

/// <summary>
/// A page of a list of the music tabs
/// </summary>
/// <param name="Items">The rows of the page</param>
/// <param name="Total">The rows of the whole list</param>
/// <param name="Header">The heading of a detail, on the first page</param>
public sealed record MediaPage(IReadOnlyList<MediaItem> Items, int Total, DetailHeader? Header = null);

/// <summary>
/// A shelf of Home: the first items of a list of the music server, as cards in a row, and «see all» for the whole list
/// </summary>
/// <param name="Title">The title</param>
/// <param name="Load">Reads the items of the shelf</param>
/// <param name="SeeAll">Opens the whole list</param>
public sealed record Shelf(string Title, Func<CancellationToken, Task<List<MediaItem>>> Load, Func<Task> SeeAll);

/// <summary>
/// The heading of the page of an artist, an album, a genre or a playlist
/// </summary>
/// <param name="Title">The name</param>
/// <param name="Subtitle">The artist and the year of an album, or what else describes the item</param>
/// <param name="ImageKey">The cover or the image</param>
/// <param name="Icon">The icon shown without the image</param>
/// <param name="PlayNowText">The text of the button that plays the item now</param>
/// <param name="PlayNow">Plays the item now; null when it does not play</param>
/// <param name="Actions">The entries of its «…» menu</param>
/// <param name="Person">The image is of a person, as an artist</param>
public sealed record DetailHeader(
    string Title, string? Subtitle, string? ImageKey, LuxIcon Icon, string PlayNowText, Func<Task>? PlayNow,
    IReadOnlyList<RowAction> Actions, bool Person = false);
