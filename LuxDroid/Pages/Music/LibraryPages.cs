// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxDroid.Server;
using LuxHPA.Api;
using LuxHPA.Api.Presentation;
using System.Text.Json.Serialization.Metadata;
using LuxDroid.Design;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages.Music;

/// <summary>
/// The first pages of Library and Search, the shelves of Home, and the lists of the library they open in the tab in
/// front. The library and its lists have no search field: the search is the tab Search.
/// </summary>
public sealed class LibraryPages
{
    #region Class fields

    /// <summary>
    /// The services of the app
    /// </summary>
    private readonly IServiceProvider _services;

    /// <summary>
    /// LuxDSP as the phone sees it, with the control of the music server
    /// </summary>
    private readonly PhoneServer _server;

    /// <summary>
    /// The API of LuxDSP
    /// </summary>
    private readonly LuxDspClient _client;

    /// <summary>
    /// What the rows do on the music server
    /// </summary>
    private readonly MusicCommands _commands;

    /// <summary>
    /// The rows of the items of the library and the pages they open
    /// </summary>
    private readonly MusicNavigator _navigator;

    /// <summary>
    /// The catalogs of the music server
    /// </summary>
    private readonly CatalogPages _catalogs;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The preferences of the app, which keep the order of each list of the library
    /// </summary>
    private readonly IPreferences _preferences;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the pages
    /// </summary>
    /// <param name="services">The services of the app</param>
    /// <param name="server">LuxDSP as the phone sees it, with the control of the music server</param>
    /// <param name="client">The API of LuxDSP</param>
    /// <param name="commands">What the rows do on the music server</param>
    /// <param name="navigator">The rows of the items of the library and the pages they open</param>
    /// <param name="texts">The texts of the app</param>
    public LibraryPages(
        IServiceProvider services, PhoneServer server, LuxDspClient client, MusicCommands commands, MusicNavigator navigator, IStringLocalizer<AppTexts> texts)
    {
        this._services = services;
        this._server = server;
        this._client = client;
        this._commands = commands;
        this._navigator = navigator;
        this._texts = texts;
        this._preferences = services.GetRequiredService<IPreferences>();
        this._catalogs = new CatalogPages(services, client, commands, navigator, texts);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// The first page of Library: its roots, read again when the music server changes; while LuxDSP is out of reach,
    /// the player of the phone
    /// </summary>
    /// <returns>The page</returns>
    public ListPage LibraryPage()
    {
        ListPage page = new ListPage(this._services, this._texts["tabs.library"], (_, _, _, _) =>
        {
            List<MediaItem> roots = [.. LibraryLayout.Roots(this._server.Info).Select(this.Section)];
            return Task.FromResult(new MediaPage(roots, roots.Count));
        }, back: false);
        object? shownInfo = this._server.Info;

        page.FollowReach(this._services);
        this._server.Changed += () =>
        {
            if (ReferenceEquals(shownInfo, this._server.Info))
                return;
            shownInfo = this._server.Info;
            page.Reload();
        };
        return page;
    }

    /// <summary>
    /// The first page of Search: the box, and the matches of its text in the library and the services
    /// </summary>
    /// <returns>The page</returns>
    public ListPage SearchPage()
    {
        return new ListPage(this._services, this._texts["tabs.search"], (_, _, text, token) => this._navigator.SearchAsync(text!, token),
            search: true, back: false);
    }

    /// <summary>
    /// The shelves of Home, in their order; none until the control of the music server is read
    /// </summary>
    /// <returns>The shelves</returns>
    public IReadOnlyList<Shelf> Shelves()
    {
        return [.. LibraryLayout.Shelves(this._server.Info).Select(this.Shelf)];
    }

    #endregion

    #region Private methods

    /// <summary>
    /// A shelf of Home, which opens its whole list in the tab Library
    /// </summary>
    /// <param name="section">What the shelf shows</param>
    /// <returns>The shelf</returns>
    private Shelf Shelf(LibrarySection section)
    {
        return section switch
        {
            LibrarySection.RecentlyPlayed => new Shelf(
                this._texts["player.roots.recently_played"],
                async token => (await this._client.LibraryAsync("recently-played", null, 0, LibraryLayout.SHELF_SIZE, ServerJsonContext.Default.PageAlbum, token)).Items
                    .Select(this._navigator.Row).ToList(),
                () => TabsPage.Shown.OpenInLibraryAsync(() => this.OpenAlbumsAsync(this._texts["player.roots.recently_played"], "recently-played"))),
            LibrarySection.RecentlyAdded => new Shelf(
                this._texts["player.roots.recently_added"],
                async token => (await this._client.LibraryAsync("new-music", null, 0, LibraryLayout.SHELF_SIZE, ServerJsonContext.Default.PageAlbum, token)).Items
                    .Select(this._navigator.Row).ToList(),
                () => TabsPage.Shown.OpenInLibraryAsync(() => this.OpenAlbumsAsync(this._texts["player.roots.recently_added"], "new-music"))),
            LibrarySection.FavoriteAlbums => new Shelf(
                this._texts["home.favoriteAlbums"],
                async token => (await this._client.BrowseAsync(this._commands.PlayerId, "favorite-albums", null, 0, LibraryLayout.SHELF_SIZE, ServerJsonContext.Default.PageAlbum, token)).Items
                    .Select(this._navigator.Row).ToList(),
                () => TabsPage.Shown.OpenInLibraryAsync(this.OpenFavoriteAlbumsAsync)),
            LibrarySection.Playlists => new Shelf(
                this._texts["player.library.playlists"],
                async token => (await this._client.LibraryAsync("playlists", null, 0, LibraryLayout.SHELF_SIZE, ServerJsonContext.Default.PagePlaylist, token)).Items
                    .Select(this._navigator.Row).ToList(),
                () => TabsPage.Shown.OpenInLibraryAsync(
                    () => this.OpenLibraryListAsync("player.library.playlists", "playlists", ServerJsonContext.Default.PagePlaylist, this._navigator.Row))),
            _ => throw new ArgumentOutOfRangeException(nameof(section), section, null),
        };
    }

    /// <summary>
    /// The row of a root of Library or of a list of the library, with its icon
    /// </summary>
    /// <param name="section">What the row opens</param>
    /// <returns>The row</returns>
    private MediaItem Section(LibrarySection section)
    {
        return section switch
        {
            LibrarySection.Library => this.Root("player.roots.library", LuxIcons.Library, this.OpenLibraryAsync),
            LibrarySection.Favorites => this.Root("player.roots.favorites", LuxIcons.Favorite, () => this._catalogs.OpenCatalogAsync(this._texts["player.roots.favorites"], "favorites")),
            LibrarySection.RecentlyAdded => this.Root("player.roots.recently_added", LuxIcons.RecentlyAdded, () => this.OpenAlbumsAsync(this._texts["player.roots.recently_added"], "new-music")),
            LibrarySection.RecentlyPlayed => this.Root("player.roots.recently_played", LuxIcons.RecentlyPlayed, () => this.OpenAlbumsAsync(this._texts["player.roots.recently_played"], "recently-played")),
            LibrarySection.Services => this.Root("player.roots.services", LuxIcons.Services, this._catalogs.OpenServicesAsync),
            LibrarySection.Radio => this.Root("player.roots.radio", LuxIcons.Radio, () => this._catalogs.OpenCatalogAsync(this._texts["player.roots.radio"], "radio")),
            LibrarySection.Artists => this.Root("player.library.artists", LuxIcons.Artist, () => this.OpenLibraryListAsync("player.library.artists", "artists", ServerJsonContext.Default.PageArtist, this._navigator.Row)),
            LibrarySection.Albums => this.Root("player.library.albums", LuxIcons.Album, () => this.OpenLibraryListAsync("player.library.albums", "albums", ServerJsonContext.Default.PageAlbum, this._navigator.Row)),
            LibrarySection.Tracks => this.Root("player.library.tracks", LuxIcons.TrackPlaceholder, () => this.OpenLibraryListAsync("player.library.tracks", "tracks", ServerJsonContext.Default.PageTrack, track => this._navigator.Row(track))),
            LibrarySection.Genres => this.Root("player.library.genres", LuxIcons.Genre, () => this.OpenLibraryListAsync("player.library.genres", "genres", ServerJsonContext.Default.PageGenre, this._navigator.Row)),
            LibrarySection.Playlists => this.Root("player.library.playlists", LuxIcons.Playlist, () => this.OpenLibraryListAsync("player.library.playlists", "playlists", ServerJsonContext.Default.PagePlaylist, this._navigator.Row)),
            _ => throw new ArgumentOutOfRangeException(nameof(section), section, null),
        };
    }

    /// <summary>
    /// The row of a root or of a fixed list, which opens it; a failure comes as a Snackbar
    /// </summary>
    /// <param name="title">The key of the title</param>
    /// <param name="icon">The icon</param>
    /// <param name="open">Opens the page</param>
    /// <returns>The row</returns>
    private MediaItem Root(string title, LuxIcon icon, Func<Task> open)
    {
        return new MediaItem(this._texts[title]) { Icon = icon, Opens = true, Open = () => this._commands.RunAsync("player.browseFailed", open) };
    }

    /// <summary>
    /// Opens the library: its fixed lists, without a search field, as the tab Search searches the library
    /// </summary>
    /// <returns>A task that completes once the page opened</returns>
    private Task OpenLibraryAsync()
    {
        List<MediaItem> lists = [.. LibraryLayout.Lists(this._server.Info).Select(this.Section)];

        return TabsPage.Shown.OpenAsync(new ListPage(
            this._services, this._texts["player.roots.library"], (_, _, _, _) => Task.FromResult(new MediaPage(lists, lists.Count))));
    }

    /// <summary>
    /// Opens Aggiunti di recente or Ascoltati di recente, without a search field
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="kind">The list of the library</param>
    /// <returns>A task that completes once the page opened</returns>
    private Task OpenAlbumsAsync(string title, string kind)
    {
        return TabsPage.Shown.OpenAsync(new ListPage(this._services, title, this.Paged(kind, ServerJsonContext.Default.PageAlbum, this._navigator.Row), albums: true));
    }

    /// <summary>
    /// Opens the favorite albums of the library
    /// </summary>
    /// <returns>A task that completes once the page opened</returns>
    private Task OpenFavoriteAlbumsAsync()
    {
        string playerId = this._commands.PlayerId;

        return TabsPage.Shown.OpenAsync(new ListPage(this._services, this._texts["home.favoriteAlbums"], async (offset, count, _, token) =>
        {
            Page<Album> page = await this._client.BrowseAsync(playerId, "favorite-albums", null, offset, count, ServerJsonContext.Default.PageAlbum, token);
            return new MediaPage(page.Items.Select(this._navigator.Row).ToList(), page.Total);
        }, albums: true));
    }

    /// <summary>
    /// Opens a list of the library, with the search button where the music server filters it by a text. The playlists of a
    /// music server that edits them have «+» in the bar, which asks for the name of a new empty playlist and reads the
    /// list again. The artists, the albums and the genres of a music server that indexes them have the strip of the
    /// initial letters, read in the order chosen. The artists, the albums, the genres and the playlists are masters: on a
    /// landscape tablet the item a row opens shows at their right.
    /// </summary>
    /// <param name="title">The key of the title</param>
    /// <param name="kind">The list of the library</param>
    /// <param name="type">The JSON of a page of the list</param>
    /// <param name="row">The row of an item</param>
    /// <typeparam name="T">The items of the list</typeparam>
    /// <returns>A task that completes once the page opened</returns>
    private Task OpenLibraryListAsync<T>(string title, string kind, JsonTypeInfo<Page<T>> type, Func<T, MediaItem> row)
    {
        SortChoice? sort = null;
        ListPage? page = null;

        // The tools follow what the music server offers: none before LuxDSP tells it
        ListTools? Tools()
        {
            ControlInfo? info = this._server.Info;
            List<LibrarySort>? offered;
            bool indexed;
            bool filtered;
            SortChoice chosen;
            IconButton? create = null;

            if (info is null)
                return null;
            offered = kind switch
            {
                "artists" => info.Sorts?.Artists,
                "albums" => info.Sorts?.Albums,
                "tracks" => info.Sorts?.Tracks,
                "genres" => info.Sorts?.Genres,
                "playlists" => info.Sorts?.Playlists,
                _ => null,
            };
            indexed = kind switch
            {
                "artists" => info.Indexes?.Artists == true,
                "albums" => info.Indexes?.Albums == true,
                "genres" => info.Indexes?.Genres == true,
                _ => false,
            };
            filtered = kind switch
            {
                "artists" => info.Filters?.Artists == true,
                "albums" => info.Filters?.Albums == true,
                "tracks" => info.Filters?.Tracks == true,
                "genres" => info.Filters?.Genres == true,
                "playlists" => info.Filters?.Playlists == true,
                _ => false,
            };
            chosen = new SortChoice(this._preferences, kind, offered ?? new List<LibrarySort>());
            sort = chosen;
            // The button reads the page again once the playlist is created
            if (kind == "playlists")
                create = new IconButton(LuxIcons.Add, this._texts["player.newPlaylist"], () => _ = this._commands.CreatePlaylistAsync(() => page!.Reload()));
            return new ListTools(chosen, indexed ? token => this._client.IndexAsync(kind, chosen.Current, token) : null, filtered, create);
        }

        page = new ListPage(this._services, this._texts[title], this.Paged(kind, type, row, () => sort?.Current), tools: Tools,
            albums: kind == "albums", master: kind is "artists" or "albums" or "genres" or "playlists");
        return TabsPage.Shown.OpenAsync(page);
    }

    /// <summary>
    /// A list of the library a page at a time, filtered by the text searched where there is one
    /// </summary>
    /// <param name="kind">The list of the library</param>
    /// <param name="type">The JSON of a page of the list</param>
    /// <param name="row">The row of an item</param>
    /// <param name="sort">Reads the order of the list; null for the order of the music server</param>
    /// <typeparam name="T">The items of the list</typeparam>
    /// <returns>The loader of the list</returns>
    private MediaLoader Paged<T>(string kind, JsonTypeInfo<Page<T>> type, Func<T, MediaItem> row, Func<LibrarySort?>? sort = null)
    {
        return async (offset, count, text, token) =>
        {
            Page<T> page = await this._client.LibraryAsync(kind, null, offset, count, type, token, sort?.Invoke(), text);
            return new MediaPage(page.Items.Select(row).ToList(), page.Total);
        };
    }

    #endregion
}
