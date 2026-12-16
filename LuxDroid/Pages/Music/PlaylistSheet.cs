using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Localization;
using LuxDroid.Server;
using LuxHPA.Api;
using System.Collections.ObjectModel;
using LuxHPA.Design.Tokens;
using LuxDroid.Design;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages.Music;

/// <summary>
/// The saved playlists an item of the library is added to, in a sheet: Nuova playlist first, which asks for the name of
/// the playlist it creates, then the playlists the music server edits. A tap adds the tracks of the item at the end of
/// the playlist, closes the sheet, confirms with a Snackbar and tells the page under the sheet.
/// </summary>
public sealed class PlaylistSheet : Grid
{
    #region Constants

    /// <summary>
    /// The playlists read at a time
    /// </summary>
    private const int PAGE_SIZE = 200;

    #endregion

    #region Class fields

    /// <summary>
    /// The client of LuxDSP
    /// </summary>
    private readonly LuxDspClient _client;

    /// <summary>
    /// What the music tabs do on the music server, which runs the actions and shows their failures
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
    /// The log
    /// </summary>
    private readonly ILogger<PlaylistSheet> _logger;

    /// <summary>
    /// The item whose tracks are added
    /// </summary>
    private readonly string _itemRef;

    /// <summary>
    /// Nuova playlist, then the playlists read so far
    /// </summary>
    private readonly ObservableCollection<MediaItem> _items = new ObservableCollection<MediaItem>();

    /// <summary>
    /// Cancels the reading of the playlists when the sheet closes
    /// </summary>
    private readonly CancellationTokenSource _reading = new CancellationTokenSource();

    /// <summary>
    /// Runs once the tracks are added
    /// </summary>
    private readonly Action _added;

    /// <summary>
    /// Closes the sheet
    /// </summary>
    private Action _close = () => { };

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the sheet
    /// </summary>
    /// <param name="services">The services of the app</param>
    /// <param name="itemRef">The item whose tracks are added</param>
    /// <param name="added">Runs once the tracks are added</param>
    private PlaylistSheet(IServiceProvider services, string itemRef, Action added)
    {
        MusicServerImages images = services.GetRequiredService<MusicServerImages>();
        Label title;

        this._client = services.GetRequiredService<LuxDspClient>();
        this._commands = services.GetRequiredService<MusicCommands>();
        this._formats = services.GetRequiredService<Formats>();
        this._texts = services.GetRequiredService<IStringLocalizer<AppTexts>>();
        this._logger = services.GetRequiredService<ILogger<PlaylistSheet>>();
        this._itemRef = itemRef;
        this._added = added;
        this._items.Add(new MediaItem(this._texts["player.newPlaylist"]) { Icon = LuxIcons.Add, Open = this.CreateAsync });

        title = new Label { Text = this._texts["player.addToPlaylist"], Padding = new Thickness(16, 24, 16, 8) }.Typed(LuxType.DisplaySm);
        title.Themed(Label.TextColorProperty, Palette.Text1);
        this.RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)];
        this.Add(new BoxView { WidthRequest = 32, HeightRequest = 4, CornerRadius = 2, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Start, Margin = new Thickness(0, 8) }
            .Themed(BoxView.ColorProperty, Palette.Line), 0, 0);
        this.Add(title, 0, 0);
        this.Add(new CollectionView { ItemsSource = this._items, ItemTemplate = new DataTemplate(() => new MediaRow(images)) }, 0, 1);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Opens the playlists to add the tracks of an item of the library to
    /// </summary>
    /// <param name="services">The services of the app</param>
    /// <param name="itemRef">The item</param>
    /// <param name="added">Runs once the tracks are added, as the page under the sheet reads its items again</param>
    public static void Show(IServiceProvider services, string itemRef, Action added)
    {
        PlaylistSheet sheet = new PlaylistSheet(services, itemRef, added);

        _ = sheet.LoadAsync();
        sheet._close = Sheet.Show(sheet, 0.66, sheet._reading.Cancel);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Reads the playlists the music server edits, a page at a time
    /// </summary>
    private async Task LoadAsync()
    {
        CancellationToken token = this._reading.Token;
        int offset = 0;
        Page<Playlist> page;

        try
        {
            do
            {
                page = await this._client.LibraryAsync("playlists", null, offset, PAGE_SIZE, ServerJsonContext.Default.PagePlaylist, token);
                foreach (Playlist playlist in page.Items.Where(playlist => playlist.Editable && !playlist.FromService))
                {
                    this._items.Add(new MediaItem(
                        playlist.Name,
                        playlist.TrackCount.HasValue ? this._formats.Tracks(playlist.TrackCount.Value) : null)
                    {
                        ImageKey = playlist.ImageKey,
                        Icon = LuxIcons.Playlist,
                        Open = () => this._commands.RunAsync("player.playlistFailed", () => this.AddAsync(playlist)),
                    });
                }
                offset += page.Items.Count;
            }
            while (page.Items.Count > 0 && offset < page.Total);
        }
        catch (Exception error)
        {
            if (error is OperationCanceledException && token.IsCancellationRequested)
                return;
            if (!(error is ServerException || error is HttpRequestException) || token.IsCancellationRequested)
                throw;
            Snackbars.Failure(this._texts, this._texts["player.browseFailed"], error, this._logger);
        }
    }

    /// <summary>
    /// Asks for the name of a new playlist, creates it and adds the tracks of the item to it
    /// </summary>
    /// <returns>A task that completes once the music server answered</returns>
    private async Task CreateAsync()
    {
        string? name = await TabsPage.Shown.FrontPage.DisplayPromptAsync(
            this._texts["player.newPlaylist"], null, this._texts["player.createPlaylist"], this._texts["common.cancel"], this._texts["player.name"]);

        if (string.IsNullOrWhiteSpace(name))
            return;

        await this._commands.RunAsync(
            "player.playlistFailed", async () => await this.AddAsync(await this._client.CreatePlaylistAsync(name.Trim(), CancellationToken.None)));
    }

    /// <summary>
    /// Adds the tracks of the item at the end of a playlist, closes the sheet, confirms it and runs the follow-up
    /// </summary>
    /// <param name="playlist">The playlist</param>
    /// <returns>A task that completes once the music server added the tracks</returns>
    private async Task AddAsync(Playlist playlist)
    {
        await this._client.EditPlaylistAsync(playlist.Ref, new PlaylistEdit.AddTracks(this._itemRef), CancellationToken.None);
        this._close();
        Snackbars.Show(this._texts["player.addedToPlaylist", playlist.Name]);
        this._added();
    }

    #endregion
}
