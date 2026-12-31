// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Server;
using LuxHPA.Api;
using LuxHPA.Api.Presentation;
using System.Collections.ObjectModel;
using LuxDroid.Design;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;
using AndroidX.RecyclerView.Widget;

namespace LuxDroid.Pages.Music;

/// <summary>
/// What a list of the music tabs reads: a page of rows from an offset, for the text searched when the list
/// searches
/// </summary>
/// <param name="offset">The first row</param>
/// <param name="count">The rows asked</param>
/// <param name="text">The text searched; null without a search</param>
/// <param name="cancellationToken">Stops the reading</param>
public delegate Task<MediaPage> MediaLoader(int offset, int count, string? text, CancellationToken cancellationToken);

/// <summary>
/// A page of the music tabs that reads its items again after an edit of one of them, as a playlist renamed from its
/// menu
/// </summary>
public interface IReloadable
{
    /// <summary>
    /// Reads the items again
    /// </summary>
    void Reload();
}

/// <summary>
/// The tools of a list of the library, which follow what the music server offers
/// </summary>
/// <param name="Sort">The order of the list, which the loader reads; the header offers the choice when the music server
/// sorts the list in more than one way</param>
/// <param name="Index">Reads where each initial letter starts in the order of the loader, for the strip of the letters;
/// null for a list without it</param>
/// <param name="Filtered">The music server filters the list by a text: the header has the search button after the
/// order, which shows the search field in the place of the title, and the loader reads the matches of its text; while a
/// text is searched the list has no strip of the letters</param>
/// <param name="Action">A button of the header for the list, after the order and the search, as the one that creates a
/// playlist; null for none</param>
public sealed record ListTools(SortChoice Sort, Func<CancellationToken, Task<List<IndexLetter>>>? Index, bool Filtered, View? Action);

/// <summary>
/// A page of the music tabs: the header with the title and the order of a list that offers more than one, or the
/// search field of a search; the heading of a detail, which carries its title; the rows a page of 100 at a time while
/// scrolling. In an editable list the rows move by dragging. A list of the library the music server indexes has the
/// strip of the initial letters, read together with the first rows and shown with them: a letter already read scrolls
/// to its row, another one reads the rows from it once the finger lifts, and the rows before are read a page at a time,
/// then while scrolling up. Without rows the page shows the loading thread while it reads, the empty state, or the failure with
/// Riprova: under the heading of a detail, which shows the item from the start, otherwise over the list, as
/// CollectionView of Android loses rows inserted while a footer view changes. For the same reason the shelves of a
/// detail, read with its first page, come under the last row only once all the rows and the shelves are read, and stay:
/// those with items, without any when none has them. The body of a detail of rows reaches the right edge of the window,
/// as on Home, so that its shelves run out of it; its heading and its rows keep <c>content.right</c>.
/// </summary>
public sealed class ListPage : AppPage, IReloadable
{
    #region Constants

    /// <summary>
    /// The rows read at a time
    /// </summary>
    public const int PAGE_SIZE = 100;

    /// <summary>
    /// The albums whose formats are read at a time
    /// </summary>
    private const int FORMATS_SIZE = 200;

    /// <summary>
    /// The distance of the first cells of a grid without a heading from the header
    /// </summary>
    private const double GRID_TOP = LuxSpace.Space14;

    #endregion

    #region Class fields

    /// <summary>
    /// What the list reads
    /// </summary>
    private readonly MediaLoader _loader;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The images of the music server
    /// </summary>
    private readonly MusicServerImages _images;

    /// <summary>
    /// The log
    /// </summary>
    private readonly ILogger<ListPage> _logger;

    /// <summary>
    /// LuxDSP as the phone sees it, with the track of its player
    /// </summary>
    private readonly PhoneServer _server;

    /// <summary>
    /// LuxDSP, for the formats of the albums read apart from their rows
    /// </summary>
    private readonly LuxDspClient _client;

    /// <summary>
    /// The labels of numbers and rates
    /// </summary>
    private readonly Formats _formats;

    /// <summary>
    /// The rows read
    /// </summary>
    private readonly ObservableCollection<MediaItem> _items = new ObservableCollection<MediaItem>();

    /// <summary>
    /// The list of the rows
    /// </summary>
    private readonly CollectionView _list;

    /// <summary>
    /// The loading thread of the next page being read, at the end of the rows
    /// </summary>
    private readonly LoadingThread _paging = new LoadingThread { IsVisible = false, VerticalOptions = LayoutOptions.End, InputTransparent = true };

    /// <summary>
    /// The search field of a search, which reads only the matches of its text, or of a list the music server filters,
    /// which reads the whole list while it is empty; null for any other list
    /// </summary>
    private SearchField? _search;

    /// <summary>
    /// The list reads the whole list while its search field is empty: the music server filters it
    /// </summary>
    private bool _filtered;

    /// <summary>
    /// The loading thread, the empty state or the failure, and Riprova, while there are no rows
    /// </summary>
    private readonly ListStatus _status;

    /// <summary>
    /// The order of a list of the library; null for a list without a choice of order
    /// </summary>
    private SortChoice? _sort;

    /// <summary>
    /// Reads the tools of a list of the library, until the music server tells what it offers; null once the page has
    /// them, or for a list without them
    /// </summary>
    private Func<ListTools?>? _tools;

    /// <summary>
    /// The rows, the states and the strip of the letters, one over the other
    /// </summary>
    private readonly Grid _grid = new Grid();

    /// <summary>
    /// The body reaches the right edge of the window: a detail of rows, whose shelves run out of it
    /// </summary>
    private readonly bool _toEdge;

    /// <summary>
    /// The heading of a detail; null for a list without one
    /// </summary>
    private readonly DetailHeaderView? _header;

    /// <summary>
    /// Reads the data the heading of a detail shows beside its image; null for a list without them
    /// </summary>
    private readonly Func<CancellationToken, Task<DetailFacts>>? _facts;

    /// <summary>
    /// Stops the reading under way
    /// </summary>
    private CancellationTokenSource _reading = new CancellationTokenSource();

    /// <summary>
    /// Reads where each initial letter starts; null for a list without the strip
    /// </summary>
    private Func<CancellationToken, Task<List<IndexLetter>>>? _indexLoader;

    /// <summary>
    /// The strip of the initial letters; null for a list without it
    /// </summary>
    private LetterIndexView? _index;

    /// <summary>
    /// The items read, which start past 0 after a jump to a letter
    /// </summary>
    private readonly ListWindow _window = new ListWindow();

    /// <summary>
    /// The edits of the rows of an editable list
    /// </summary>
    private readonly PlacedEdits _edits = new PlacedEdits();

    /// <summary>
    /// The page before the rows read is being read
    /// </summary>
    private bool _earlier;

    /// <summary>
    /// The last row of the list is read
    /// </summary>
    private bool _ended;

    /// <summary>
    /// The shelves of a detail are being read, or were read
    /// </summary>
    private bool _shelvesAsked;

    /// <summary>
    /// The shelves of a detail, once read; null before
    /// </summary>
    private IReadOnlyList<ShelfItems>? _shelves;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page
    /// </summary>
    /// <param name="services">The services of the app</param>
    /// <param name="title">The title</param>
    /// <param name="loader">What the list reads</param>
    /// <param name="search">The list is a search: the box stands over it, and the list reads only the matches of its
    /// text, nothing with the box empty</param>
    /// <param name="text">The text searched at the start</param>
    /// <param name="back">The page has a way back: false for the first page of a tab</param>
    /// <param name="move">Moves a row of an editable list from an index to another</param>
    /// <param name="header">The heading of a detail, from what opened it, which the item read replaces; null for a
    /// list without one. The heading carries the title of a detail, and the header shows it once it scrolled under
    /// it.</param>
    /// <param name="tools">Reads the tools of a list of the library, null while the music server has not told what it
    /// offers: a page opened before takes them, and reads its rows again, once it has; null for a list without
    /// them</param>
    /// <param name="albums">The list holds only albums, shown as cells of a grid</param>
    /// <param name="master">The list is a master: on a landscape tablet the item a row opens shows at its right, the
    /// row marked as chosen; a search always is</param>
    public ListPage(
        IServiceProvider services, string title, MediaLoader loader, bool search = false, string? text = null,
        bool back = true, Func<int, int, Task>? move = null,
        DetailHeader? header = null, Func<ListTools?>? tools = null, bool albums = false, bool master = false)
        : base(search ? null : title, back, header is not null, search || master)
    {
        // The page keeps its title also when the search field stands in its place
        this.Title = title;
        this._loader = loader;
        this._tools = tools;
        this._texts = services.GetRequiredService<IStringLocalizer<AppTexts>>();
        this._images = services.GetRequiredService<MusicServerImages>();
        this._logger = services.GetRequiredService<ILogger<ListPage>>();
        this._server = services.GetRequiredService<PhoneServer>();
        this._client = services.GetRequiredService<LuxDspClient>();
        this._formats = services.GetRequiredService<Formats>();
        this._status = new ListStatus(this._texts["common.retry"], this.Reload);
        this._list = this.BuildList(move, albums);
        if (search)
        {
            this._search = new SearchField(this._texts["player.search"], this.Reload) { Text = text ?? string.Empty };
            this.Header.Field = this._search;
        }

        this._grid.Add(this._list, 0, 0);
        if (header is not null)
        {
            this._header = new DetailHeaderView(this._images, this._status);
            this._facts = header.Facts;
            this.ShowHeader(header);
            this._list.Header = this._header;
            // The glow of the action tile reaches past the left edge of the list, where MAUI clips the list at each layout
            this._list.HandlerChanged += (_, _) =>
            {
                if (this._list.Handler?.PlatformView is not RecyclerView rows)
                    return;
                rows.SetClipChildren(false);
                rows.LayoutChange += (_, _) => rows.ClipBounds = new Android.Graphics.Rect(-rows.Context!.Px(TileView.Reach), 0, rows.Width, rows.Height);
            };
        }
        else
        {
            this._grid.Add(this._status, 0, 0);
        }
        // The cells stand apart from the title, and scroll up under it; under a heading they stand a row gap from it
        if (this._list.ItemsLayout is CellGrid cellGrid)
        {
            double? top = header is null ? GRID_TOP : null;

            this._list.HandlerChanged += (_, _) =>
            {
                if (this._list.Handler?.PlatformView is RecyclerView cells)
                    cellGrid.Space(cells, top);
            };
        }
        // The heading and the rows of a detail keep content.right, which a turn of the screen changes; its shelves keep
        // it by themselves
        this._toEdge = header is not null && !albums;
        if (this._toEdge)
        {
            this._list.HandlerChanged += (_, _) =>
            {
                if (this._list.Handler?.PlatformView is RecyclerView rows)
                    rows.AddItemDecoration(new RowsEnd(this._list, services.GetRequiredService<WindowMetrics>()));
            };
            this._list.SizeChanged += (_, _) => (this._list.Handler?.PlatformView as RecyclerView)?.InvalidateItemDecorations();
        }
        this._grid.Add(this._paging, 0, 0);
        this.Body = this._grid;
        this.Contents.BodyToEdge = this._toEdge;
        this.Reload();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// While LuxDSP is out of reach, shows the player of the phone in place of the list and its header, as Home does:
    /// the dead wings, the address of LuxDSP, Riprova and the settings of the source
    /// </summary>
    /// <param name="services">The services of the app</param>
    public void FollowReach(IServiceProvider services)
    {
        bool? reachable = null;
        Action follow = () =>
        {
            bool now = this._server.Link != ServerLink.Unreachable;

            if (now == reachable)
                return;
            reachable = now;
            this.Header.IsVisible = now;
            this.Body = now ? this._grid : new Player.PlayerView(services, null);
            this.Contents.BodyToEdge = now && this._toEdge;
        };

        this._server.Changed += follow;
        follow();
    }

    /// <inheritdoc />
    public void Reload()
    {
        _ = this.ReloadAsync();
    }

    /// <summary>
    /// Edits the rows of an editable playlist, one edit at a time, and reads them again; an edit asked while they
    /// change is dropped with a Snackbar
    /// </summary>
    /// <param name="edit">The edit, on the places of the rows shown</param>
    /// <returns>A task that completes once the rows are read again</returns>
    public Task EditAsync(Func<Task> edit)
    {
        return this._edits.RunAsync(
            edit,
            this.ReloadAsync,
            () => Snackbars.ListChanged(this._texts, "player.playlistFailed", "playlist.changed"));
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    /// <remarks>
    /// The rows follow the track of the player while the page shows, and a list of the library opened before the music
    /// server told what it offers takes its tools as soon as it does
    /// </remarks>
    protected override void OnShown()
    {
        this._server.NowPlayingChanged += this.Mark;
        this._server.Changed += this.FollowServer;
        this.Mark();
        this.FollowServer();
    }

    /// <inheritdoc />
    protected override void OnHidden()
    {
        this._server.NowPlayingChanged -= this.Mark;
        this._server.Changed -= this.FollowServer;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Reads the rows again from the first one, with the tools of the list and the data of the heading
    /// </summary>
    /// <returns>A task that completes once the rows are read, or another reading replaced this one</returns>
    private Task ReloadAsync()
    {
        bool lettered;

        this.Equip();
        lettered = this._indexLoader is not null && string.IsNullOrWhiteSpace(this._search?.Text);
        // The letters are those of the whole list: a list filtered goes without them
        if (this._indexLoader is not null && !lettered)
            this._index!.Shown = false;
        Task rows = this.LoadAsync(0, true, lettered);
        // The data of the heading come apart from the rows, with the reading just started
        if (this._facts is not null)
            _ = this.LoadFactsAsync(this._facts, this._reading.Token);
        return rows;
    }

    /// <summary>
    /// Gives a list of the library its tools, once the music server tells what it offers: the order, the search, the
    /// button of the list and the strip of the letters
    /// </summary>
    /// <returns>True when the list took them now</returns>
    private bool Equip()
    {
        ListTools? tools = this._tools?.Invoke();

        if (tools is null)
            return false;

        this._tools = null;
        this._sort = tools.Sort;
        if (tools.Sort.Offered.Count > 1)
        {
            IconButton? order = null;
            order = new IconButton(LuxIcons.Sort, this._texts["music.sort"], () =>
            {
                if (order!.Handler?.PlatformView is Android.Views.View control)
                    this.ShowSorts(control);
            });
            this.Header.AddAction(order);
        }
        this._filtered = tools.Filtered;
        if (tools.Filtered)
        {
            bool searching = false;
            IconButton? searchButton = null;

            this._search = new SearchField(this._texts["player.search"], this.Reload);
            this.Header.Field = this._search;
            // The button, lit while open, shows the field in the place of the title; closed, the whole list comes back
            this.Header.FieldShown = false;
            searchButton = new IconButton(LuxIcons.Search, this._texts["player.search"], () =>
            {
                searching = !searching;
                searchButton!.Selected = searching;
                this.Header.FieldShown = searching;
                this._search!.Edit(searching);
                if (!searching && this._search.Text.Length > 0)
                {
                    this._search.Text = string.Empty;
                    this.Reload();
                }
            });
            this.Header.AddAction(searchButton);
        }
        if (tools.Action is not null)
            this.Header.AddAction(tools.Action);
        if (tools.Index is not null)
        {
            this._indexLoader = tools.Index;
            this._index = new LetterIndexView(this._texts["music.letters"], this.JumpTo, this._list);
            this._grid.Add(this._index, 0, 0);
        }
        return true;
    }

    /// <summary>
    /// Reads the rows again in the order and with the tools of a list of the library that has just taken them
    /// </summary>
    private void FollowServer()
    {
        if (this.Equip())
            this.Reload();
    }

    /// <summary>
    /// Marks the rows of the track of the player, and of its album, as the rows that play
    /// </summary>
    private void Mark()
    {
        NowPlaying? now = this._server.NowPlaying?.NowPlaying;

        for (int index = 0; index < this._items.Count; index++)
        {
            MediaItem marked = this.Marked(this._items[index], now);
            if (!ReferenceEquals(marked, this._items[index]))
                this._items[index] = marked;
        }
    }

    /// <summary>
    /// <paramref name="item"/> marked as the row that plays when the track of the player is it, or is on it; unmarked
    /// otherwise
    /// </summary>
    /// <param name="item">The item</param>
    /// <param name="now">The track of the player; null for none</param>
    /// <returns><paramref name="item"/> itself when its mark stays</returns>
    private MediaItem Marked(MediaItem item, NowPlaying? now)
    {
        bool current = now is not null && item.Plays?.Invoke(now) == true;

        return current == item.Current ? item : item with { Current = current };
    }

    /// <summary>
    /// The list of the rows: it reads the next rows near its end and, after a jump to a letter, the rows before near
    /// its top, and the header follows its scrolling. An editable list moves a dragged row on the music server, then reads
    /// the rows again.
    /// </summary>
    /// <param name="move">Moves a row of an editable list from an index to another; null for a list that is not
    /// editable</param>
    /// <param name="albums">The list holds only albums, shown as cells of a grid that fits its columns to its
    /// width</param>
    /// <returns>The list</returns>
    private CollectionView BuildList(Func<int, int, Task>? move, bool albums)
    {
        CollectionView list = new CollectionView
        {
            ItemsSource = this._items,
            ItemTemplate = albums ? new DataTemplate(() => new AlbumCell(this._images)) : new DataTemplate(() => new MediaRow(this._images)),
            RemainingItemsThreshold = 20,
        };

        if (albums)
        {
            CellGrid grid = new CellGrid();
            list.ItemsLayout = grid;
            // The columns are counted on the width of the content, the room of the letter strip included: a phone shows two
            list.SizeChanged += (_, _) => grid.Fit(list.Width + list.Margin.Right);
        }

        list.RemainingItemsThresholdReached += (_, _) =>
        {
            if (this._window.More)
                _ = this.LoadAsync(this._window.Next, false);
        };
        if (move is not null)
        {
            _ = new RowDrag<MediaItem>(list, this._items, (from, to) => _ = this.EditAsync(() => move(from, to)));
        }
        this.Contents.Follow(list);
        list.Scrolled += (_, scrolled) =>
        {
            if (this._header is not null)
                this.Contents.ShowHeader(scrolled.VerticalOffset > this._header.TitleBottom - PageHeader.SCROLLED_ROW);
            this._index?.Follow(this._window.First + scrolled.FirstVisibleItemIndex);
            // The rows before those read come as the first ones near the top, as the next ones near the end
            if (this._window.First > 0 && scrolled.FirstVisibleItemIndex < list.RemainingItemsThreshold)
                _ = this.LoadEarlierAsync();
        };
        return list;
    }

    /// <summary>
    /// Opens the menu of the order from its button: each order the music server offers, the one chosen picked; choosing
    /// another one reads the list again in it
    /// </summary>
    /// <param name="control">The button of the order</param>
    private void ShowSorts(Android.Views.View control)
    {
        IReadOnlyList<LibrarySort> offered = this._sort!.Offered;

        DropdownMenu.ShowFrom(
            control, [.. offered.Select(sort => this._texts[LibraryTools.TextKey(this._sort.List, sort)].Value)], offered.ToList().FindIndex(sort => sort == this._sort.Current),
            index =>
            {
                if (this._sort.Current == offered[index])
                    return;
                this._sort.Choose(offered[index]);
                this.Reload();
            },
            () => { });
    }

    /// <summary>
    /// Reads the page from <paramref name="offset"/>; a fresh page replaces the rows, as the first one or the one of a
    /// letter. With <paramref name="lettered"/> the strip of the letters is read at the same time and shows with the
    /// rows, so that the list does not move when it comes; without letters, or when they cannot be read, the list shows
    /// without it. A failure of the rows comes as a Snackbar with Riprova; without rows it also stays on the page, with
    /// Riprova.
    /// </summary>
    /// <param name="offset">The index in the list of the first row of the page</param>
    /// <param name="fresh">The page replaces the rows; false for a page that follows them</param>
    /// <param name="lettered">The strip of the letters is read again with the page</param>
    private async Task LoadAsync(int offset, bool fresh, bool lettered = false)
    {
        Task<List<IndexLetter>?>? letters = this.StartReading(offset, fresh, lettered);
        CancellationToken token = this._reading.Token;

        try
        {
            string? text = string.IsNullOrWhiteSpace(this._search?.Text) ? null : this._search.Text.Trim();
            if (text is null && this._search is not null && !this._filtered)
            {
                this._status.Loading = false;
                return;
            }

            MediaPage page = await this._loader(offset, PAGE_SIZE, text, token);
            List<IndexLetter>? read = letters is null ? null : await letters;
            if (token.IsCancellationRequested)
                return;

            this.Show(page, read, offset, fresh, text);
        }
        catch (Exception error)
        {
            if (token.IsCancellationRequested && error is OperationCanceledException)
                return;
            if (token.IsCancellationRequested)
                throw;

            if (!fresh)
                this._window.Fail();
            this._status.Message = this._items.Count == 0 ? this._texts["player.browseFailed"].Value : null;
            this._status.Cause = this._texts.Cause(error);
            this._status.Retry = this._items.Count == 0;
            this.Header.ActionsShown = this._items.Count > 0;
            Snackbars.Failure(
                this._texts, this._texts["player.browseFailed"], error, this._logger,
                new SnackbarAction(this._texts["common.retry"], () =>
                {
                    _ = fresh ? this.LoadAsync(offset, true, lettered) : this.LoadAsync(this._window.Next, false);
                }));
        }
        this._status.Loading = false;
        this._paging.IsVisible = false;
    }

    /// <summary>
    /// Starts the reading of a page: a fresh page stops the reading under way and empties the rows, and the strip of
    /// the letters read again leaves with the rows it served; the loading thread of the list, or the one of the next page,
    /// shows until the page comes
    /// </summary>
    /// <param name="offset">The index in the list of the first row of the page</param>
    /// <param name="fresh">The page replaces the rows; false for a page that follows them</param>
    /// <param name="lettered">The strip of the letters is read again with the page</param>
    /// <returns>The reading of the letters; null when they are not read again</returns>
    private Task<List<IndexLetter>?>? StartReading(int offset, bool fresh, bool lettered)
    {
        Task<List<IndexLetter>?>? letters = null;

        if (fresh)
        {
            this._reading.Cancel();
            this._reading = new CancellationTokenSource();
            this._items.Clear();
            this._window.Start(offset);
            this._edits.Reading();
            this._earlier = false;
        }
        if (lettered)
        {
            // The strip goes with the rows it served, and comes back with the new ones
            this._index!.Shown = false;
            letters = this.LoadIndexAsync(this._reading.Token);
        }
        this._window.Ask();
        this._ended = false;
        this._status.Loading = fresh;
        this._paging.IsVisible = !fresh;
        this._status.Message = null;
        this._status.Retry = false;
        this.Header.ActionsShown = true;
        return letters;
    }

    /// <summary>
    /// Shows a page read: the strip of the letters read with it, the heading of the item of a detail read with its
    /// first page, the rows after those shown and, without rows, the empty text; the rows of a letter then read the
    /// page before them
    /// </summary>
    /// <param name="page">The page</param>
    /// <param name="letters">The letters read with the page; null when none were read</param>
    /// <param name="offset">The index in the list of the first row of the page</param>
    /// <param name="fresh">The page replaced the rows</param>
    /// <param name="text">The text searched; null without a search</param>
    private void Show(MediaPage page, List<IndexLetter>? letters, int offset, bool fresh, string? text)
    {
        if (letters is not null && letters.Count > 0)
        {
            this._index!.Show(letters);
            this._index.Follow(this._window.First);
            this._index.Shown = true;
        }

        if (offset == 0 && page.Header is not null && this._header is not null)
        {
            // The heading of a detail shows the item read, which comes with the first page
            this.ShowHeader(page.Header);
            this.Header.Title = page.Header.Title;
        }
        NowPlaying? now = this._server.NowPlaying?.NowPlaying;

        foreach (MediaItem item in page.Items)
            this._items.Add(this.Marked(this.Choosable(item), now));
        _ = this.LoadFormatsAsync(page.Items, this._reading.Token);
        this._window.Add(page.Items.Count - page.Headings, page.Total);
        this._ended = !this._window.More;
        if (fresh)
            this._edits.Shown();
        if (offset == 0 && page.Shelves is not null && !this._shelvesAsked)
            _ = this.LoadShelvesAsync(page.Shelves, this._reading.Token);
        this.ShowShelves();
        if (this._items.Count > 0)
            this._status.Message = null;
        else if (text is null)
            this._status.Message = this._texts["player.listEmpty"].Value;
        else
            this._status.Message = this._texts["player.searchEmpty"].Value;
        // The rows of a letter start at the top of the list, which cannot scroll up to ask for those before
        if (fresh && this._window.First > 0)
            _ = this.LoadEarlierAsync();
    }

    /// <summary>
    /// Reads the formats of the albums of a page whose rows came without them, and gives each row its format in place;
    /// a failure is only logged, and the rows stay without
    /// </summary>
    /// <param name="page">The rows of the page</param>
    /// <param name="token">Stops the reading, with the one of the rows</param>
    /// <returns>A task that completes once the formats are shown</returns>
    private async Task LoadFormatsAsync(IReadOnlyList<MediaItem> page, CancellationToken token)
    {
        List<string> refs = page.Select(item => item.FormatRef).OfType<string>().Distinct().ToList();

        try
        {
            foreach (string[] chunk in refs.Chunk(FORMATS_SIZE))
            {
                List<AlbumFormat> read = await this._client.AlbumFormatsAsync(chunk, token);
                if (token.IsCancellationRequested)
                    return;

                foreach (AlbumFormat album in read)
                {
                    string? format = this._formats.AlbumLabel(album);
                    for (int index = 0; index < this._items.Count; index++)
                    {
                        if (this._items[index].FormatRef == album.Ref)
                            this._items[index] = this._items[index] with { Trailing = format, FormatRef = null };
                    }
                }
            }
        }
        catch (Exception error)
        {
            if (token.IsCancellationRequested && error is OperationCanceledException)
                return;
            if (!PhoneServer.IsUnavailable(error))
                throw;

            this._logger.LogWarning(error, "The formats of the albums could not be read");
        }
    }

    /// <summary>
    /// Reads the shelves of a detail and shows them once the last row is read too; a failure is only logged, and the
    /// page shows without them
    /// </summary>
    /// <param name="shelves">Reads the shelves</param>
    /// <param name="token">Stops the reading, with the one of the rows</param>
    /// <returns>A task that completes once the shelves are read</returns>
    private async Task LoadShelvesAsync(Func<CancellationToken, Task<IReadOnlyList<ShelfItems>>> shelves, CancellationToken token)
    {
        this._shelvesAsked = true;
        try
        {
            IReadOnlyList<ShelfItems> read = await shelves(token);
            // Shelves read for rows read again are read again with their first page
            if (token.IsCancellationRequested)
            {
                this._shelvesAsked = false;
                return;
            }

            this._shelves = read;
            this.ShowShelves();
        }
        catch (Exception error)
        {
            if (token.IsCancellationRequested && error is OperationCanceledException)
            {
                this._shelvesAsked = false;
                return;
            }
            if (!PhoneServer.IsUnavailable(error))
                throw;

            this._logger.LogWarning(error, "The shelves of the page could not be read");
        }
    }

    /// <summary>
    /// Puts the shelves of a detail that have items under the last row, once the shelves and the last row are read
    /// </summary>
    private void ShowShelves()
    {
        ShelfColumn column;

        if (!this._ended || this._shelves is null || this._list.Footer is not null)
            return;

        column = new ShelfColumn();
        foreach (ShelfItems shelf in this._shelves.Where(shelf => shelf.Items.Count > 0))
        {
            ShelfView view = new ShelfView(this._images, this._texts["home.seeAll"]);
            Func<Task>? seeAll = shelf.SeeAll;

            view.Show(shelf.Title, seeAll is null ? null : () => _ = seeAll(), [.. shelf.Items.Select(item => item.Card(this._images))]);
            column.Add(view);
        }
        if (column.Count > 0)
            this._list.Footer = column;
    }

    /// <summary>
    /// Reads the page before the rows, after a jump to a letter, and puts it before them; the list keeps the rows in
    /// view where they are. Only a list of the library jumps, and only while it searches no text, so the page is read
    /// without a text. A failure comes as a Snackbar with Riprova, and the page is not read again until then.
    /// </summary>
    private async Task LoadEarlierAsync()
    {
        CancellationToken token = this._reading.Token;
        int from = Math.Max(0, this._window.First - PAGE_SIZE);

        if (this._earlier)
            return;

        this._earlier = true;
        try
        {
            MediaPage page = await this._loader(from, this._window.First - from, null, token);
            if (token.IsCancellationRequested)
                return;

            NowPlaying? now = this._server.NowPlaying?.NowPlaying;

            for (int index = 0; index < page.Items.Count; index++)
                this._items.Insert(index, this.Marked(this.Choosable(page.Items[index]), now));
            _ = this.LoadFormatsAsync(page.Items, token);
            this._window.Precede(from);
            this._earlier = false;
        }
        catch (Exception error)
        {
            if (token.IsCancellationRequested && error is OperationCanceledException)
                return;
            if (token.IsCancellationRequested)
                throw;

            Snackbars.Failure(
                this._texts, this._texts["player.browseFailed"], error, this._logger,
                new SnackbarAction(this._texts["common.retry"], () =>
                {
                    this._earlier = false;
                    _ = this.LoadEarlierAsync();
                }));
        }
    }

    /// <summary>
    /// The row of <paramref name="item"/> in a master: a tap opens its page as the chosen row, marked while the page
    /// stands in the detail; any other row as it is
    /// </summary>
    /// <param name="item">The item</param>
    /// <returns>The row</returns>
    private MediaItem Choosable(MediaItem item)
    {
        Func<Task>? open = item.Open;
        Func<Task>? choose = null;

        if (!this.Master || open is null)
            return item;

        // The row is found by its own tap, which the mark of the row that plays keeps
        choose = () => this.ChooseAsync(open, chosen =>
        {
            for (int index = 0; index < this._items.Count; index++)
            {
                if (ReferenceEquals(this._items[index].Open, choose) && this._items[index].Chosen != chosen)
                    this._items[index] = this._items[index] with { Chosen = chosen };
            }
        });
        return item with { Open = choose };
    }

    /// <summary>
    /// Shows the item of a detail in its heading: «Play now» plays it, «…» opens its menu
    /// </summary>
    /// <param name="header">What the heading shows</param>
    private void ShowHeader(DetailHeader header)
    {
        this._header!.Show(
            header.Title, header.Subtitle, header.ImageKey, header.Icon, header.Person, header.PlayNowText,
            header.PlayNow is { } play ? () => play() : null,
            header.Actions.Count > 0 ? () => header.ShowActions(this._images) : null);
    }

    /// <summary>
    /// Shows the row where a letter starts: a row read scrolls to the top, another one is read with the rows after it
    /// once the finger lifts, so that a drag over the strip does not start a reading per letter, each stopping the one
    /// before
    /// </summary>
    /// <param name="offset">The index in the list of the row</param>
    /// <param name="lifted">The finger lifted on the letter</param>
    private void JumpTo(int offset, bool lifted)
    {
        if (offset >= this._window.First && offset < this._window.Next)
            this._list.ScrollTo(offset - this._window.First, position: ScrollToPosition.Start, animate: false);
        else if (lifted)
            _ = this.LoadAsync(offset, true);
    }

    /// <summary>
    /// Reads the data of the heading of a detail and shows them once they come; a failure is only logged, and the
    /// heading shows without them
    /// </summary>
    /// <param name="facts">Reads the data</param>
    /// <param name="token">Stops the reading, with the one of the rows</param>
    private async Task LoadFactsAsync(Func<CancellationToken, Task<DetailFacts>> facts, CancellationToken token)
    {
        try
        {
            DetailFacts read = await facts(token);
            if (!token.IsCancellationRequested)
                this._header!.ShowFacts(read.Facts, read.Format);
        }
        catch (Exception error)
        {
            if (token.IsCancellationRequested && error is OperationCanceledException)
                return;
            if (!PhoneServer.IsUnavailable(error))
                throw;

            this._logger.LogWarning(error, "The data of the heading could not be read");
        }
    }

    /// <summary>
    /// Reads where each initial letter starts, for the strip of the letters; a failure is only logged, and the list
    /// shows without the strip
    /// </summary>
    /// <param name="token">Stops the reading, with the one of the rows</param>
    /// <returns>The letters; null when they could not be read</returns>
    private async Task<List<IndexLetter>?> LoadIndexAsync(CancellationToken token)
    {
        try
        {
            return await this._indexLoader!(token);
        }
        catch (Exception error)
        {
            if (token.IsCancellationRequested && error is OperationCanceledException)
                return null;
            if (!PhoneServer.IsUnavailable(error))
                throw;

            this._logger.LogWarning(error, "The letters of the list could not be read");
            return null;
        }
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The end of the heading and of the rows of a list that reaches the right edge of the window: they keep
    /// <c>content.right</c>, the footer reaches the edge
    /// </summary>
    private sealed class RowsEnd : RecyclerView.ItemDecoration
    {
        #region Class fields

        /// <summary>
        /// The list, with its footer
        /// </summary>
        private readonly CollectionView _list;

        /// <summary>
        /// The measures of the window
        /// </summary>
        private readonly WindowMetrics _metrics;

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the end
        /// </summary>
        /// <param name="list">The list, with its footer</param>
        /// <param name="metrics">The measures of the window</param>
        public RowsEnd(CollectionView list, WindowMetrics metrics)
        {
            this._list = list;
            this._metrics = metrics;
        }

        #endregion

        #region Public methods

        /// <inheritdoc />
        public override void GetItemOffsets(Android.Graphics.Rect outRect, Android.Views.View view, RecyclerView parent, RecyclerView.State state)
        {
            int position = parent.GetChildAdapterPosition(view);

            // The footer is the last view of the list
            if (position < 0 || (this._list.Footer is not null && position == state.ItemCount - 1))
                return;
            outRect.Right = parent.Context!.Px(this._metrics.Frame.ContentRight);
        }

        #endregion
    }

    #endregion
}
