// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxDroid.Settings;
using SourceSettings = LuxDroid.Settings.SourceSettings;
using LuxDroid.Design;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// Where the player gets its audio from: the address of LuxDSP, used as it is, on the home network or through the
/// proxy
/// </summary>
public sealed class SourcePage : SettingsFormPage
{
    #region Class fields

    /// <summary>
    /// The address of LuxDSP
    /// </summary>
    private readonly TextField _server;

    /// <summary>
    /// Any certificate of LuxDSP is accepted over HTTPS
    /// </summary>
    private readonly ToggleRow _anyCertificate;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page, in the first run when <paramref name="next"/> is set
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="settings">The settings</param>
    /// <param name="next">In the first run, where «Continue» goes: the page is then the first one of the stack, without the arrow back</param>
    public SourcePage(IStringLocalizer<AppTexts> texts, AppSettingsStore settings, Func<Task>? next = null)
        : base(texts, settings, texts["source.luxdsp"], next, back: next is null)
    {
        this._server = new TextField(texts["source.address"], settings.Source.Server?.AbsoluteUri, Keyboard.Url);
        this._anyCertificate = new ToggleRow(texts["source.anyCertificate"], settings.Source.AnyCertificate);
        this.AddFields(this._server, this._anyCertificate);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    /// <remarks>
    /// The address is an http or https URL of the root of LuxDSP, where the players connect too
    /// </remarks>
    protected override bool Collect()
    {
        string? text = this.Required(this._server);
        if (text is null)
            return false;

        if (!Uri.TryCreate(text.Trim(), UriKind.Absolute, out Uri? server)
            || (server.Scheme != Uri.UriSchemeHttp && server.Scheme != Uri.UriSchemeHttps)
            || server.AbsolutePath != "/" || !string.IsNullOrEmpty(server.Query) || !string.IsNullOrEmpty(server.Fragment)
            || !string.IsNullOrEmpty(server.UserInfo))
        {
            this._server.Error = this.Texts["errors.serverUrl"].Value;
            return false;
        }
        this.Settings.Save(new SourceSettings(server, this._anyCertificate.On));
        return true;
    }

    #endregion
}
