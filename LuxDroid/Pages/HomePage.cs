// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Design;
using LuxDroid.Localization;
using LuxDroid.Pages.Music;
using LuxDroid.Pages.Player;
using LuxDroid.Server;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages;

/// <summary>
/// Home: the shelves the music server offers, one under the other. The shelves are read again each time Home shows
/// and when the music server changes; a shelf without items stays hidden. While the music tabs cannot work it is the
/// player of the phone, with why.
/// </summary>
public sealed class HomePage : AppPage, IReloadable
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
    /// The first pages of the music tabs, which give the shelves
    /// </summary>
    private readonly LibraryPages _library;

    /// <summary>
    /// The images of the music server
    /// </summary>
    private readonly MusicServerImages _images;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The log
    /// </summary>
    private readonly ILogger<HomePage> _logger;

    /// <summary>
    /// The shelves, one under the other; the last one rests above the fade at the bottom of the page
    /// </summary>
    private readonly ShelfColumn _shelves = new ShelfColumn();

    /// <summary>
    /// The loading thread, the empty state or the failure, and Riprova, while no shelf shows
    /// </summary>
    private readonly ListStatus _status;

    /// <summary>
    /// The body of Home: the shelves and their state
    /// </summary>
    private readonly View _home;

    /// <summary>
    /// The views of the shelves shown, in their order
    /// </summary>
    private readonly List<ShelfView> _views = new List<ShelfView>();

    /// <summary>
    /// The titles of the shelves shown, in their order
    /// </summary>
    private readonly List<string> _titles = new List<string>();

    /// <summary>
    /// Stops the reading under way
    /// </summary>
    private CancellationTokenSource _reading = new CancellationTokenSource();

    /// <summary>
    /// The capabilities of the music server the shelves show
    /// </summary>
    private object? _shownInfo;

    /// <summary>
    /// Whether the page shows Home; false while it shows the player of the phone, null before the first showing
    /// </summary>
    private bool? _ready;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page
    /// </summary>
    /// <param name="services">The services of the app</param>
    /// <param name="server">LuxDSP as the phone sees it, with the control of the music server</param>
    /// <param name="library">The first pages of the music tabs, which give the shelves</param>
    /// <param name="texts">The texts of the app</param>
    public HomePage(IServiceProvider services, PhoneServer server, LibraryPages library, IStringLocalizer<AppTexts> texts)
        : base(texts["tabs.home"], false)
    {
        ScrollView scroll = new ScrollView { Content = this._shelves };
        Grid grid = new Grid();

        this._services = services;
        this._server = server;
        this._library = library;
        this._texts = texts;
        this._images = services.GetRequiredService<MusicServerImages>();
        this._logger = services.GetRequiredService<ILogger<HomePage>>();
        this._status = new ListStatus(texts["common.retry"], this.Reload);
        this.Contents.Follow(scroll);
        grid.Add(scroll, 0, 0);
        grid.Add(this._status, 0, 0);
        this._home = grid;
        server.Changed += this.Follow;
        this.Follow();
    }

    #endregion

    #region Public methods

    /// <inheritdoc />
    public void Reload()
    {
        if (this._server.Ready)
            _ = this.LoadAsync();
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnShown()
    {
        base.OnShown();
        this.Reload();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows Home or, while the music tabs cannot work, the player of the phone, without the title while LuxDSP is out
    /// of reach, and reads the shelves of a music server that changed
    /// </summary>
    private void Follow()
    {
        this.Header.IsVisible = this._server.Link != ServerLink.Unreachable;
        if (this._ready != this._server.Ready)
        {
            this._ready = this._server.Ready;
            this.Body = this._server.Ready ? this._home : new PlayerView(this._services, null);
            // The shelves run out of the window at the right
            this.Contents.BodyToEdge = this._server.Ready;
        }
        if (this._server.Ready && !ReferenceEquals(this._shownInfo, this._server.Info))
        {
            this._shownInfo = this._server.Info;
            _ = this.LoadAsync();
        }
    }

    /// <summary>
    /// Reads the shelves the music server offers, all at once, and shows each one with items as it comes; the shelves
    /// of a reading before keep their place until it ends. A failure comes as a Snackbar with Riprova; without shelves
    /// it also stays on the page, with Riprova.
    /// </summary>
    private async Task LoadAsync()
    {
        IReadOnlyList<Shelf> shelves = this._library.Shelves();
        CancellationToken token;
        Task<List<MediaItem>>[] readings;
        Exception? failure = null;

        this._reading.Cancel();
        this._reading = new CancellationTokenSource();
        token = this._reading.Token;
        this.ArrangeShelves(shelves);
        this._status.Loading = !this._views.Any(view => view.IsVisible);
        this._status.Message = null;
        this._status.Retry = false;

        // The shelves are read all at once, and shown in their order
        readings = new Task<List<MediaItem>>[shelves.Count];
        for (int index = 0; index < shelves.Count; index++)
            readings[index] = shelves[index].Load(token);
        for (int index = 0; index < shelves.Count; index++)
        {
            try
            {
                Shelf shelf = shelves[index];
                List<MediaItem> items = await readings[index];
                if (token.IsCancellationRequested)
                    return;

                this._views[index].Show(shelf.Title, () => _ = shelf.SeeAll(), items.Select(Card).ToList());
                this._views[index].IsVisible = items.Count > 0;
            }
            catch (Exception error)
            {
                if (token.IsCancellationRequested && error is OperationCanceledException)
                    return;
                if (token.IsCancellationRequested || !(error is ServerException || error is HttpRequestException || error is InvalidOperationException || error is TaskCanceledException))
                    throw;
                failure ??= error;
            }
        }

        this._status.Loading = false;
        if (failure is not null)
            Snackbars.Failure(this._texts, this._texts["player.browseFailed"], failure, this._logger, new SnackbarAction(this._texts["common.retry"], this.Reload));
        if (this._views.Any(view => view.IsVisible))
            return;

        this._status.Message = failure is null ? this._texts["player.listEmpty"].Value : this._texts["player.browseFailed"].Value;
        this._status.Cause = failure is null ? null : Snackbars.Cause(this._texts, failure);
        this._status.Retry = failure is not null;
    }

    /// <summary>
    /// The card of an item of a shelf: a tap does what a tap on its row does, a long press opens the action sheet of
    /// the row
    /// </summary>
    /// <param name="item">The item</param>
    /// <returns>The card</returns>
    private CardContent Card(MediaItem item)
    {
        return new CardContent(
            item.Title, item.Subtitle, item.ImageKey, item.Icon ?? LuxIcons.TrackPlaceholder, () => item.Open?.Invoke(),
            item.Actions.Count > 0 ? () => item.ShowActions(this._images) : null);
    }

    /// <summary>
    /// Puts a view for each of <paramref name="shelves"/>, hidden until its items come, when they are other shelves
    /// than those shown; the same shelves keep their views and their items
    /// </summary>
    /// <param name="shelves">The shelves the music server offers, in their order</param>
    private void ArrangeShelves(IReadOnlyList<Shelf> shelves)
    {
        if (shelves.Select(shelf => shelf.Title).SequenceEqual(this._titles))
            return;

        this._shelves.Clear();
        this._views.Clear();
        this._titles.Clear();
        foreach (Shelf shelf in shelves)
        {
            ShelfView view = new ShelfView(this._images, this._texts["home.seeAll"]) { IsVisible = false };
            this._views.Add(view);
            this._titles.Add(shelf.Title);
            this._shelves.Add(view);
        }
    }

    #endregion
}
