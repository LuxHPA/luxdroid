// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;

namespace LuxDroid.Tests;

/// <summary>
/// The codec-specific data of Android's Opus decoder
/// </summary>
public class OpusCodecDataTests
{
    #region Public methods

    /// <summary>
    /// The header is the identification header of RFC 7845 for stereo at 48 kHz: version 1, zero pre-skip and gain,
    /// mapping family 0
    /// </summary>
    [Fact]
    public void HeaderIsStereoAt48KilohertzWithZeroPreSkip()
    {
        Assert.Equal(
            [
                (byte)'O', (byte)'p', (byte)'u', (byte)'s', (byte)'H', (byte)'e', (byte)'a', (byte)'d',
                1, 2, 0x00, 0x00, 0x80, 0xBB, 0x00, 0x00, 0x00, 0x00, 0,
            ],
            OpusCodecData.Header());
    }

    /// <summary>
    /// A duration is its nanoseconds as a little-endian u64, zero included
    /// </summary>
    [Fact]
    public void DurationIsLittleEndianNanoseconds()
    {
        Assert.Equal(new byte[8], OpusCodecData.Duration(0));
        // 80 ms, the seek pre-roll of RFC 7845
        Assert.Equal([0x00, 0xB4, 0xC4, 0x04, 0x00, 0x00, 0x00, 0x00], OpusCodecData.Duration(80_000_000));
        Assert.Equal([0x08, 0x07, 0x06, 0x05, 0x04, 0x03, 0x02, 0x01], OpusCodecData.Duration(0x0102030405060708));
    }

    #endregion
}
