using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Pages.Music;
using LuxDroid.Server;
using LuxHPA.Api;
using System.Collections.ObjectModel;
using LuxHPA.Design.Tokens;
using LuxDroid.Design;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages.Player;

/// <summary>
/// The queue of the player of the phone in a sheet: its title with «N tracks · X min left», the items already played
/// dimmed, the current item with the thread of light and its time played, a tap plays from an item, and its action sheet closes the sheet for the album or the artist. With an editable queue the rows move
/// by dragging and leave with the bin, and the bin at the top right of the title removes the items after the current one
/// after a confirmation, disabled while there are none; the queue saves as a playlist where the music server saves it. It follows the queue while open, a page of 100 items at a time.
/// </summary>
public sealed class QueueSheet : Grid
{
    #region Constants

    /// <summary>
    /// The items read at a time
    /// </summary>
    private const int PAGE_SIZE = 100;

    #endregion

    #region Class fields

    /// <summary>
    /// LuxDSP as the phone sees it
    /// </summary>
    private readonly PhoneServer _server;

    /// <summary>
    /// The client of LuxDSP, which reads the pages of the queue
    /// </summary>
    private readonly LuxDspClient _client;

    /// <summary>
    /// The navigation of the music tabs, which goes to the album or the artist of a track
    /// </summary>
    private readonly MusicNavigator _navigator;

    /// <summary>
    /// What the music tabs do on the music server, which runs the commands and shows their failures
    /// </summary>
    private readonly MusicCommands _commands;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The labels of numbers
    /// </summary>
    private readonly Formats _formats;

    /// <summary>
    /// The log
    /// </summary>
    private readonly ILogger<QueueSheet> _logger;

    /// <summary>
    /// Reads the time played of the current item
    /// </summary>
    private readonly Func<string> _elapsed;

    /// <summary>
    /// The rows of the queue read so far
    /// </summary>
    private readonly ObservableCollection<MediaItem> _items = new ObservableCollection<MediaItem>();

    /// <summary>
    /// The title, with «N tracks · X min left» and, with an editable queue, the bin that removes the items after the
    /// current one after a confirmation
    /// </summary>
    private readonly SheetTitle _title;

    /// <summary>
    /// The empty state of the empty queue
    /// </summary>
    private readonly ListStatus _empty;

    /// <summary>
    /// Saves the queue as a playlist
    /// </summary>
    private readonly Button _save;

    /// <summary>
    /// The rows before a drag, to find the one the drag moved
    /// </summary>
    private List<MediaItem> _before = new List<MediaItem>();

    /// <summary>
    /// The version of the queue the rows show
    /// </summary>
    private string? _version;

    /// <summary>
    /// The current item of the queue the rows show
    /// </summary>
    private int? _currentIndex;

    /// <summary>
    /// The items of the queue
    /// </summary>
    private int _total;

    /// <summary>
    /// The items after the current one, which clearing removes: all of them without a current item
    /// </summary>
    private int _upcoming;

    /// <summary>
    /// Cancels the reading of the pages of the rows shown, when the queue changes or the sheet closes
    /// </summary>
    private CancellationTokenSource _reading = new CancellationTokenSource();

    /// <summary>
    /// The offset of the next page being read; null for none
    /// </summary>
    private int? _readingOffset;

    /// <summary>
    /// Closes the sheet, as Go to album and Go to artist leave it for the music tabs
    /// </summary>
    private Action _close = () => { };

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the sheet
    /// </summary>
    /// <param name="services">The services of the app</param>
    private QueueSheet(IServiceProvider services)
    {
        bool editable;
        MusicServerImages images = services.GetRequiredService<MusicServerImages>();
        CollectionView list;

        this._server = services.GetRequiredService<PhoneServer>();
        PhoneStatus status = services.GetRequiredService<PhoneStatus>();
        this._elapsed = () => Formats.TrackTime(status.TrackPosition);
        this._client = services.GetRequiredService<LuxDspClient>();
        this._navigator = services.GetRequiredService<MusicNavigator>();
        this._commands = services.GetRequiredService<MusicCommands>();
        this._texts = services.GetRequiredService<IStringLocalizer<AppTexts>>();
        this._formats = services.GetRequiredService<Formats>();
        this._logger = services.GetRequiredService<ILogger<QueueSheet>>();
        editable = this._server.Info?.EditableQueue == true;
        this._title = new SheetTitle(this._texts["player.queueTitle"],
            editable ? (LuxIcons.Delete, this._texts["player.clear"], true, () => _ = this.ClearAsync()) : null);
        this._empty = new ListStatus(this._texts["common.retry"], () => _ = this.LoadAsync(0)) { Loading = false };

        this._save = new Button(this._texts["player.saveQueue"]) { Ghost = true, Small = true };
        this._save.Clicked += (_, _) => _ = this.SaveAsync();
        this._save.IsVisible = this._server.Info is not null;

        list = new CollectionView
        {
            ItemsSource = this._items,
            ItemTemplate = new DataTemplate(() => new MediaRow(images)),
            CanReorderItems = editable,
            RemainingItemsThreshold = 20,
        };
        list.RemainingItemsThresholdReached += (_, _) =>
        {
            if (this._items.Count < this._total)
                _ = this.LoadAsync(this._items.Count);
        };
        list.ReorderCompleted += async (_, _) =>
        {
            int from = Reorder.Moved(this._before, this._items);
            if (from >= 0)
                await this._commands.RunAsync("player.commandFailed", () => this._server.SendAsync(new PlayerCommand.MoveInQueue(from, this._items.IndexOf(this._before[from]))));
        };
        this.RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)];
        this.Add(this._title, 0, 0);
        this.Add(new ActionRow(this._save), 0, 1);
        this.Add(list, 0, 2);
        // Over the list: CollectionView of Android loses rows inserted while a footer view changes
        this.Add(this._empty, 0, 2);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Opens the queue of the player of the phone
    /// </summary>
    /// <param name="services">The services of the app</param>
    public static void Show(IServiceProvider services)
    {
        QueueSheet sheet = new QueueSheet(services);

        sheet._server.Changed += sheet.Follow;
        sheet.Follow();
        sheet._close = Sheet.Show(sheet, 0.66, () =>
        {
            sheet._server.Changed -= sheet.Follow;
            sheet._reading.Cancel();
        });
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Asks for the name of the playlist, and saves the queue as a playlist with that name
    /// </summary>
    /// <returns>A task that completes once the music server answered</returns>
    private async Task SaveAsync()
    {
        string? name = await PromptDialog.AskAsync(
            this._texts["player.saveQueueTitle"], this._texts["player.name"], this._texts["common.save"], this._texts["common.cancel"]);

        if (string.IsNullOrWhiteSpace(name))
            return;

        await this._commands.RunAsync("player.commandFailed", async () =>
        {
            await this._server.SendAsync(new PlayerCommand.SaveQueue(name.Trim()));
            Snackbar.Show(this._texts["player.queueSaved", name.Trim()]);
        });
    }

    /// <summary>
    /// Removes the items after the current one after a confirmation
    /// </summary>
    /// <returns>A task that completes once the music server answered</returns>
    private async Task ClearAsync()
    {
        if (await ConfirmDialog.AskAsync(
                this._texts["player.clearQueueTitle"],
                this._texts[this._upcoming == 1 ? "player.clearQueueText.one" : "player.clearQueueText.other", this._upcoming, this._server.Current?.Player.Name ?? string.Empty],
                this._texts["player.clear"], this._texts["common.cancel"], destructive: true))
            await this._commands.RunAsync("player.commandFailed", () => this._server.SendAsync(new PlayerCommand.ClearQueue()));
    }

    /// <summary>
    /// Shows the summary, and reads the items again when the queue changed
    /// </summary>
    private void Follow()
    {
        QueueSummary? queue = this._server.Current?.Queue;
        string tracks;

        this._total = queue?.Count ?? 0;
        this._upcoming = queue?.CurrentIndex is >= 0 ? Math.Max(0, this._total - queue.CurrentIndex.Value - 1) : this._total;
        tracks = this._formats.Tracks(this._total);
        if (queue?.RemainingSeconds is null)
        {
            this._title.Summary = tracks;
        }
        else
        {
            double seconds = queue.RemainingSeconds.Value;
            string left = seconds >= 3600
                ? this._texts["player.hoursMinutes", (int)(seconds / 3600), (int)(seconds % 3600 / 60)]
                : this._texts["player.minutes", (int)Math.Round(seconds / 60)];
            this._title.Summary = this._texts["player.queueSummary", tracks, left];
        }
        this._save.IsEnabled = this._total > 0;
        this._title.ActionEnabled = this._upcoming > 0;
        this._empty.Message = this._total == 0 ? this._texts["player.queueEmpty"].Value : null;

        if (queue?.Version != this._version || queue?.CurrentIndex != this._currentIndex)
        {
            this._version = queue?.Version;
            this._currentIndex = queue?.CurrentIndex;
            _ = this.LoadAsync(0);
        }
    }

    /// <summary>
    /// Reads the page from <paramref name="offset"/>; the first page replaces the rows, and a next page is read once and
    /// added while it is still the next one
    /// </summary>
    /// <param name="offset">The index of the first item of the page</param>
    private async Task LoadAsync(int offset)
    {
        string? playerId = this._server.MusicServerPlayerId;
        CancellationToken token;

        if (playerId is null)
        {
            this._items.Clear();
            return;
        }
        if (offset == 0)
        {
            this._reading.Cancel();
            this._reading = new CancellationTokenSource();
        }
        else if (offset == this._readingOffset)
        {
            return;
        }
        else
        {
            this._readingOffset = offset;
        }
        token = this._reading.Token;

        try
        {
            QueueEntries page = await this._client.QueueAsync(playerId, offset, PAGE_SIZE, token);
            int? current;
            bool editable;

            if (token.IsCancellationRequested || (offset != 0 && page.Offset != this._items.Count))
                return;
            if (offset == 0)
                this._items.Clear();

            current = this._server.Current?.Queue.CurrentIndex;
            editable = this._server.Info?.EditableQueue == true;
            for (int index = 0; index < page.Items.Count; index++)
                this._items.Add(this.Row(page.Items[index], page.Offset + index, current, editable));
            this._before = new List<MediaItem>(this._items);
        }
        catch (Exception error)
        {
            bool serverError = error is ServerException || error is HttpRequestException;

            if (error is OperationCanceledException && token.IsCancellationRequested)
                return;
            if (!serverError || token.IsCancellationRequested)
                throw;
            Snackbars.Failure(this._texts, this._texts["player.queueFailed"], error, this._logger);
        }
        finally
        {
            if (offset == this._readingOffset)
                this._readingOffset = null;
        }
    }

    /// <summary>
    /// The row of an item of the queue: a tap plays from it, its action sheet closes the sheet for the album or the
    /// artist, and the bin removes it from an editable queue
    /// </summary>
    /// <param name="entry">The item</param>
    /// <param name="at">The index of the item in the queue</param>
    /// <param name="current">The index of the current item; null for none</param>
    /// <param name="editable">Whether the queue is editable</param>
    /// <returns>The row</returns>
    private MediaItem Row(QueueEntry entry, int at, int? current, bool editable)
    {
        string?[] lines = new string?[] { entry.Line2, entry.Line3 };

        return new MediaItem(entry.Line1, string.Join(" · ", lines.Where(part => !string.IsNullOrEmpty(part))))
        {
            ImageKey = entry.ImageKey,
            Trailing = entry.Duration is null ? null : Formats.TrackTime(entry.Duration.Value),
            Current = at == current,
            Played = at < current,
            Elapsed = this._elapsed,
            Open = () => this._commands.RunAsync("player.commandFailed", () => this._server.SendAsync(new PlayerCommand.PlayFromQueue(entry.Id))),
            Actions = new List<RowAction>
            {
                new RowAction(this._texts["music.goToAlbum"], () =>
                {
                    this._close();
                    return this._navigator.GoToAlbumAsync(entry);
                }, Icon: LuxIcons.GoToAlbum),
                new RowAction(this._texts["music.goToArtist"], () =>
                {
                    this._close();
                    return this._navigator.GoToArtistAsync(entry);
                }, Icon: LuxIcons.GoToArtist, Detail: entry.Line2),
            },
            Remove = editable ? () => this._commands.RunAsync("player.commandFailed", () => this._server.SendAsync(new PlayerCommand.RemoveFromQueue(at))) : null,
        };
    }

    #endregion
}
