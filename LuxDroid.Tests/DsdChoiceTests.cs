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
        List<string> formats = ["u32be", "dop24_3", "u8", "dop"];

        Assert.Equal(DsdFormat.DopPacked24Le, DsdChoice.Pick(formats, preferDop: true));
        Assert.Equal(DsdFormat.U32Be, DsdChoice.Pick(formats, preferDop: false));
    }

    /// <summary>
    /// A driver that carries one way takes it whatever is asked for
    /// </summary>
    [Fact]
    public void OneWayIsTakenWhateverIsAskedFor()
    {
        Assert.Equal(DsdFormat.DopS32LeftLe, DsdChoice.Pick(["dop"], preferDop: false));
        Assert.Equal(DsdFormat.U16Le, DsdChoice.Pick(["u16le", "u32le"], preferDop: true));
    }

    /// <summary>
    /// Each native name maps to its format, and an unknown name to 32-bit big-endian
    /// </summary>
    [Fact]
    public void NativeNamesMapToTheirFormats()
    {
        Assert.Equal(DsdFormat.U8, DsdChoice.Pick(["u8"], preferDop: false));
        Assert.Equal(DsdFormat.U16Be, DsdChoice.Pick(["u16be"], preferDop: false));
        Assert.Equal(DsdFormat.U32Le, DsdChoice.Pick(["u32le"], preferDop: false));
        Assert.Equal(DsdFormat.U32Be, DsdChoice.Pick(["u32be"], preferDop: false));
        Assert.Equal(DsdFormat.U32Be, DsdChoice.Pick(["other"], preferDop: false));
    }

    #endregion
}
