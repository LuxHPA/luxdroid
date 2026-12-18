// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Player.Configuration;
using System.Buffers.Binary;
using System.Text;

namespace LuxDroid.Core;

/// <summary>
/// The codec-specific data Android's Opus decoder takes: the identification header in <c>csd-0</c>, the codec delay in
/// <c>csd-1</c> and the seek pre-roll in <c>csd-2</c>, both as nanoseconds in a little-endian u64. The pre-skip, the
/// codec delay and the seek pre-roll are zero: every packet decodes to the units of its TOC, and the player drops the
/// pre-skip of each epoch itself.
/// </summary>
public static class OpusCodecData
{
    #region Constants

    /// <summary>
    /// The rate of the decoded PCM and of the header
    /// </summary>
    public const int RATE_HZ = 48_000;

    /// <summary>
    /// The bytes of the identification header with channel mapping family 0
    /// </summary>
    private const int HEADER_BYTES = 19;

    #endregion

    #region Public methods

    /// <summary>
    /// The identification header (<c>OpusHead</c>, RFC 7845 §5.1) of a stream at 48 kHz with the
    /// <see cref="IOpusDecoder.CHANNELS"/> of the player, stereo, version 1, with zero pre-skip and output gain and
    /// channel mapping family 0, which covers stereo
    /// </summary>
    /// <returns>The 19 bytes of the header</returns>
    public static byte[] Header()
    {
        byte[] header = new byte[HEADER_BYTES];

        // The pre-skip at 10, the output gain at 16 and the mapping family at 18 stay zero
        Encoding.ASCII.GetBytes("OpusHead", header);
        header[8] = 1;
        header[9] = IOpusDecoder.CHANNELS;
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(12), RATE_HZ);
        return header;
    }

    /// <summary>
    /// A duration as the decoder takes it in <c>csd-1</c> and <c>csd-2</c>: nanoseconds in a little-endian u64
    /// </summary>
    /// <param name="nanoseconds">The duration</param>
    /// <returns>The 8 bytes of the duration</returns>
    public static byte[] Duration(ulong nanoseconds)
    {
        byte[] duration = new byte[sizeof(ulong)];

        BinaryPrimitives.WriteUInt64LittleEndian(duration, nanoseconds);
        return duration;
    }

    #endregion
}
