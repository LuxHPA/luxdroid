// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;

namespace LuxDroid.Tests;

/// <summary>
/// The edits of a list by the places of its rows
/// </summary>
public class PlacedEditsTests
{
    #region Public methods

    /// <summary>
    /// While an edit runs, up to the reading of the rows after it, another one is told as dropped; the next one runs
    /// after
    /// </summary>
    /// <returns>A task that completes with the test</returns>
    [Fact(Timeout = 10_000)]
    public async Task OneEditRunsAtATime()
    {
        PlacedEdits edits = new PlacedEdits();
        TaskCompletionSource answered = new TaskCompletionSource();
        TaskCompletionSource read = new TaskCompletionSource();
        List<string> done = [];
        Func<Task> reread = async () =>
        {
            edits.Reading();
            await read.Task;
            edits.Shown();
        };

        edits.Shown();
        Task first = edits.RunAsync(async () =>
        {
            done.Add("first");
            await answered.Task;
        }, reread, Unexpected);
        await edits.RunAsync(() => Edit(done, "while it runs"), reread, () => done.Add("dropped"));
        answered.SetResult();
        await edits.RunAsync(() => Edit(done, "while the rows are read"), reread, () => done.Add("dropped again"));
        read.SetResult();
        await first;
        await edits.RunAsync(() => Edit(done, "after"), reread, Unexpected);

        Assert.Equal(["first", "dropped", "dropped again", "after"], done);
    }

    /// <summary>
    /// Rows not read since the last edit, or being read, are read again in place of the edit,
    /// which is told as dropped
    /// </summary>
    /// <returns>A task that completes with the test</returns>
    [Fact]
    public async Task RowsThatMayHaveMovedAreReadAgainFirst()
    {
        PlacedEdits edits = new PlacedEdits();
        List<string> done = [];

        edits.Shown();
        await edits.RunAsync(() => Edit(done, "first"), () => Edit(done, "reading failed"), Unexpected);
        await edits.RunAsync(() => Edit(done, "on old rows"), () =>
        {
            edits.Shown();
            return Edit(done, "rows read");
        }, () => done.Add("dropped"));
        await edits.RunAsync(() => Edit(done, "second"), () => Edit(done, "rows read"), Unexpected);

        Assert.Equal(["first", "reading failed", "dropped", "rows read", "second", "rows read"], done);
    }

    /// <summary>
    /// The rows are read again after an edit that failed as well
    /// </summary>
    /// <returns>A task that completes with the test</returns>
    [Fact]
    public async Task AFailedEditReadsTheRowsAgain()
    {
        PlacedEdits edits = new PlacedEdits();
        List<string> done = [];

        edits.Shown();
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => edits.RunAsync(() => throw new InvalidOperationException(), () => Edit(done, "rows read"), Unexpected));

        Assert.Equal(["rows read"], done);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Fails the test: an edit that runs is not dropped
    /// </summary>
    private static void Unexpected() => Assert.Fail("the edit was dropped");

    /// <summary>
    /// Notes what ran
    /// </summary>
    /// <param name="done">What ran so far</param>
    /// <param name="what">What runs</param>
    /// <returns>A completed task</returns>
    private static Task Edit(List<string> done, string what)
    {
        done.Add(what);
        return Task.CompletedTask;
    }

    #endregion
}
