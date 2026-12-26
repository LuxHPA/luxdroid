// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Localization;
using LuxDroid.Server;
using LuxDroid.Design;
using LuxHPA.Design.Icons;
using LuxHPA.Api;
using LuxHPA.Api.Client;

namespace LuxDroid.Pages.Music;

/// <summary>
/// What the rows of the music tabs and the player do on the music server: they play items on the player of the music
/// server the app controls, create, rename, delete and fill the playlists, and show the information of an album. A
/// failure comes as a Snackbar, in the words of the app.
/// </summary>
public sealed class MusicCommands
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
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The log
    /// </summary>
    private readonly ILogger<MusicCommands> _logger;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the commands
    /// </summary>
    /// <param name="services">The services of the app</param>
    /// <param name="server">LuxDSP as the phone sees it, with the control of the music server</param>
    /// <param name="client">The API of LuxDSP</param>
    /// <param name="texts">The texts of the app</param>
    public MusicCommands(IServiceProvider services, PhoneServer server, LuxDspClient client, IStringLocalizer<AppTexts> texts)
    {
        this._services = services;
        this._server = server;
        this._client = client;
        this._texts = texts;
        this._logger = services.GetRequiredService<ILogger<MusicCommands>>();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Plays an item on the player of the phone; adding to the queue, which the screen does not show, is confirmed by a
    /// Snackbar
    /// </summary>
    /// <param name="itemRef">The item</param>
    /// <param name="action">The action</param>
    /// <param name="from">The index of the item of an album, a playlist or a folder the playing starts from</param>
    /// <returns>A task that completes once the music server answered</returns>
    public Task PlayAsync(string itemRef, ItemAction action, int? from = null)
    {
        this._logger.LogDebug("command {Action} of {Item} from {From}", action, itemRef, from);
        // The action is confirmed, or refused, in the words of the app; what the music server says stays in the log of LuxDSP
        return this.RunAsync("music.playFailed." + action, async () =>
        {
            await this._client.PlayAsync(this.PlayerId, new ItemPlay(itemRef, action, from), CancellationToken.None);
            if (action == ItemAction.PlayNext || action == ItemAction.AddToQueue)
                Snackbar.Show(this._texts["music.played." + action].Value);
        });
    }

    /// <summary>
    /// Runs <paramref name="work"/>; a failure comes as a Snackbar with the text of <paramref name="failure"/>
    /// and the cause in the words of the user
    /// </summary>
    /// <param name="failure">The key of the text of the failure</param>
    /// <param name="work">The work</param>
    /// <returns>A task that completes with the work</returns>
    public async Task RunAsync(string failure, Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (Exception error)
        {
            if (!(error is ApiException || error is HttpRequestException || error is InvalidOperationException || error is TaskCanceledException))
                throw;
            Snackbars.Failure(this._texts, this._texts[failure], error, this._logger);
        }
    }

    /// <summary>
    /// The actions that play an item: Play now, Shuffle where the music server plays the item shuffled, Play next, Add
    /// to queue and, where it offers it, Start radio; Add to playlist for an item of the library whose music server
    /// edits the playlists
    /// </summary>
    /// <param name="itemRef">The item</param>
    /// <param name="startsRadio">The item starts a radio</param>
    /// <param name="addsToPlaylist">The item is a track, an album, an artist or a playlist of the library</param>
    /// <param name="shuffles">The item is an artist, an album, a genre or a playlist of the library</param>
    /// <returns>The actions</returns>
    public List<RowAction> PlayActions(string itemRef, bool startsRadio, bool addsToPlaylist = false, bool shuffles = false)
    {
        ControlInfo? info = this._server.Info;
        List<RowAction> actions = new List<RowAction>
        {
            new RowAction(this._texts["player.actions.play_now"], () => this.PlayAsync(itemRef, ItemAction.PlayNow), Icon: LuxIcons.Play),
        };

        if (shuffles && info?.ShufflePlay == true)
            actions.Add(new RowAction(this._texts["player.actions.play_shuffled"], () => this.PlayAsync(itemRef, ItemAction.PlayShuffled), Icon: LuxIcons.Shuffle));
        actions.Add(new RowAction(this._texts["player.actions.play_next"], () => this.PlayAsync(itemRef, ItemAction.PlayNext), Icon: LuxIcons.PlayNext));
        actions.Add(new RowAction(this._texts["player.actions.add_to_queue"], () => this.PlayAsync(itemRef, ItemAction.AddToQueue), Icon: LuxIcons.AddToQueue));

        if (startsRadio)
            actions.Add(new RowAction(this._texts["player.actions.start_radio"], () => this.PlayAsync(itemRef, ItemAction.StartRadio), Icon: LuxIcons.StartRadio));
        if (addsToPlaylist && info is not null)
        {
            actions.Add(new RowAction(this._texts["player.addToPlaylist"], () =>
            {
                PlaylistSheet.Show(this._services, itemRef, () => TabsPage.Shown.ReloadFront());
                return Task.CompletedTask;
            }, Icon: LuxIcons.AddToPlaylist));
        }
        return actions;
    }

    /// <summary>
    /// Adds to <paramref name="actions"/> Rename and Delete of a playlist the music server edits;
    /// <paramref name="deleted"/> follows a deletion
    /// </summary>
    /// <param name="actions">The actions of the playlist</param>
    /// <param name="playlist">The playlist</param>
    /// <param name="deleted">Runs once the playlist is deleted</param>
    public void AddPlaylistEdits(List<RowAction> actions, Playlist playlist, Action deleted)
    {
        ControlInfo? info = this._server.Info;

        if (!playlist.Editable || info is null)
            return;

        actions.Add(new RowAction(this._texts["player.renamePlaylist"], async () =>
        {
            string? name = await PromptDialog.AskAsync(
                this._texts["player.renamePlaylistTitle"], this._texts["player.name"], this._texts["player.renamePlaylist"], this._texts["common.cancel"],
                playlist.Name);
            if (string.IsNullOrWhiteSpace(name))
                return;

            await this.EditPlaylistAsync(playlist.Ref, new PlaylistEdit.Rename(name.Trim()), () => TabsPage.Shown.ReloadFront());
        }, Icon: LuxIcons.Edit));
        actions.Add(new RowAction(this._texts["player.deletePlaylist"], async () =>
        {
            bool confirmed = await ConfirmDialog.AskAsync(
                this._texts["player.deletePlaylistTitle", playlist.Name],
                this._texts["player.deletePlaylistText", info.MusicServerName],
                this._texts["player.deletePlaylist"], this._texts["common.cancel"], destructive: true);
            if (!confirmed)
                return;

            await this.EditPlaylistAsync(playlist.Ref, new PlaylistEdit.Delete(), deleted);
        }, Icon: LuxIcons.Delete, Danger: true));
    }

    /// <summary>
    /// Edits a playlist, then does <paramref name="done"/>; a failure comes as a Snackbar
    /// </summary>
    /// <param name="playlistRef">The playlist</param>
    /// <param name="edit">The edit</param>
    /// <param name="done">Runs once the music server edited the playlist</param>
    /// <returns>A task that completes with the edit</returns>
    public Task EditPlaylistAsync(string playlistRef, PlaylistEdit edit, Action done)
    {
        this._logger.LogDebug("command edit of playlist {Playlist}: {Edit}", playlistRef, edit);
        return this.RunAsync("player.playlistFailed", async () =>
        {
            await this._client.EditPlaylistAsync(playlistRef, edit, CancellationToken.None);
            done();
        });
    }

    /// <summary>
    /// Asks for the name of a new empty playlist and creates it, then does <paramref name="created"/>
    /// </summary>
    /// <param name="created">Runs once the music server created the playlist</param>
    /// <returns>A task that completes once the music server answered, or the name was not given</returns>
    public async Task CreatePlaylistAsync(Action created)
    {
        string? name = await PromptDialog.AskAsync(
            this._texts["player.newPlaylist"], this._texts["player.name"], this._texts["player.createPlaylist"], this._texts["common.cancel"]);

        if (string.IsNullOrWhiteSpace(name))
            return;

        this._logger.LogDebug("command new playlist {Name}", name.Trim());
        await this.RunAsync("player.playlistFailed", async () =>
        {
            await this._client.CreatePlaylistAsync(name.Trim(), CancellationToken.None);
            created();
        });
    }

    /// <summary>
    /// Info of an album of the library, which opens its sheet of information once the music server tells it
    /// </summary>
    /// <param name="album">The album</param>
    /// <returns>The action</returns>
    public RowAction AlbumInfoAction(Album album)
    {
        return new RowAction(this._texts["music.info"], () => this.RunAsync("player.browseFailed", async () =>
            AlbumInfoSheet.Show(this._services, album.Title, await this._client.AlbumInfoAsync(album.Ref, CancellationToken.None))), Icon: LuxIcons.Info);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The player of the music server the app controls
    /// </summary>
    public string PlayerId
    {
        get { return this._server.MusicServerPlayerId ?? throw new InvalidOperationException("The music server does not list the target"); }
    }

    #endregion
}
