// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Localization;
using LuxDroid.Server;
using System.Net;
using LuxDroid.Design;
using LuxHPA.Api.Client;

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
        string? cause = Cause(texts, error);

        logger.LogWarning(error, "{Failure}", failure);
        Snackbar.Show(cause is null ? failure : texts["music.failed", failure, cause], error: true, action: action);
    }

    /// <summary>
    /// The cause of the failure of a request to LuxDSP in the words of the user, when it is one the user can act on, as
    /// LuxDSP not answering or refusing the access
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="error">The failure</param>
    /// <returns>The cause; null for one the user cannot act on</returns>
    public static string? Cause(IStringLocalizer<AppTexts> texts, Exception error)
    {
        if (error is HttpRequestException || error is TaskCanceledException)
            return texts["errors.unreachable"].Value;
        if (error is not ApiException refused)
            return null;

        return refused.Status switch
        {
            // A success that fails holds no model of LuxDSP: something else answered at its address, as a proxy
            >= HttpStatusCode.OK and < HttpStatusCode.Ambiguous => texts["errors.unreachable"].Value,
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => texts["errors.denied"].Value,
            HttpStatusCode.NotFound => texts["errors.notFound"].Value,
            HttpStatusCode.UnprocessableEntity or HttpStatusCode.NotImplemented => texts["errors.notSupported"].Value,
            _ => null,
        };
    }
}
