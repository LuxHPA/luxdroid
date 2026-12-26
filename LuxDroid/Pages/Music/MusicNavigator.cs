// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxDroid.Server;
using LuxHPA.Api;
using LuxHPA.Api.Presentation;
using System.Globalization;
using LuxDroid.Design;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages.Music;

/// <summary>
/// The items of the library as rows of the music tabs and the pages they open in the tab in front: artists, albums,
/// tracks, genres and playlists, each detail with its heading, and the search in the library and the services. Go to
/// album and Go to artist open the item of the library, or a search for its name when the music server does not tell
/// which one it is.
/// </summary>
public sealed class MusicNavigator
{
    #region Constants

    /// <summary>
    /// The matches of each group of the search
    /// </summary>
    public const int SEARCH_GROUP_SIZE = 50;

    #endregion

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
    /// The labels of numbers
    /// </summary>
    private readonly Formats _formats;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// Reads the time played of the track of the player, for the rows of tracks
    /// </summary>
    private readonly Func<string> _elapsed;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the navigator
    /// </summary>
    /// <param name="services">The services of the app</param>
    /// <param name="server">LuxDSP as the phone sees it, with the control of the music server</param>
    /// <param name="client">The API of LuxDSP</param>
    /// <param name="commands">What the rows do on the music server</param>
    /// <param name="texts">The texts of the app</param>
    public MusicNavigator(IServiceProvider services, PhoneServer server, LuxDspClient client, MusicCommands commands, IStringLocalizer<AppTexts> texts)
    {
        this._services = services;
        this._server = server;
        this._client = client;
        this._commands = commands;
        this._formats = services.GetRequiredService<Formats>();
        this._texts = texts;
        this._elapsed = () => Formats.TrackTimeLabel(services.GetRequiredService<Pages.Player.PhoneStatus>().TrackPosition);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Opens the album of the current track of the player, or the search for it
    /// </summary>
    /// <param name="track">The track</param>
    /// <returns>A task that completes once the page opened</returns>
    public Task GoToAlbumAsync(NowPlaying track)
    {
        return this.GoToAlbumAsync(track.AlbumRef, track.Line3 ?? track.Line1, track.Line2, track.ImageKey, track.ArtistRef);
    }

    /// <summary>
    /// Opens the artist of the current track of the player, or the search for it
    /// </summary>
    /// <param name="track">The track</param>
    /// <returns>A task that completes once the page opened</returns>
    public Task GoToArtistAsync(NowPlaying track)
    {
        return this.GoToArtistAsync(track.ArtistRef, track.Line2 ?? track.Line1);
    }

    /// <summary>
    /// The matches of a search in the library and the services, in the groups Artists, Albums, Tracks and
    /// Playlists; an empty group is left out
    /// </summary>
    /// <param name="text">The text searched</param>
    /// <param name="cancellationToken">Stops the search</param>
    /// <returns>The rows, with the heading of each group</returns>
    public async Task<MediaPage> SearchAsync(string text, CancellationToken cancellationToken)
    {
        string playerId = this._commands.PlayerId;
        Task<Page<Artist>> artists = this._client.BrowseAsync(playerId, "search/artists", text, 0, SEARCH_GROUP_SIZE, ServerJsonContext.Default.PageArtist, cancellationToken);
        Task<Page<Album>> albums = this._client.BrowseAsync(playerId, "search/albums", text, 0, SEARCH_GROUP_SIZE, ServerJsonContext.Default.PageAlbum, cancellationToken);
        Task<Page<Track>> tracks = this._client.BrowseAsync(playerId, "search/tracks", text, 0, SEARCH_GROUP_SIZE, ServerJsonContext.Default.PageTrack, cancellationToken);
        Task<Page<Playlist>> playlists = this._client.BrowseAsync(playerId, "search/playlists", text, 0, SEARCH_GROUP_SIZE, ServerJsonContext.Default.PagePlaylist, cancellationToken);
        List<MediaItem> rows = new List<MediaItem>();

        this.AddGroup(rows, "player.library.artists", (await artists).Items.Select(this.Row));
        this.AddGroup(rows, "player.library.albums", (await albums).Items.Select(this.Row));
        this.AddGroup(rows, "player.library.tracks", (await tracks).Items.Select(track => this.Row(track)));
        this.AddGroup(rows, "player.library.playlists", (await playlists).Items.Select(this.Row));
        return new MediaPage(rows, rows.Count);
    }

    /// <summary>
    /// The row of an artist, which opens it
    /// </summary>
    /// <param name="artist">The artist</param>
    /// <returns>The row</returns>
    public MediaItem Row(Artist artist)
    {
        return new MediaItem(artist.Name)
        {
            ImageKey = artist.ImageKey,
            Icon = LuxIcons.Artist,
            Person = true,
            Opens = true,
            Open = () => this.OpenArtistAsync(artist.Ref, this.Header(artist)),
            Actions = this.Actions(artist),
        };
    }

    /// <summary>
    /// The row of an album, which opens it
    /// </summary>
    /// <param name="album">The album</param>
    /// <returns>The row</returns>
    public MediaItem Row(Album album)
    {
        // A row shows one format: an album of mixed formats shows none, and its details tell them
        string format = album.MixedFormats ? string.Empty : this._formats.AlbumLabel(album.Codec, album.SampleRate, album.BitDepth, false, false);

        return new MediaItem(album.Title, album.Artist)
        {
            ImageKey = album.ImageKey,
            Icon = LuxIcons.Album,
            Trailing = string.IsNullOrEmpty(format) ? null : format,
            FormatRef = string.IsNullOrEmpty(format) && !album.MixedFormats && !album.FromService && this._server.Info?.AlbumFormats == true ? album.Ref : null,
            Opens = true,
            Open = () => this.OpenAlbumAsync(album.Ref, this.Header(album)),
            Actions = this.Actions(album),
            ActionFacts = album.FromService ? null : token => this.AlbumFactsAsync(album.Ref, true, token),
            Plays = now => now.AlbumRef == album.Ref,
        };
    }

    /// <summary>
    /// The row of a track: a tap plays it, or the album or playlist it is in from it
    /// </summary>
    /// <param name="track">The track</param>
    /// <param name="play">What a tap does; null plays the track alone</param>
    /// <returns>The row</returns>
    public MediaItem Row(Track track, Func<Task>? play = null)
    {
        return new MediaItem(track.Title, Formats.JoinedParts(track.Artist, track.Album))
        {
            ImageKey = track.ImageKey,
            Trailing = track.Duration.HasValue ? Formats.TrackTimeLabel(track.Duration.Value) : null,
            Elapsed = this._elapsed,
            Open = play ?? (() => this._commands.PlayAsync(track.Ref, ItemAction.PlayNow)),
            Actions = this.Actions(track),
            Plays = string.IsNullOrEmpty(track.Ref) ? null : now => now.Ref == track.Ref,
        };
    }

    /// <summary>
    /// The row of a genre, which opens it
    /// </summary>
    /// <param name="genre">The genre</param>
    /// <returns>The row</returns>
    public MediaItem Row(Genre genre)
    {
        return new MediaItem(genre.Name)
        {
            Icon = LuxIcons.Genre,
            Opens = true,
            Open = () => this.OpenGenreAsync(genre.Ref, this.Header(genre)),
            Actions = this.Actions(genre),
        };
    }

    /// <summary>
    /// The row of a playlist, which opens it; an editable one is renamed and deleted from its menu
    /// </summary>
    /// <param name="playlist">The playlist</param>
    /// <returns>The row</returns>
    public MediaItem Row(Playlist playlist)
    {
        return new MediaItem(playlist.Name, playlist.TrackCount.HasValue ? this._formats.TracksLabel(playlist.TrackCount.Value) : null)
        {
            ImageKey = playlist.ImageKey,
            Icon = LuxIcons.Playlist,
            Opens = true,
            Open = () => this.OpenPlaylistAsync(playlist),
            Actions = this.Actions(playlist, () => TabsPage.Shown.ReloadFront()),
        };
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Adds to <paramref name="rows"/> the group of <paramref name="items"/> under its heading; an empty group
    /// is left out
    /// </summary>
    /// <param name="rows">The rows of the search</param>
    /// <param name="title">The key of the title of the group</param>
    /// <param name="items">The rows of the group</param>
    private void AddGroup(List<MediaItem> rows, string title, IEnumerable<MediaItem> items)
    {
        List<MediaItem> group = items.ToList();

        if (group.Count == 0)
            return;

        rows.Add(new MediaItem(this._texts[title]) { Heading = true });
        rows.AddRange(group);
    }

    /// <summary>
    /// Opens the search with <paramref name="text"/> in the box
    /// </summary>
    /// <param name="text">The text searched</param>
    /// <returns>A task that completes once the page opened</returns>
    private Task OpenSearchAsync(string text)
    {
        return TabsPage.Shown.OpenAsync(new ListPage(
            this._services, this._texts["player.search"], (_, _, searched, token) => this.SearchAsync(searched!, token),
            search: true, text: text));
    }

    /// <summary>
    /// Opens an artist: its albums
    /// </summary>
    /// <param name="artistRef">The artist</param>
    /// <param name="header">The heading of the artist, from what opened it</param>
    /// <returns>A task that completes once the page opened</returns>
    private Task OpenArtistAsync(string artistRef, DetailHeader header)
    {
        return TabsPage.Shown.OpenAsync(new ListPage(this._services, header.Title, async (offset, count, _, token) =>
        {
            ArtistDetail detail = await this._client.LibraryAsync("artists", artistRef, offset, count, ServerJsonContext.Default.ArtistDetail, token);
            Artist artist = detail.Artist;
            return new MediaPage(detail.Albums.Items.Select(this.Row).ToList(), detail.Albums.Total, this.Header(artist));
        }, header: header, albums: true));
    }

    /// <summary>
    /// Opens an album: its tracks with their numbers, by disc when it has more than one, a tap playing the album
    /// from the track; under them, an album of the library has the shelves of the other albums of its artist and of the
    /// albums similar to it
    /// </summary>
    /// <param name="albumRef">The album</param>
    /// <param name="header">The heading of the album, from what opened it</param>
    /// <returns>A task that completes once the page opened</returns>
    private Task OpenAlbumAsync(string albumRef, DetailHeader header)
    {
        DiscHeadings discs = new DiscHeadings();

        return TabsPage.Shown.OpenAsync(new ListPage(this._services, header.Title, async (offset, count, _, token) =>
        {
            AlbumDetail detail = await this._client.LibraryAsync("albums", albumRef, offset, count, ServerJsonContext.Default.AlbumDetail, token);
            Album album = detail.Album;
            List<Track> tracks = detail.Tracks.Items;
            List<MediaItem> rows = new List<MediaItem>();

            if (offset == 0)
                discs.Start(tracks.Select(track => track.Disc).ToList());
            for (int index = 0; index < tracks.Count; index++)
            {
                Track track = tracks[index];
                int from = offset + index;
                if (discs.Heads(track.Disc))
                    rows.Add(new MediaItem(this._texts["player.disc", track.Disc!.Value]) { Heading = true });
                rows.Add(this.Row(track, () => this._commands.PlayAsync(album.Ref, ItemAction.PlayNow, from)) with
                {
                    Subtitle = track.Artist != album.Artist ? track.Artist : null,
                    ImageKey = null,
                    Icon = null,
                    Number = track.Number?.ToString(CultureInfo.CurrentCulture) ?? string.Empty,
                });
            }

            return new MediaPage(rows, detail.Tracks.Total, this.Header(album), album.FromService ? null : reading => this.AlbumShelvesAsync(album, reading));
        }, header: header));
    }

    /// <summary>
    /// Reads the shelves under the tracks of an album, at the same time: the other albums of its artist and the albums
    /// similar to it, each with «see all» for the whole list, as cells under the title of the shelf
    /// </summary>
    /// <param name="album">The album</param>
    /// <param name="token">Stops the reading</param>
    /// <returns>The shelves, in their order</returns>
    private async Task<IReadOnlyList<ShelfItems>> AlbumShelvesAsync(Album album, CancellationToken token)
    {
        Task<ArtistDetail>? others = album.ArtistRef is null
            ? null
            : this._client.AlbumListAsync(album.Ref, "artist-albums", 0, LibraryLayout.SHELF_SIZE, ServerJsonContext.Default.ArtistDetail, token);
        Task<Page<Album>> similar = this._client.AlbumListAsync(album.Ref, "similar", 0, LibraryLayout.SHELF_SIZE, ServerJsonContext.Default.PageAlbum, token);
        string similarTitle = this._texts["music.similarAlbums"];
        List<ShelfItems> shelves = new List<ShelfItems>();

        await Task.WhenAll(others ?? Task.CompletedTask, similar);
        if (others is not null)
        {
            string title = this._texts["music.moreFrom", (await others).Artist.Name];

            shelves.Add(new ShelfItems(title, [.. (await others).Albums.Items.Select(this.Row)], () => TabsPage.Shown.OpenAsync(new ListPage(this._services, title, async (offset, count, _, reading) =>
            {
                Page<Album> page = (await this._client.AlbumListAsync(album.Ref, "artist-albums", offset, count, ServerJsonContext.Default.ArtistDetail, reading)).Albums;
                return new MediaPage(page.Items.Select(this.Row).ToList(), page.Total);
            }, albums: true))));
        }
        shelves.Add(new ShelfItems(similarTitle, [.. (await similar).Items.Select(this.Row)], () => TabsPage.Shown.OpenAsync(new ListPage(this._services, similarTitle, async (offset, count, _, reading) =>
        {
            Page<Album> page = await this._client.AlbumListAsync(album.Ref, "similar", offset, count, ServerJsonContext.Default.PageAlbum, reading);
            return new MediaPage(page.Items.Select(this.Row).ToList(), page.Total);
        }, albums: true))));
        return shelves;
    }

    /// <summary>
    /// Opens a genre: its albums
    /// </summary>
    /// <param name="genreRef">The genre</param>
    /// <param name="header">The heading of the genre, from its row</param>
    /// <returns>A task that completes once the page opened</returns>
    private Task OpenGenreAsync(string genreRef, DetailHeader header)
    {
        return TabsPage.Shown.OpenAsync(new ListPage(this._services, header.Title, async (offset, count, _, token) =>
        {
            GenreDetail detail = await this._client.LibraryAsync("genres", genreRef, offset, count, ServerJsonContext.Default.GenreDetail, token);
            return new MediaPage(detail.Albums.Items.Select(this.Row).ToList(), detail.Albums.Total, this.Header(detail.Genre));
        }, header: header, albums: true));
    }

    /// <summary>
    /// Opens a playlist: a tap plays it from the track; an editable one moves and removes its tracks
    /// </summary>
    /// <param name="opened">The playlist, from its row</param>
    /// <returns>A task that completes once the page opened</returns>
    private Task OpenPlaylistAsync(Playlist opened)
    {
        string playlistRef = opened.Ref;
        bool editable = false;
        ListPage? page = null;

        page = new ListPage(this._services, opened.Name, async (offset, count, _, token) =>
        {
            PlaylistDetail detail = await this._client.LibraryAsync("playlists", playlistRef, offset, count, ServerJsonContext.Default.PlaylistDetail, token);
            Playlist playlist = detail.Playlist;
            List<MediaItem> rows = new List<MediaItem>(detail.Tracks.Items.Count);

            editable = playlist.Editable && this._server.Info is not null;
            for (int index = 0; index < detail.Tracks.Items.Count; index++)
            {
                int from = offset + index;
                rows.Add(this.Row(detail.Tracks.Items[index], () => this._commands.PlayAsync(playlist.Ref, ItemAction.PlayNow, from)) with
                {
                    Remove = editable ? () => this._commands.EditPlaylistAsync(playlist.Ref, new PlaylistEdit.RemoveTrack(from), page!.Reload) : null,
                });
            }

            return new MediaPage(rows, detail.Tracks.Total, this.Header(playlist));
        }, move: (from, to) => editable ? this._commands.EditPlaylistAsync(playlistRef, new PlaylistEdit.MoveTrack(from, to), () => { }) : Task.CompletedTask,
            header: this.Header(opened));
        return TabsPage.Shown.OpenAsync(page);
    }

    /// <summary>
    /// The heading of an artist: Play now plays it
    /// </summary>
    /// <param name="artist">The artist</param>
    /// <returns>The heading</returns>
    private DetailHeader Header(Artist artist)
    {
        return new DetailHeader(artist.Name, null, artist.ImageKey, LuxIcons.Artist, this._texts["player.actions.play_now"],
            () => this._commands.PlayAsync(artist.Ref, ItemAction.PlayNow), this.Actions(artist), Person: true);
    }

    /// <summary>
    /// The heading of an album, with its artist: Play now plays it, its menu also goes to the artist and, for an album
    /// of the library, opens its information, whose year, tracks, duration and format the heading shows
    /// </summary>
    /// <param name="album">The album</param>
    /// <returns>The heading</returns>
    private DetailHeader Header(Album album)
    {
        return new DetailHeader(
            album.Title, album.Artist, album.ImageKey, LuxIcons.Album, this._texts["player.actions.play_now"],
            () => this._commands.PlayAsync(album.Ref, ItemAction.PlayNow), this.Actions(album))
        {
            Facts = album.FromService ? null : token => this.AlbumFactsAsync(album.Ref, false, token),
            ActionFacts = album.FromService ? null : token => this.AlbumFactsAsync(album.Ref, true, token),
        };
    }

    /// <summary>
    /// Reads the information of an album of the library: for its heading the year, the tracks, the duration and the
    /// format, for the head of its action sheet the tracks and the format, each only when the music server has it
    /// </summary>
    /// <param name="albumRef">The album</param>
    /// <param name="head">The data are for the head of the action sheet</param>
    /// <param name="cancellationToken">Stops the reading</param>
    /// <returns>The data</returns>
    private async Task<DetailFacts> AlbumFactsAsync(string albumRef, bool head, CancellationToken cancellationToken)
    {
        AlbumInfo info = await this._client.AlbumInfoAsync(albumRef, cancellationToken);
        List<string> facts = new List<string>();
        string format = this._formats.AlbumLabel(info.Codec, info.SampleRate, info.BitDepth, info.MixedFormats, !head);

        if (!head && info.Year is int year)
            facts.Add(year.ToString(CultureInfo.CurrentCulture));
        if (info.Tracks is int tracks)
            facts.Add(this._formats.TracksLabel(tracks));
        if (!head && info.Duration is double duration)
            facts.Add(Formats.TrackTimeLabel(duration));
        return new DetailFacts(facts, string.IsNullOrEmpty(format) ? null : format);
    }

    /// <summary>
    /// The heading of a genre: Play now plays it
    /// </summary>
    /// <param name="genre">The genre</param>
    /// <returns>The heading</returns>
    private DetailHeader Header(Genre genre)
    {
        return new DetailHeader(genre.Name, null, null, LuxIcons.Genre, this._texts["player.actions.play_now"],
            () => this._commands.PlayAsync(genre.Ref, ItemAction.PlayNow), this.Actions(genre));
    }

    /// <summary>
    /// The heading of a playlist, with the count of its tracks: Play now plays it, its menu also renames and deletes an
    /// editable one, which closes once deleted
    /// </summary>
    /// <param name="playlist">The playlist</param>
    /// <returns>The heading</returns>
    private DetailHeader Header(Playlist playlist)
    {
        List<RowAction> actions = this.Actions(playlist, async () =>
        {
            await TabsPage.Shown.GoBackAsync();
            TabsPage.Shown.ReloadFront();
        });
        return new DetailHeader(playlist.Name, playlist.TrackCount.HasValue ? this._formats.TracksLabel(playlist.TrackCount.Value) : null, playlist.ImageKey, LuxIcons.Playlist,
            this._texts["player.actions.play_now"], () => this._commands.PlayAsync(playlist.Ref, ItemAction.PlayNow), actions);
    }

    /// <summary>
    /// Opens the album of the library with <paramref name="albumRef"/>, or the search for <paramref name="title"/>
    /// without it; from the player, the player closes first
    /// </summary>
    /// <param name="albumRef">The album; null when the music server does not tell it</param>
    /// <param name="title">The title of the album</param>
    /// <param name="artist">The artist of the album</param>
    /// <param name="imageKey">The key of the cover</param>
    /// <param name="artistRef">The artist in the library; null when the music server does not tell it</param>
    /// <returns>A task that completes once the page opened</returns>
    private Task GoToAlbumAsync(string? albumRef, string title, string? artist, string? imageKey, string? artistRef)
    {
        return this.GoToAsync(albumRef, title, itemRef => this.OpenAlbumAsync(
            itemRef, this.Header(new Album(itemRef, title, artist, null, imageKey, false, false, artistRef))));
    }

    /// <summary>
    /// Opens the artist of the library with <paramref name="artistRef"/>, or the search for <paramref name="name"/>
    /// without it; from the player, the player closes first
    /// </summary>
    /// <param name="artistRef">The artist; null when the music server does not tell it</param>
    /// <param name="name">The name of the artist</param>
    /// <returns>A task that completes once the page opened</returns>
    private Task GoToArtistAsync(string? artistRef, string name)
    {
        return this.GoToAsync(artistRef, name, itemRef => this.OpenArtistAsync(itemRef, this.Header(new Artist(itemRef, name, null, false, false))));
    }

    /// <summary>
    /// Opens the item of the library with <paramref name="itemRef"/>, or the search for
    /// <paramref name="name"/> without it; from the player, the player closes first
    /// </summary>
    /// <param name="itemRef">The item; null when the music server does not tell it</param>
    /// <param name="name">The name of the item</param>
    /// <param name="open">Opens the item</param>
    /// <returns>A task that completes once the page opened</returns>
    private async Task GoToAsync(string? itemRef, string name, Func<string, Task> open)
    {
        while (TabsPage.Shown.TabNavigation.ModalStack.Count > 0)
            await TabsPage.Shown.TabNavigation.PopModalAsync();
        await (itemRef is null ? this.OpenSearchAsync(name) : open(itemRef));
    }

    /// <summary>
    /// The actions of an artist
    /// </summary>
    /// <param name="artist">The artist</param>
    /// <returns>The actions</returns>
    private List<RowAction> Actions(Artist artist)
    {
        return [.. MusicActions.Of(artist, this._server.Info).Select(action => this._commands.ItemRow(action, artist.Ref))];
    }

    /// <summary>
    /// The actions of an album
    /// </summary>
    /// <param name="album">The album</param>
    /// <returns>The actions</returns>
    private List<RowAction> Actions(Album album)
    {
        return [.. MusicActions.Of(album, this._server.Info).Select(action => action switch
        {
            MusicAction.GoToArtist => new RowAction(
                this._texts["music.goToArtist"], () => this.GoToArtistAsync(album.ArtistRef, album.Artist ?? album.Title), Icon: LuxIcons.GoToArtist, Detail: album.Artist),
            MusicAction.Info => this._commands.AlbumInfoRow(album),
            _ => this._commands.ItemRow(action, album.Ref),
        })];
    }

    /// <summary>
    /// The actions of a track
    /// </summary>
    /// <param name="track">The track</param>
    /// <returns>The actions</returns>
    private List<RowAction> Actions(Track track)
    {
        return [.. MusicActions.Of(track, this._server.Info).Select(action => action switch
        {
            MusicAction.GoToAlbum => new RowAction(
                this._texts["music.goToAlbum"],
                () => this.GoToAlbumAsync(track.AlbumRef, track.Album ?? track.Title, track.Artist, track.ImageKey, track.ArtistRef), Icon: LuxIcons.GoToAlbum),
            MusicAction.GoToArtist => new RowAction(
                this._texts["music.goToArtist"], () => this.GoToArtistAsync(track.ArtistRef, track.Artist ?? track.Title), Icon: LuxIcons.GoToArtist, Detail: track.Artist),
            _ => this._commands.ItemRow(action, track.Ref),
        })];
    }

    /// <summary>
    /// The actions of a genre
    /// </summary>
    /// <param name="genre">The genre</param>
    /// <returns>The actions</returns>
    private List<RowAction> Actions(Genre genre)
    {
        return [.. MusicActions.Of(genre, this._server.Info).Select(action => this._commands.ItemRow(action, genre.Ref))];
    }

    /// <summary>
    /// The actions of a playlist
    /// </summary>
    /// <param name="playlist">The playlist</param>
    /// <param name="deleted">Runs once the playlist is deleted</param>
    /// <returns>The actions</returns>
    private List<RowAction> Actions(Playlist playlist, Action deleted)
    {
        ControlInfo? info = this._server.Info;

        return [.. MusicActions.Of(playlist, info).Select(action => action switch
        {
            MusicAction.Rename => this._commands.RenamePlaylistRow(playlist),
            MusicAction.Delete => this._commands.DeletePlaylistRow(playlist, info!.MusicServerName, deleted),
            _ => this._commands.ItemRow(action, playlist.Ref),
        })];
    }

    #endregion
}
