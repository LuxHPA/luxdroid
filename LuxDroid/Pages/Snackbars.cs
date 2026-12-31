// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Localization;
using LuxDroid.Design;
using LuxHPA.Api.Presentation;

namespace LuxDroid.Pages;

/// <summary>
/// The failures of the requests to LuxDSP, told by the Snackbar in the words of the user
/// </summary>
public static class Snackbars
{
    /// <summary>
    /// Shows the failure of a request to LuxDSP in the words of the user: what failed, with the cause when it is one
    /// the user can act on, as LuxDSP not answering or refusing the access; the technical detail goes to the log
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="failure">What failed</param>
    /// <param name="error">The failure</param>
    /// <param name="logger">The log</param>
    /// <param name="action">The button of the Snackbar, as Riprova, with what it does</param>
    public static void Failure(IStringLocalizer<AppTexts> texts, string failure, Exception error, ILogger logger, SnackbarAction? action = null)
    {
        logger.LogWarning(error, "{Failure}", failure);
        Snackbar.Show(texts.Failure(failure, error), error: true, action: action);
    }

    /// <summary>
    /// Shows that an edit of a list was not made, as the list changed in the meantime
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="failure">The key of the text of the edit that was not made</param>
    /// <param name="changed">The key of the text of the list that changed</param>
    public static void ListChanged(IStringLocalizer<AppTexts> texts, string failure, string changed) =>
        Snackbar.Show(texts["music.failed", texts[failure], texts[changed]], error: true);
}
