// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Localization;
using LuxDroid.Server;
using LuxDroid.Design;
using LuxHPA.Design.Player;
using LuxHPA.Api;
using LuxHPA.Api.Presentation;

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
        return this.RunAsync(MusicActions.PlayFailedKey(action), async () =>
        {
            await this._client.PlayAsync(this.PlayerId, new ItemPlay(itemRef, action, from), CancellationToken.None);
            if (MusicActions.PlayedKey(action) is string played)
                Snackbar.Show(this._texts[played].Value);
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
            if (!PhoneServer.IsUnavailable(error))
                throw;
            Snackbars.Failure(this._texts, this._texts[failure], error, this._logger);
        }
    }

    /// <summary>
    /// The row of an action that plays an item or adds it to a playlist
    /// </summary>
    /// <param name="action">The action</param>
    /// <param name="itemRef">The item</param>
    /// <returns>The row</returns>
    public RowAction ItemRow(MusicAction action, string itemRef)
    {
        return new RowAction(this._texts[MusicActions.TextKey(action)], () =>
        {
            if (MusicActions.Plays(action) is ItemAction played)
                return this.PlayAsync(itemRef, played);
            PlaylistSheet.Show(this._services, itemRef, () => TabsPage.Shown.ReloadFront());
            return Task.CompletedTask;
        }, Icon: MusicIcons.Of(action));
    }

    /// <summary>
    /// Rename of a playlist, which asks for the new name
    /// </summary>
    /// <param name="playlist">The playlist</param>
    /// <returns>The row</returns>
    public RowAction RenamePlaylistRow(Playlist playlist)
    {
        return new RowAction(this._texts[MusicActions.TextKey(MusicAction.Rename)], async () =>
        {
            string? name = await this.AskNameAsync(MusicPrompt.RenamePlaylist(this._texts), playlist.Name);
            if (name is null)
                return;

            await this.EditPlaylistAsync(playlist.Ref, new PlaylistEdit.Rename(name), () => TabsPage.Shown.ReloadFront());
        }, Icon: MusicIcons.Of(MusicAction.Rename));
    }

    /// <summary>
    /// Delete of a playlist, which asks for a confirmation
    /// </summary>
    /// <param name="playlist">The playlist</param>
    /// <param name="musicServerName">The name of the music server the playlist is deleted from</param>
    /// <param name="deleted">Runs once the playlist is deleted</param>
    /// <returns>The row</returns>
    public RowAction DeletePlaylistRow(Playlist playlist, string musicServerName, Action deleted)
    {
        return new RowAction(this._texts[MusicActions.TextKey(MusicAction.Delete)], async () =>
        {
            if (await this.ConfirmAsync(MusicPrompt.DeletePlaylist(playlist, musicServerName, this._texts)))
                await this.EditPlaylistAsync(playlist.Ref, new PlaylistEdit.Delete(), deleted);
        }, Icon: MusicIcons.Of(MusicAction.Delete), Danger: true);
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
    /// <param name="created">Goes on with the playlist the music server created; its failure is shown as one of the
    /// creation</param>
    /// <returns>A task that completes once the music server answered, or the name was not given</returns>
    public async Task CreatePlaylistAsync(Func<Playlist, Task> created)
    {
        string? name = await this.AskNameAsync(MusicPrompt.CreatePlaylist(this._texts));

        if (name is null)
            return;

        this._logger.LogDebug("command new playlist {Name}", name);
        await this.RunAsync(
            "player.playlistFailed", async () => await created(await this._client.CreatePlaylistAsync(name, CancellationToken.None)));
    }

    /// <summary>
    /// Asks for the name of a playlist
    /// </summary>
    /// <param name="prompt">What the dialog says</param>
    /// <param name="name">The name to start from</param>
    /// <returns>The name; null when none was given</returns>
    public async Task<string?> AskNameAsync(MusicPrompt prompt, string? name = null)
    {
        string? given = await PromptDialog.AskAsync(prompt.Title, this._texts["player.name"], prompt.Confirm, this._texts["common.cancel"], name);

        return string.IsNullOrWhiteSpace(given) ? null : given.Trim();
    }

    /// <summary>
    /// Asks whether to go on with what cannot be undone
    /// </summary>
    /// <param name="prompt">What the dialog says</param>
    /// <returns>True when the user confirmed</returns>
    public Task<bool> ConfirmAsync(MusicPrompt prompt) =>
        ConfirmDialog.AskAsync(prompt.Title, prompt.Text!, prompt.Confirm, this._texts["common.cancel"], destructive: true);

    /// <summary>
    /// Info of an album of the library, which opens its sheet of information once the music server tells it
    /// </summary>
    /// <param name="album">The album</param>
    /// <returns>The row</returns>
    public RowAction AlbumInfoRow(Album album)
    {
        return new RowAction(this._texts[MusicActions.TextKey(MusicAction.Info)], () => this.RunAsync("player.browseFailed", async () =>
            AlbumInfoSheet.Show(this._services, album.Title, await this._client.AlbumInfoAsync(album.Ref, CancellationToken.None))), Icon: MusicIcons.Of(MusicAction.Info));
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
