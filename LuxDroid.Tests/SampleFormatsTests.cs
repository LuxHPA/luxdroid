// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using LuxHPA.Output;
using System.Buffers.Binary;

namespace LuxDroid.Tests;

/// <summary>
/// The conversions of the samples of the test files to the carriers of the outputs
/// </summary>
public class SampleFormatsTests
{
    #region Public methods

    /// <summary>
    /// Widening to 32-bit integer and to float keeps every 16-bit value
    /// </summary>
    [Fact]
    public void WideningKeepsEveryValue()
    {
        short[] values = [short.MinValue, -1, 0, 1, short.MaxValue];
        byte[] source = new byte[values.Length * 2];
        byte[] wide = new byte[values.Length * 4];
        byte[] single = new byte[values.Length * 4];
        int[] widened = new int[values.Length];
        int[] back = new int[values.Length];

        for (int i = 0; i < values.Length; i++)
            BinaryPrimitives.WriteInt16LittleEndian(source.AsSpan(i * 2), values[i]);

        SampleFormats.Convert(source, 16, PcmFormat.S32Le, wide);
        for (int i = 0; i < values.Length; i++)
            widened[i] = BinaryPrimitives.ReadInt32LittleEndian(wide.AsSpan(i * 4)) >> 16;
        Assert.Equal([-32768, -1, 0, 1, 32767], widened);

        SampleFormats.Convert(source, 16, PcmFormat.F32Le, single);
        for (int i = 0; i < values.Length; i++)
            back[i] = (int)(BinaryPrimitives.ReadSingleLittleEndian(single.AsSpan(i * 4)) * 32768.0f);
        Assert.Equal([-32768, -1, 0, 1, 32767], back);
    }

    /// <summary>
    /// The carriers of a bit depth are at least as wide as it
    /// </summary>
    [Fact]
    public void CarriersNeverNarrow()
    {
        Assert.Equal([PcmFormat.S24PackedLe, PcmFormat.S32Le, PcmFormat.F32Le], SampleFormats.Carriers(24, _ => true));
        Assert.Empty(SampleFormats.Carriers(24, format => format == PcmFormat.S16Le));
    }

    #endregion
}
