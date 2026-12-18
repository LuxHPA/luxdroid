// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

namespace LuxDroid.Core;

/// <summary>
/// The headings of the discs of an album read a page at a time: an album with more than one disc, or whose first track
/// is on a disc past the first, has the heading of each disc before the first track of the disc
/// </summary>
public sealed class DiscHeadings
{
    #region Class fields

    /// <summary>
    /// The disc of the last heading, which a new disc follows with its own
    /// </summary>
    private int? _lastDisc;

    /// <summary>
    /// The album shows the headings of its discs
    /// </summary>
    private bool _shown;

    #endregion

    #region Public methods

    /// <summary>
    /// Starts the album again from its first page
    /// </summary>
    /// <param name="discs">The disc of each track of the first page; null for a track without one</param>
    public void Start(IReadOnlyList<int?> discs)
    {
        this._lastDisc = null;
        this._shown = discs.Distinct().Count() > 1 || (discs.Count > 0 && discs[0] > 1);
    }

    /// <summary>
    /// Whether the heading of <paramref name="disc"/> goes before the track: the first track of each disc has it
    /// </summary>
    /// <param name="disc">The disc of the track; null for a track without one</param>
    /// <returns>Whether the heading goes before the track</returns>
    public bool Heads(int? disc)
    {
        if (!this._shown || !disc.HasValue || disc.Value == this._lastDisc)
            return false;

        this._lastDisc = disc.Value;
        return true;
    }

    #endregion
}
