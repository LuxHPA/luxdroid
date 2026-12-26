// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Api.Presentation;
using Microsoft.Extensions.Localization;

namespace LuxDroid.Localization;

/// <summary>
/// The texts of the formats and of the signal path as the app words them: a text of <see cref="AppTexts"/> comes before
/// the one the applications share
/// </summary>
public sealed class AppPresentationTexts : IStringLocalizer<PresentationTexts>
{
    #region Class fields

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _app;

    /// <summary>
    /// The texts the applications share
    /// </summary>
    private readonly StringLocalizer<PresentationTexts> _shared;

    #endregion

    #region Constructor

    /// <summary>
    /// Reads the texts from their resources
    /// </summary>
    /// <param name="app">The texts of the app</param>
    /// <param name="factory">Reads the resources</param>
    public AppPresentationTexts(IStringLocalizer<AppTexts> app, IStringLocalizerFactory factory)
    {
        this._app = app;
        this._shared = new StringLocalizer<PresentationTexts>(factory);
    }

    #endregion

    #region Public methods

    /// <inheritdoc />
    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
        this._shared.GetAllStrings(includeParentCultures).Select(text => this[text.Name]);

    #endregion

    #region Properties

    /// <inheritdoc />
    public LocalizedString this[string name]
    {
        get
        {
            LocalizedString own = this._app[name];
            return own.ResourceNotFound ? this._shared[name] : own;
        }
    }

    /// <inheritdoc />
    public LocalizedString this[string name, params object[] arguments]
    {
        get
        {
            LocalizedString own = this._app[name, arguments];
            return own.ResourceNotFound ? this._shared[name, arguments] : own;
        }
    }

    #endregion
}
