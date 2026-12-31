// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

namespace LuxDroid.Core;

/// <summary>
/// A reading of LuxDSP repeated until LuxDSP answers it
/// </summary>
public static class RepeatedReading
{
    #region Public methods

    /// <summary>
    /// Runs <paramref name="read"/> until it succeeds, while <paramref name="wanted"/> says the answer still serves
    /// </summary>
    /// <param name="read">Reads and hands over the answer</param>
    /// <param name="wanted">Whether the answer still serves: a newer reading replaces this one</param>
    /// <param name="delay">The wait after a number of failures</param>
    /// <param name="failed">Receives each failure</param>
    /// <param name="cancellationToken">Stops the readings</param>
    /// <returns>A task that completes once LuxDSP answered or the answer serves no more</returns>
    public static async Task RunAsync(
        Func<Task> read, Func<bool> wanted, Func<long, TimeSpan> delay, Action<Exception> failed,
        CancellationToken cancellationToken)
    {
        for (long failures = 1; wanted(); failures++)
        {
            try
            {
                await read();
                return;
            }
            catch (Exception error)
            {
                cancellationToken.ThrowIfCancellationRequested();
                failed(error);
            }
            await Task.Delay(delay(failures), cancellationToken);
        }
    }

    #endregion
}
