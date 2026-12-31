// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Pages.Music;
using LuxDroid.Server;
using LuxHPA.Api;
using LuxHPA.Api.Client;
using LuxHPA.Api.Json;
using LuxHPA.Api.Presentation;
using System.Collections.ObjectModel;
using LuxHPA.Design.Tokens;
using LuxDroid.Design;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages.Player;

/// <summary>
/// The queue of the player of the phone in a sheet: its title with «N tracks · X min left», the items already played
/// dimmed, the current item with the thread of light and its time played, and a tap plays from an item. With an editable queue the rows move
/// by dragging and leave with the bin, and the bin at the top right of the title removes every item but the current one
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
    /// The title, with «N tracks · X min left» and, with an editable queue, the bin that removes every item but the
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
    /// The items of <see cref="_before"/>
    /// </summary>
    private readonly List<QueueItem> _entries = new List<QueueItem>();

    /// <summary>
    /// The edits of the rows
    /// </summary>
    private readonly PlacedEdits _edits = new PlacedEdits();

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
    /// Cancels the reading of the pages of the rows shown, when the queue changes or the sheet closes
    /// </summary>
    private CancellationTokenSource _reading = new CancellationTokenSource();

    /// <summary>
    /// The offset of the next page being read; null for none
    /// </summary>
    private int? _readingOffset;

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
        this._elapsed = () => Formats.TrackTimeLabel(status.TrackPosition);
        this._client = services.GetRequiredService<LuxDspClient>();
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
        list.ReorderCompleted += (_, _) =>
        {
            int from = Reorder.Moved(this._before, this._items);
            if (from >= 0)
                _ = this.EditAsync(new PlayerCommand.MoveInQueue(from, this._items.IndexOf(this._before[from])));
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
        Sheet.Show(sheet, 0.66, () =>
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
    /// Removes every item but the current one after a confirmation
    /// </summary>
    /// <returns>A task that completes once the music server answered</returns>
    private async Task ClearAsync()
    {
        if (this._server.Current is PlayerSnapshot current && await ConfirmDialog.AskAsync(
                this._texts["player.clearQueueTitle"],
                current.Queue.ClearText(current.Player.Name, this._texts),
                this._texts["player.clear"], this._texts["common.cancel"], destructive: true))
            await this._commands.RunAsync("player.commandFailed", () => this._server.SendAsync(new PlayerCommand.ClearQueue()));
    }

    /// <summary>
    /// Shows the summary and marks the current item, and reads the items again when the queue changed
    /// </summary>
    private void Follow()
    {
        QueueSummary? queue = this._server.Current?.Queue;

        this._total = queue?.Count ?? 0;
        this._title.Summary = queue?.Label(this._formats, this._texts) ?? this._formats.TracksLabel(0);
        this._save.IsEnabled = this._total > 0;
        this._title.ActionEnabled = queue?.Others() > 0;
        this._empty.Message = this._total == 0 ? this._texts["player.queueEmpty"].Value : null;

        if (queue?.CurrentIndex != this._currentIndex)
        {
            this._currentIndex = queue?.CurrentIndex;
            this.Mark();
        }
        if (queue?.Version != this._version)
        {
            this._version = queue?.Version;
            _ = this.LoadAsync(0);
        }
    }

    /// <summary>
    /// Marks the current item and those already played on the rows shown
    /// </summary>
    private void Mark()
    {
        for (int at = 0; at < this._before.Count; at++)
        {
            MediaItem row = this._before[at];
            MediaItem marked = Marked(row, at, this._currentIndex);
            if (marked == row)
                continue;
            this._items[this._items.IndexOf(row)] = marked;
            this._before[at] = marked;
        }
    }

    /// <summary>
    /// <paramref name="row"/> marked by its place: the current item, or one already played before it
    /// </summary>
    /// <param name="row">The row</param>
    /// <param name="at">The index of its item in the queue</param>
    /// <param name="current">The index of the current item; null for none</param>
    /// <returns>The row marked</returns>
    private static MediaItem Marked(MediaItem row, int at, int? current)
    {
        return row with { Current = at == current, Played = at < current };
    }

    /// <summary>
    /// Edits the queue by the places of its rows, one edit at a time, and reads the rows again; a failure comes as a
    /// Snackbar
    /// </summary>
    /// <param name="command">The edit</param>
    /// <returns>A task that completes once the rows are read again</returns>
    private Task EditAsync(PlayerCommand command)
    {
        return this._edits.RunAsync(
            () => this._commands.RunAsync("player.commandFailed", () => this._server.SendAsync(command)),
            () => this.LoadAsync(0));
    }

    /// <summary>
    /// Reads the page from <paramref name="offset"/>; the first page, as long as the rows shown, takes their place, and a
    /// next page is read once and added while it is still the next one
    /// </summary>
    /// <param name="offset">The index of the first item of the page</param>
    private async Task LoadAsync(int offset)
    {
        string? playerId = this._server.MusicServerPlayerId;
        CancellationToken token;

        if (playerId is null)
        {
            this._items.Clear();
            this._before.Clear();
            this._entries.Clear();
            return;
        }
        if (offset == 0)
        {
            this._reading.Cancel();
            this._reading = new CancellationTokenSource();
            this._edits.Reading();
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
            int count = offset == 0 ? Math.Max(PAGE_SIZE, this._items.Count) : PAGE_SIZE;
            List<QueueItem> read = new List<QueueItem>(count);
            int? current;
            bool editable;

            await foreach (QueueItem entry in PagedList.ReadAsync(
                async (from, size) =>
                {
                    QueuePage page = await this._client.QueueAsync(
                        playerId, from, size, ApiJsonContext.Tolerant.QueuePage, token);
                    return new Page<QueueItem>(page.Offset, page.Count, page.Items);
                }, PAGE_SIZE, offset, count))
                read.Add(entry);
            if (token.IsCancellationRequested || (offset != 0 && offset != this._items.Count))
                return;

            current = this._server.Current?.Queue.CurrentIndex;
            editable = this._server.Info?.EditableQueue == true;
            RowsInPlace.Take(
                this._items, offset + read.Count,
                at => at < offset
                    || (ReferenceEquals(this._items[at], this._before[at]) && this._entries[at] == read[at]),
                at => this.Row(read[at - offset], at, current, editable));
            this._before = new List<MediaItem>(this._items);
            this._entries.RemoveRange(offset, this._entries.Count - offset);
            this._entries.AddRange(read);
            this._currentIndex = current;
            this.Mark();
            if (offset == 0)
                this._edits.Shown();
        }
        catch (Exception error)
        {
            if (error is OperationCanceledException && token.IsCancellationRequested)
                return;
            if (!PhoneServer.IsUnavailable(error) || token.IsCancellationRequested)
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
    /// The row of an item of the queue: a tap plays from it, and the bin removes it from an editable queue
    /// </summary>
    /// <param name="entry">The item</param>
    /// <param name="at">The index of the item in the queue</param>
    /// <param name="current">The index of the current item; null for none</param>
    /// <param name="editable">Whether the queue is editable</param>
    /// <returns>The row</returns>
    private MediaItem Row(QueueItem entry, int at, int? current, bool editable)
    {
        return Marked(new MediaItem(entry.Line1, Formats.JoinedParts(entry.Line2, entry.Line3))
        {
            ImageKey = entry.ImageKey,
            Trailing = entry.Duration is null ? null : Formats.TrackTimeLabel(entry.Duration.Value),
            Elapsed = this._elapsed,
            Open = () => this._commands.RunAsync("player.commandFailed", () => this._server.SendAsync(new PlayerCommand.PlayFromQueue(entry.Id))),
            Remove = editable ? () => this.EditAsync(new PlayerCommand.RemoveFromQueue(at)) : null,
        }, at, current);
    }

    #endregion
}
