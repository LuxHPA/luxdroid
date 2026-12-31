// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;

namespace LuxDroid.Tests;

/// <summary>
/// A reading of LuxDSP repeated until LuxDSP answers it
/// </summary>
public class RepeatedReadingTests
{
    #region Public methods

    /// <summary>
    /// A reading that fails is tried again after the wait of its failures, until it succeeds
    /// </summary>
    /// <returns>A task that completes with the test</returns>
    [Fact]
    public async Task AFailedReadingIsTriedAgain()
    {
        int reads = 0;
        List<long> waits = [];
        List<Exception> failures = [];

        await RepeatedReading.RunAsync(
            () => ++reads < 3 ? throw new TimeoutException() : Task.CompletedTask, () => true,
            failed =>
            {
                waits.Add(failed);
                return TimeSpan.Zero;
            }, failures.Add, CancellationToken.None);

        Assert.Equal(3, reads);
        Assert.Equal([1, 2], waits);
        Assert.Equal(2, failures.Count);
    }

    /// <summary>
    /// A reading overtaken by a newer one ends at its failure
    /// </summary>
    /// <returns>A task that completes with the test</returns>
    [Fact]
    public async Task AReadingOvertakenEnds()
    {
        int reads = 0;

        await RepeatedReading.RunAsync(
            () =>
            {
                reads++;
                throw new TimeoutException();
            }, () => reads == 0, _ => TimeSpan.Zero, _ => { }, CancellationToken.None);

        Assert.Equal(1, reads);
    }

    /// <summary>
    /// A reading stopped by its owner reports no failure
    /// </summary>
    /// <returns>A task that completes with the test</returns>
    [Fact]
    public async Task AStoppedReadingReportsNoFailure()
    {
        using CancellationTokenSource stop = new CancellationTokenSource();
        List<Exception> failures = [];

        await Assert.ThrowsAsync<OperationCanceledException>(() => RepeatedReading.RunAsync(
            () =>
            {
                stop.Cancel();
                throw new TimeoutException();
            }, () => true, _ => TimeSpan.Zero, failures.Add, stop.Token));

        Assert.Empty(failures);
    }

    #endregion
}
