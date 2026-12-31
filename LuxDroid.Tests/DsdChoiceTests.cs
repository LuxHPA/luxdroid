// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using LuxHPA.Output;

namespace LuxDroid.Tests;

/// <summary>
/// The DSD format the player sends a driver
/// </summary>
public class DsdChoiceTests
{
    #region Public methods

    /// <summary>
    /// A driver without DSD formats plays PCM only
    /// </summary>
    [Fact]
    public void NoFormatsPlayPcmOnly()
    {
        Assert.Null(DsdChoice.Pick([], preferDop: true));
    }

    /// <summary>
    /// A driver that carries both ways takes the way asked for, each the first of its kind
    /// </summary>
    [Fact]
    public void BothWaysTakeTheWayAskedForFirstOfItsKind()
    {
        List<DsdFormat> formats = [DsdFormat.U32Be, DsdFormat.DopPacked24Le, DsdFormat.U8, DsdFormat.DopS32LeftLe];

        Assert.Equal(DsdFormat.DopPacked24Le, DsdChoice.Pick(formats, preferDop: true));
        Assert.Equal(DsdFormat.U32Be, DsdChoice.Pick(formats, preferDop: false));
    }

    /// <summary>
    /// A driver that carries one way takes it whatever is asked for
    /// </summary>
    [Fact]
    public void OneWayIsTakenWhateverIsAskedFor()
    {
        Assert.Equal(DsdFormat.DopS32LeftLe, DsdChoice.Pick([DsdFormat.DopS32LeftLe], preferDop: false));
        Assert.Equal(DsdFormat.U16Le, DsdChoice.Pick([DsdFormat.U16Le, DsdFormat.U32Le], preferDop: true));
    }

    #endregion
}
