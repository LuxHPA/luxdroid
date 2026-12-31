// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

namespace LuxDroid.Core;

/// <summary>
/// The edits of a list whose rows are named by their places: one at a time, and only on rows read since the edit
/// before, as an edit moves the places of the others. Used on one thread.
/// </summary>
public sealed class PlacedEdits
{
    #region Class fields

    /// <summary>
    /// An edit runs, up to the reading of the rows after it
    /// </summary>
    private bool _editing;

    /// <summary>
    /// The rows shown stand at their places
    /// </summary>
    private bool _placed;

    #endregion

    #region Public methods

    /// <summary>
    /// The rows are being read again: those shown may have moved
    /// </summary>
    public void Reading()
    {
        this._placed = false;
    }

    /// <summary>
    /// The rows read are shown
    /// </summary>
    public void Shown()
    {
        this._placed = true;
    }

    /// <summary>
    /// Runs <paramref name="edit"/> and then <paramref name="reread"/>, whatever the edit did; on rows that may have
    /// moved only <paramref name="reread"/>, and nothing while another edit runs, whose reading brings the rows back:
    /// <paramref name="dropped"/> then tells that the edit was not made
    /// </summary>
    /// <param name="edit">Edits the list on the music server</param>
    /// <param name="reread">Reads the rows again</param>
    /// <param name="dropped">Tells that the edit was not made</param>
    /// <returns>A task that completes once the rows are read again</returns>
    public async Task RunAsync(Func<Task> edit, Func<Task> reread, Action dropped)
    {
        if (this._editing)
        {
            dropped();
            return;
        }

        this._editing = true;
        try
        {
            if (this._placed)
            {
                this._placed = false;
                await edit();
            }
            else
            {
                dropped();
            }
        }
        finally
        {
            try
            {
                await reread();
            }
            finally
            {
                this._editing = false;
            }
        }
    }

    #endregion
}
