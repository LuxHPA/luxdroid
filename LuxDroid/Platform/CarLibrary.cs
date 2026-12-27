// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.OS;
using Android.Support.V4.Media;
using AndroidX.Media.Utils;
using Microsoft.Extensions.Localization;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Pages.Music;
using LuxDroid.Server;
using LuxHPA.Api;
using LuxHPA.Api.Client;
using LuxHPA.Api.Json;
using LuxHPA.Api.Presentation;
using System.Text.Json.Serialization.Metadata;
using AndroidUri = Android.Net.Uri;
using CarItem = Android.Support.V4.Media.MediaBrowserCompat.MediaItem;
using LuxDroid.Design;
using LuxHPA.Design.Icons;

namespace LuxDroid.Platform;

/// <summary>
/// The library of the music server as Android Auto browses it, from the library API of LuxDSP, in four tabs: Home with
/// the albums added and played of late as two groups of <see cref="LibraryLayout.SHELF_SIZE"/> each, as the shelves of
/// the Home of the app, Library with its lists, Favorites, and Services and Radio. An artist and a genre open their
/// albums, an album and a playlist their tracks, and play whole or from a track. A list of the library up to
/// <see cref="LIST_LIMIT"/> goes whole, where the car shows its A–Z bar; a longer one first shows its letters, which
/// the server tells, or for the genres their names. The other lists are read up to <see cref="LIST_LIMIT"/> items, in
/// the order the app keeps for them; the car receives of each list the items that fit
/// <see cref="CarTransaction.BUDGET"/>. The lists of the player of the music server, the favorites, the catalogs and the
/// search, are empty while the music server does not list the phone. The items are read and built on any thread, with
/// the control of the music server and the player of the phone the main thread gives.
/// </summary>
public sealed class CarLibrary
{
    #region Constants

    /// <summary>
    /// The items of a list of the library that go whole to the car: a longer list opens on its letters, a list without
    /// letters goes up to this many, as any other list. An album with
    /// its artwork takes 716 bytes in the transaction of the car with a title of 25 characters, up to about 940 with a
    /// title of 80 or the address of its artwork in its key, so this many, 376,000 bytes, fit
    /// <see cref="CarTransaction.BUDGET"/>
    /// </summary>
    public const int LIST_LIMIT = 400;

    /// <summary>
    /// The items read at a time from LuxDSP
    /// </summary>
    private const int PAGE_SIZE = 500;

    #endregion

    #region Class fields

    /// <summary>
    /// The API of LuxDSP
    /// </summary>
    private readonly LuxDspClient _client;

    /// <summary>
    /// The preferences of the app, which keep the order of each list of the library
    /// </summary>
    private readonly IPreferences _preferences;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The package of the app, for the addresses of its icons
    /// </summary>
    private readonly string _package = Android.App.Application.Context.PackageName!;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the library of the car
    /// </summary>
    /// <param name="services">The services of the app</param>
    public CarLibrary(IServiceProvider services)
    {
        this._client = services.GetRequiredService<LuxDspClient>();
        this._preferences = services.GetRequiredService<IPreferences>();
        this._texts = services.GetRequiredService<IStringLocalizer<AppTexts>>();
        this.ArtPixels = Android.App.Application.Context.Px(MusicServerImages.CARD_SIDE);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// The children of an item of the tree
    /// </summary>
    /// <param name="parent">The item</param>
    /// <param name="info">The control of the music server, as the main thread has it; null while none is connected</param>
    /// <param name="playerId">The player of the music server that is the phone, as the main thread has it; null while
    /// the music server does not list the phone</param>
    /// <param name="cancellationToken">Stops the reading</param>
    /// <returns>The children; none for an item without children</returns>
    public async Task<List<CarItem>> ChildrenAsync(CarMediaId parent, ControlInfo? info, string? playerId, CancellationToken cancellationToken)
    {
        List<CarItem> items = new List<CarItem>();

        switch (parent.Node)
        {
            case CarNode.Root:
                foreach (CarNode tab in CarTree.Tabs(info))
                {
                    items.Add(tab switch
                    {
                        CarNode.Home => this.Node(new CarMediaId(tab), this._texts["tabs.home"], LuxIcons.Home, MediaConstants.DescriptionExtrasValueContentStyleGridItem),
                        CarNode.Library => this.Node(tab, LibrarySection.Library),
                        CarNode.Favorites => this.Node(tab, LibrarySection.Favorites),
                        _ => this.Node(new CarMediaId(tab), this._texts["car.servicesAndRadio"], LuxIcons.Services),
                    });
                }
                break;
            case CarNode.Library:
                foreach (LibrarySection list in LibraryLayout.Lists(info))
                {
                    items.Add(list switch
                    {
                        LibrarySection.Artists => this.Node(CarNode.Artists, list),
                        LibrarySection.Albums => this.Node(CarNode.Albums, list, MediaConstants.DescriptionExtrasValueContentStyleGridItem),
                        LibrarySection.Tracks => this.Node(CarNode.Tracks, list),
                        LibrarySection.Genres => this.Node(CarNode.Genres, list),
                        _ => this.Node(CarNode.Playlists, list, MediaConstants.DescriptionExtrasValueContentStyleGridItem),
                    });
                }
                break;
            case CarNode.Artists:
            case CarNode.Albums:
            case CarNode.Tracks:
            case CarNode.Genres:
            case CarNode.Playlists:
                await this.AddListAsync(items, parent.Node, info, cancellationToken);
                break;
            case CarNode.Letter:
                await this.AddLetterAsync(items, parent, info, cancellationToken);
                break;
            case CarNode.Artist:
                foreach (Album album in await ReadFirstAsync(async (offset, count) =>
                             (await this._client.LibraryAsync("artists", parent.Ref, offset, count, ApiJsonContext.Tolerant.ArtistDetail, cancellationToken)).Albums))
                    items.Add(this.Item(album));
                break;
            case CarNode.Genre:
                foreach (Album album in await ReadFirstAsync(async (offset, count) =>
                             (await this._client.LibraryAsync("genres", parent.Ref, offset, count, ApiJsonContext.Tolerant.GenreDetail, cancellationToken)).Albums))
                    items.Add(this.Item(album));
                break;
            case CarNode.Album:
                List<Track> albumTracks = await ReadFirstAsync(async (offset, count) =>
                    (await this._client.LibraryAsync("albums", parent.Ref, offset, count, ApiJsonContext.Tolerant.AlbumDetail, cancellationToken)).Tracks);
                for (int index = 0; index < albumTracks.Count; index++)
                {
                    Track track = albumTracks[index];
                    items.Add(Item(new CarMediaId(CarNode.Album, parent.Ref, index), track.Number.HasValue ? $"{track.Number.Value}. {track.Title}" : track.Title,
                        track.Artist, null, CarItem.FlagPlayable));
                }
                break;
            case CarNode.Playlist:
                List<Track> playlistTracks = await ReadFirstAsync(async (offset, count) =>
                    (await this._client.LibraryAsync("playlists", parent.Ref, offset, count, ApiJsonContext.Tolerant.PlaylistDetail, cancellationToken)).Tracks);
                for (int index = 0; index < playlistTracks.Count; index++)
                {
                    Track track = playlistTracks[index];
                    items.Add(Item(new CarMediaId(CarNode.Playlist, parent.Ref, index), track.Title, track.Artist, this.Art(track.ImageKey), CarItem.FlagPlayable));
                }
                break;
            case CarNode.Home:
                foreach (LibrarySection shelf in new LibrarySection[] { LibrarySection.RecentlyPlayed, LibrarySection.RecentlyAdded })
                {
                    string group = this._texts[LibraryLayout.TextKey(shelf)];
                    items.AddRange((await this._client.CollectionAsync(shelf, playerId, 0, LibraryLayout.SHELF_SIZE, cancellationToken)).Items
                        .Select(album => this.Item(album, group)));
                }
                break;
            case CarNode.ServicesAndRadio:
                if (playerId is not null && info?.Services == true)
                {
                    foreach (Service service in await ReadFirstAsync((offset, count) =>
                                 this._client.BrowseAsync(playerId, "services", null, offset, count, ApiJsonContext.Tolerant.PageService, cancellationToken)))
                        items.Add(this.Node(new CarMediaId(CarNode.Service, service.Ref), service.Name, LuxIcons.Services));
                }
                if (playerId is not null && info?.Radio == true)
                    items.Add(this.Node(CarNode.Radio, LibrarySection.Radio));
                break;
            case CarNode.Favorites:
            case CarNode.Service:
            case CarNode.Radio:
            case CarNode.Folder:
                if (playerId is not null)
                {
                    string path = parent.Node switch
                    {
                        CarNode.Favorites => MusicCatalogs.FAVORITES,
                        CarNode.Service => MusicCatalogs.Service(parent.Ref!),
                        CarNode.Radio => MusicCatalogs.RADIO,
                        _ => MusicCatalogs.Folder(parent.Ref!),
                    };
                    this.AddCatalog(items, await ReadFirstAsync((offset, count) => this._client.CatalogAsync(playerId, path, offset, count, cancellationToken)));
                }
                break;
        }
        return items;
    }

    /// <summary>
    /// The matches of a search in the library and the services, in the groups Artists, Albums, Tracks and Playlists,
    /// as the search of the app; none while the music server does not list the phone
    /// </summary>
    /// <param name="text">The text searched</param>
    /// <param name="playerId">The player of the music server that is the phone, as the main thread has it; null while
    /// the music server does not list the phone</param>
    /// <param name="cancellationToken">Stops the search</param>
    /// <returns>The matches, with the title of their group</returns>
    public async Task<List<CarItem>> SearchAsync(string text, string? playerId, CancellationToken cancellationToken)
    {
        List<CarItem> items = new List<CarItem>();
        string artistsGroup = this._texts[LibraryLayout.TextKey(LibrarySection.Artists)];
        string albumsGroup = this._texts[LibraryLayout.TextKey(LibrarySection.Albums)];
        string tracksGroup = this._texts[LibraryLayout.TextKey(LibrarySection.Tracks)];
        string playlistsGroup = this._texts[LibraryLayout.TextKey(LibrarySection.Playlists)];
        SearchMatches matches;

        if (playerId is null)
            return items;
        matches = await this._client.SearchAsync(playerId, text, cancellationToken);
        items.AddRange(matches.Artists.Select(artist => this.Item(artist, artistsGroup)));
        items.AddRange(matches.Albums.Select(album => this.Item(album, albumsGroup)));
        items.AddRange(matches.Tracks.Select(track => this.Item(track, tracksGroup)));
        items.AddRange(matches.Playlists.Select(playlist => this.Item(playlist, playlistsGroup)));
        return items;
    }

    /// <summary>
    /// What a voice search plays: the first match of the group the car tells, the title among the tracks, the album
    /// among the albums, the artist among the artists; without one, the first match of the search of the app, in the
    /// order of its groups
    /// </summary>
    /// <param name="playerId">The player of the music server that is the phone</param>
    /// <param name="query">The words of the user</param>
    /// <param name="extras">What the car understood of them</param>
    /// <param name="cancellationToken">Stops the search</param>
    /// <returns>The item to play; null without matches</returns>
    public async Task<string?> FindAsync(string playerId, string query, Bundle? extras, CancellationToken cancellationToken)
    {
        string? title = extras?.GetString(Android.Provider.MediaStore.ExtraMediaTitle);
        string? album = extras?.GetString(Android.Provider.MediaStore.ExtraMediaAlbum);
        string? artist = extras?.GetString(Android.Provider.MediaStore.ExtraMediaArtist);

        if (!string.IsNullOrEmpty(title))
            return (await this._client.SearchAsync(playerId, "tracks", title, 0, 1, ApiJsonContext.Tolerant.PageTrack, cancellationToken)).Items.FirstOrDefault()?.Ref;
        if (!string.IsNullOrEmpty(album))
            return (await this._client.SearchAsync(playerId, "albums", album, 0, 1, ApiJsonContext.Tolerant.PageAlbum, cancellationToken)).Items.FirstOrDefault()?.Ref;
        if (!string.IsNullOrEmpty(artist))
            return (await this._client.SearchAsync(playerId, "artists", artist, 0, 1, ApiJsonContext.Tolerant.PageArtist, cancellationToken)).Items.FirstOrDefault()?.Ref;
        return (await this._client.SearchAsync(playerId, "artists", query, 0, 1, ApiJsonContext.Tolerant.PageArtist, cancellationToken)).Items.FirstOrDefault()?.Ref
            ?? (await this._client.SearchAsync(playerId, "albums", query, 0, 1, ApiJsonContext.Tolerant.PageAlbum, cancellationToken)).Items.FirstOrDefault()?.Ref
            ?? (await this._client.SearchAsync(playerId, "tracks", query, 0, 1, ApiJsonContext.Tolerant.PageTrack, cancellationToken)).Items.FirstOrDefault()?.Ref
            ?? (await this._client.SearchAsync(playerId, "playlists", query, 0, 1, ApiJsonContext.Tolerant.PagePlaylist, cancellationToken)).Items.FirstOrDefault()?.Ref;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Adds a list of the library: whole up to <see cref="LIST_LIMIT"/>, or as its letters, which the server tells or,
    /// for the genres of a server that does not, their names; a longer list without letters gives its first
    /// <see cref="LIST_LIMIT"/> items
    /// </summary>
    /// <param name="items">The children</param>
    /// <param name="list">The list</param>
    /// <param name="info">The control of the music server, with the orders and the indexes of the lists</param>
    /// <param name="cancellationToken">Stops the reading</param>
    /// <returns>A task that completes once the children are added</returns>
    private async Task AddListAsync(List<CarItem> items, CarNode list, ControlInfo? info, CancellationToken cancellationToken)
    {
        string kind = CarTree.ApiList(list);
        LibrarySort? sort = this.Sort(kind, info);
        IReadOnlyList<CarLetter>? letters = null;

        if (LibraryTools.Of(kind, info).Indexed)
        {
            int total = await this.TotalAsync(list, sort, cancellationToken);
            if (total > LIST_LIMIT)
                letters = CarLetter.Split(await this._client.IndexAsync(kind, sort, cancellationToken), total, LIST_LIMIT);
        }
        else if (list == CarNode.Genres)
        {
            List<Genre> genres = await this.ReadRangeAsync(kind, ApiJsonContext.Tolerant.PageGenre, sort, 0, int.MaxValue, cancellationToken);
            letters = CarLetter.Split(CarLetter.IndexOf(genres.Select(genre => genre.Name).ToList()), genres.Count, LIST_LIMIT);
            if (letters is null)
            {
                items.AddRange(genres.Select(this.Item));
                return;
            }
        }
        if (letters is null)
        {
            await this.AddRangeAsync(items, list, sort, 0, LIST_LIMIT, cancellationToken);
            return;
        }
        // A letter is a row of a list also among the tiles of the albums, and its albums are tiles
        foreach (CarLetter letter in letters)
        {
            items.Add(this.Node(new CarMediaId(CarNode.Letter, kind, letter.Offset), letter.Letter.ToString(), null,
                list == CarNode.Albums ? MediaConstants.DescriptionExtrasValueContentStyleGridItem : null, MediaConstants.DescriptionExtrasValueContentStyleListItem));
        }
    }

    /// <summary>
    /// Adds the items of a letter of a list of the library, from its offset to the next letter; the letters of the genres
    /// of a server that does not tell them come from their names
    /// </summary>
    /// <param name="items">The children</param>
    /// <param name="letter">The letter, with the list and the offset of its first item</param>
    /// <param name="info">The control of the music server, with the orders of the lists</param>
    /// <param name="cancellationToken">Stops the reading</param>
    /// <returns>A task that completes once the children are added</returns>
    private async Task AddLetterAsync(List<CarItem> items, CarMediaId letter, ControlInfo? info, CancellationToken cancellationToken)
    {
        CarNode list = Enum.Parse<CarNode>(letter.Ref!, true);
        string kind = CarTree.ApiList(list);
        LibrarySort? sort = this.Sort(kind, info);
        IReadOnlyList<CarLetter> letters;

        if (!LibraryTools.Of(kind, info).Indexed && list == CarNode.Genres)
        {
            List<Genre> genres = await this.ReadRangeAsync(kind, ApiJsonContext.Tolerant.PageGenre, sort, 0, int.MaxValue, cancellationToken);
            letters = CarLetter.Split(CarLetter.IndexOf(genres.Select(genre => genre.Name).ToList()), genres.Count, 0) ?? Array.Empty<CarLetter>();
            foreach (CarLetter read in letters)
            {
                if (read.Offset == letter.Index)
                    items.AddRange(genres.Skip(read.Offset).Take(read.Count).Select(this.Item));
            }
            return;
        }
        letters = CarLetter.Split(await this._client.IndexAsync(kind, sort, cancellationToken), await this.TotalAsync(list, sort, cancellationToken), 0) ?? Array.Empty<CarLetter>();
        foreach (CarLetter read in letters)
        {
            if (read.Offset == letter.Index)
                await this.AddRangeAsync(items, list, sort, read.Offset, read.Count, cancellationToken);
        }
    }

    /// <summary>
    /// The items of a list of the library the server indexes: the artists, the albums or the genres
    /// </summary>
    /// <param name="list">The list</param>
    /// <param name="sort">The order of the list</param>
    /// <param name="cancellationToken">Stops the reading</param>
    /// <returns>The items</returns>
    private async Task<int> TotalAsync(CarNode list, LibrarySort? sort, CancellationToken cancellationToken)
    {
        string kind = CarTree.ApiList(list);

        return list switch
        {
            CarNode.Artists => (await this._client.LibraryAsync(kind, null, 0, 1, ApiJsonContext.Tolerant.PageArtist, cancellationToken, sort)).Total,
            CarNode.Albums => (await this._client.LibraryAsync(kind, null, 0, 1, ApiJsonContext.Tolerant.PageAlbum, cancellationToken, sort)).Total,
            _ => (await this._client.LibraryAsync(kind, null, 0, 1, ApiJsonContext.Tolerant.PageGenre, cancellationToken, sort)).Total,
        };
    }

    /// <summary>
    /// Adds the items of a list of the library from <paramref name="offset"/>, at most <paramref name="count"/>
    /// </summary>
    /// <param name="items">The children</param>
    /// <param name="list">The list</param>
    /// <param name="sort">The order of the list</param>
    /// <param name="offset">The first item</param>
    /// <param name="count">The items at most</param>
    /// <param name="cancellationToken">Stops the reading</param>
    /// <returns>A task that completes once the children are added</returns>
    private async Task AddRangeAsync(List<CarItem> items, CarNode list, LibrarySort? sort, int offset, int count, CancellationToken cancellationToken)
    {
        switch (list)
        {
            case CarNode.Artists:
                items.AddRange((await this.ReadRangeAsync("artists", ApiJsonContext.Tolerant.PageArtist, sort, offset, count, cancellationToken)).Select(artist => this.Item(artist)));
                break;
            case CarNode.Albums:
                items.AddRange((await this.ReadRangeAsync("albums", ApiJsonContext.Tolerant.PageAlbum, sort, offset, count, cancellationToken)).Select(album => this.Item(album)));
                break;
            case CarNode.Tracks:
                items.AddRange((await this.ReadRangeAsync("tracks", ApiJsonContext.Tolerant.PageTrack, sort, offset, count, cancellationToken)).Select(track => this.Item(track)));
                break;
            case CarNode.Genres:
                items.AddRange((await this.ReadRangeAsync("genres", ApiJsonContext.Tolerant.PageGenre, sort, offset, count, cancellationToken)).Select(this.Item));
                break;
            default:
                items.AddRange((await this.ReadRangeAsync("playlists", ApiJsonContext.Tolerant.PagePlaylist, sort, offset, count, cancellationToken)).Select(playlist => this.Item(playlist)));
                break;
        }
    }

    /// <summary>
    /// Reads the items of a list of the library from <paramref name="offset"/>, at most <paramref name="count"/>, a
    /// page after the other
    /// </summary>
    /// <param name="kind">The list</param>
    /// <param name="type">The JSON of a page of the list</param>
    /// <param name="sort">The order of the list</param>
    /// <param name="offset">The first item</param>
    /// <param name="count">The items at most</param>
    /// <param name="cancellationToken">Stops the reading</param>
    /// <typeparam name="T">The items of the list</typeparam>
    /// <returns>The items</returns>
    private ValueTask<List<T>> ReadRangeAsync<T>(string kind, JsonTypeInfo<Page<T>> type, LibrarySort? sort, int offset, int count, CancellationToken cancellationToken) =>
        PagedList.ReadAsync((from, size) => this._client.LibraryAsync(kind, null, from, size, type, cancellationToken, sort), PAGE_SIZE, offset, count).ToListAsync();

    /// <summary>
    /// Reads a list from its start up to <see cref="LIST_LIMIT"/> items, a page after the other
    /// </summary>
    /// <param name="page">Reads the page of a list from an offset, with the items asked</param>
    /// <typeparam name="T">The items of the list</typeparam>
    /// <returns>The items</returns>
    private static ValueTask<List<T>> ReadFirstAsync<T>(Func<int, int, Task<Page<T>>> page) =>
        PagedList.ReadAsync(page, PAGE_SIZE, count: LIST_LIMIT).ToListAsync();

    /// <summary>
    /// The order of a list of the library, the one the app keeps for it
    /// </summary>
    /// <param name="kind">The list</param>
    /// <param name="info">The control of the music server, with the orders of the lists</param>
    /// <returns>The order; null for the one of the music server</returns>
    private LibrarySort? Sort(string kind, ControlInfo? info)
    {
        return new SortChoice(this._preferences, kind, LibraryTools.Of(kind, info)).Current;
    }

    /// <summary>
    /// Adds the items of a catalog: a section titles the items after it, an item that stands for an album is the
    /// album, a folder opens, and plays when the music server plays it, a content or a station plays
    /// </summary>
    /// <param name="items">The children</param>
    /// <param name="catalog">The items of the catalog</param>
    private void AddCatalog(List<CarItem> items, List<CatalogItem> catalog)
    {
        string? section = null;

        foreach (CatalogItem item in catalog)
        {
            CarItem added;

            if (item.Kind == CatalogKind.Section)
            {
                section = item.Title;
                continue;
            }
            if (item.Album is not null)
            {
                added = this.Item(item.Album, section);
            }
            else if (item.Kind == CatalogKind.Folder)
            {
                added = Item(new CarMediaId(CarNode.Folder, item.Ref), item.Title, item.Subtitle, this.Art(item.ImageKey),
                    CarItem.FlagBrowsable | (item.Playable ? CarItem.FlagPlayable : 0), section);
            }
            else
            {
                added = Item(new CarMediaId(CarNode.Item, item.Ref), item.Title, item.Subtitle, this.Art(item.ImageKey), CarItem.FlagPlayable, section);
            }
            items.Add(added);
        }
    }

    /// <summary>
    /// An item of the tree
    /// </summary>
    /// <param name="id">The id</param>
    /// <param name="title">The title</param>
    /// <param name="subtitle">The line under the title</param>
    /// <param name="icon">The address of its image; null for none</param>
    /// <param name="flags">Whether it opens, plays or both</param>
    /// <param name="group">The title of its group; null for none</param>
    /// <param name="childStyle">How the car shows its children, as <see cref="MediaConstants"/> names it; null for a
    /// list</param>
    /// <param name="style">How the car shows the item itself, as <see cref="MediaConstants"/> names it; null for the
    /// style its parent gives its children</param>
    /// <returns>The item</returns>
    private static CarItem Item(CarMediaId id, string title, string? subtitle, AndroidUri? icon, int flags, string? group = null, int? childStyle = null,
        int? style = null)
    {
        Bundle extras = new Bundle();

        if (group is not null)
            extras.PutString(MediaConstants.DescriptionExtrasKeyContentStyleGroupTitle, group);
        if (childStyle.HasValue)
        {
            extras.PutInt(MediaConstants.DescriptionExtrasKeyContentStyleBrowsable, childStyle.Value);
            extras.PutInt(MediaConstants.DescriptionExtrasKeyContentStylePlayable, childStyle.Value);
        }
        if (style.HasValue)
            extras.PutInt(MediaConstants.DescriptionExtrasKeyContentStyleSingleItem, style.Value);
        return new CarItem(new MediaDescriptionCompat.Builder().SetMediaId(id.ToString())!.SetTitle(title)!.SetSubtitle(subtitle)!.SetIconUri(icon)!
            .SetExtras(extras)!.Build()!, flags);
    }

    /// <summary>
    /// A tab, a list or a letter, which opens
    /// </summary>
    /// <param name="id">The id</param>
    /// <param name="title">The title</param>
    /// <param name="icon">The icon shown with it; null for none</param>
    /// <param name="childStyle">How the car shows its children, as <see cref="MediaConstants"/> names it; null for a
    /// list</param>
    /// <param name="style">How the car shows the item itself, as <see cref="MediaConstants"/> names it; null for the
    /// style its parent gives its children</param>
    /// <returns>The item</returns>
    private CarItem Node(CarMediaId id, string title, LuxIcon? icon, int? childStyle = null, int? style = null)
    {
        return Item(id, title, null, icon is null ? null : AndroidUri.Parse($"android.resource://{this._package}/drawable/{Icons.Name(icon)}"), CarItem.FlagBrowsable,
            childStyle: childStyle, style: style);
    }

    /// <summary>
    /// A tab or a list that opens a section of the music, with the name and the icon of the section
    /// </summary>
    /// <param name="node">The tab or the list</param>
    /// <param name="section">The section it opens</param>
    /// <param name="childStyle">How the car shows its children, as <see cref="MediaConstants"/> names it; null for a
    /// list</param>
    /// <returns>The item</returns>
    private CarItem Node(CarNode node, LibrarySection section, int? childStyle = null)
    {
        return this.Node(new CarMediaId(node), this._texts[LibraryLayout.TextKey(section)], LibraryPages.Icon(section), childStyle);
    }

    /// <summary>
    /// The address of an image of the music server, at the side the car asks for
    /// </summary>
    /// <param name="imageKey">The key of the image; null for none</param>
    /// <returns>The address; null without an image</returns>
    private AndroidUri? Art(string? imageKey)
    {
        return imageKey is null ? null : CarArt.Address(imageKey, this.ArtPixels);
    }

    /// <summary>
    /// An artist, which opens its albums in a grid
    /// </summary>
    /// <param name="artist">The artist</param>
    /// <param name="group">The title of its group; null for none</param>
    /// <returns>The item</returns>
    private CarItem Item(Artist artist, string? group = null)
    {
        return Item(new CarMediaId(CarNode.Artist, artist.Ref), artist.Name, null, this.Art(artist.ImageKey), CarItem.FlagBrowsable, group,
            MediaConstants.DescriptionExtrasValueContentStyleGridItem);
    }

    /// <summary>
    /// An album, which opens its tracks
    /// </summary>
    /// <param name="album">The album</param>
    /// <param name="group">The title of its group; null for none</param>
    /// <returns>The item</returns>
    private CarItem Item(Album album, string? group = null)
    {
        return Item(new CarMediaId(CarNode.Album, album.Ref), album.Title, album.Artist, this.Art(album.ImageKey), CarItem.FlagBrowsable,
            group, MediaConstants.DescriptionExtrasValueContentStyleListItem);
    }

    /// <summary>
    /// A track, which plays alone
    /// </summary>
    /// <param name="track">The track</param>
    /// <param name="group">The title of its group; null for none</param>
    /// <returns>The item</returns>
    private CarItem Item(Track track, string? group = null)
    {
        return Item(new CarMediaId(CarNode.Track, track.Ref), track.Title,
            Formats.JoinedParts(track.Artist, track.Album), this.Art(track.ImageKey),
            CarItem.FlagPlayable, group);
    }

    /// <summary>
    /// A genre, which opens its albums in a grid
    /// </summary>
    /// <param name="genre">The genre</param>
    /// <returns>The item</returns>
    private CarItem Item(Genre genre)
    {
        return Item(new CarMediaId(CarNode.Genre, genre.Ref), genre.Name, null, null, CarItem.FlagBrowsable,
            childStyle: MediaConstants.DescriptionExtrasValueContentStyleGridItem);
    }

    /// <summary>
    /// A playlist, which opens its tracks
    /// </summary>
    /// <param name="playlist">The playlist</param>
    /// <param name="group">The title of its group; null for none</param>
    /// <returns>The item</returns>
    private CarItem Item(Playlist playlist, string? group = null)
    {
        return Item(new CarMediaId(CarNode.Playlist, playlist.Ref), playlist.Name, null, this.Art(playlist.ImageKey),
            CarItem.FlagBrowsable, group, MediaConstants.DescriptionExtrasValueContentStyleListItem);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The side in pixels of the images the car asks for
    /// </summary>
    public int ArtPixels { get; set; }

    #endregion
}
