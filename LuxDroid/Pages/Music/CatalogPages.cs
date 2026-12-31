// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxDroid.Server;
using LuxHPA.Api;
using LuxHPA.Api.Json;
using LuxHPA.Api.Presentation;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Player;

namespace LuxDroid.Pages.Music;

/// <summary>
/// The catalogs of the music server in the tab in front: the favorites, the online services and the radio, with their
/// folders. A folder opens, a content or a station plays, a section is a heading, and an item that stands for an album
/// opens the album.
/// </summary>
public sealed class CatalogPages
{
    #region Class fields

    /// <summary>
    /// The services of the app
    /// </summary>
    private readonly IServiceProvider _services;

    /// <summary>
    /// The API of LuxDSP
    /// </summary>
    private readonly LuxDspClient _client;

    /// <summary>
    /// What the rows do on the music server
    /// </summary>
    private readonly MusicCommands _commands;

    /// <summary>
    /// The rows of the items of the library, for the albums of the catalogs
    /// </summary>
    private readonly MusicNavigator _navigator;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the catalogs
    /// </summary>
    /// <param name="services">The services of the app</param>
    /// <param name="client">The API of LuxDSP</param>
    /// <param name="commands">What the rows do on the music server</param>
    /// <param name="navigator">The rows of the items of the library</param>
    /// <param name="texts">The texts of the app</param>
    public CatalogPages(IServiceProvider services, LuxDspClient client, MusicCommands commands, MusicNavigator navigator, IStringLocalizer<AppTexts> texts)
    {
        this._services = services;
        this._client = client;
        this._commands = commands;
        this._navigator = navigator;
        this._texts = texts;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Opens the online services of the music server
    /// </summary>
    /// <returns>A task that completes once the page opened</returns>
    public Task OpenServicesAsync()
    {
        return TabsPage.Shown.OpenAsync(new ListPage(this._services, this._texts[LibraryLayout.TextKey(LibrarySection.Services)], async (offset, count, _, token) =>
        {
            Page<Service> page = await this._client.BrowseAsync(this._commands.PlayerId, "services", null, offset, count, ApiJsonContext.Tolerant.PageService, token);
            List<MediaItem> rows = new List<MediaItem>(page.Items.Count);

            foreach (Service service in page.Items)
            {
                rows.Add(new MediaItem(service.Name)
                {
                    Icon = LuxIcons.Services,
                    Opens = true,
                    Open = () => this.OpenCatalogAsync(service.Name, MusicCatalogs.Service(service.Ref)),
                });
            }
            return new MediaPage(rows, page.Total);
        }));
    }

    /// <summary>
    /// Opens a catalog: the favorites, a service, the radio or a folder of them, without a search field, as the tab Search
    /// searches the services merged in the library
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="path">The path of the catalog, of <see cref="MusicCatalogs"/></param>
    /// <returns>A task that completes once the page opened</returns>
    public Task OpenCatalogAsync(string title, string path)
    {
        return TabsPage.Shown.OpenAsync(new ListPage(this._services, title, async (offset, count, _, token) =>
        {
            string playerId = this._commands.PlayerId;
            Page<CatalogItem> page = await this._client.CatalogAsync(playerId, path, offset, count, token);
            return new MediaPage(page.Items.Select(this.Row).ToList(), page.Total);
        }));
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The row of an item of a catalog: a folder opens, a content or a station plays, a section is a heading;
    /// an item that stands for an album opens the album
    /// </summary>
    /// <param name="item">The item</param>
    /// <returns>The row</returns>
    private MediaItem Row(CatalogItem item)
    {
        bool folder;

        if (item.Kind == CatalogKind.Section)
            return new MediaItem(item.Title) { Heading = true };
        if (item.Album is not null)
            return this._navigator.Row(item.Album);

        folder = item.Kind == CatalogKind.Folder;
        return new MediaItem(item.Title, item.Subtitle)
        {
            ImageKey = item.ImageKey,
            Icon = MusicIcons.Of(item.Kind),
            Opens = folder,
            Open = folder ? () => this.OpenCatalogAsync(item.Title, MusicCatalogs.Folder(item.Ref)) : () => this._commands.PlayAsync(item.Ref, ItemAction.PlayNow),
            Actions = [.. MusicActions.Of(item).Select(action => this._commands.ItemRow(action, item.Ref))],
        };
    }

    #endregion
}
