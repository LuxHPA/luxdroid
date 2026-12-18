// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Output;
using System.Buffers.Binary;

namespace LuxDroid.Core;

/// <summary>
/// The PCM formats a driver can be fed with, and the lossless conversion of the test files to them. A file is sent in
/// its own format, or carried losslessly in a wider integer format, or in 32-bit float, which holds every sample of up
/// to 24 bits exactly: every sample keeps its value and its rate
/// </summary>
public static class SampleFormats
{
    #region Static fields

    /// <summary>
    /// The formats the Android drivers take, in order of preference for a file: the exact integer format, the wider
    /// integer formats, float
    /// </summary>
    private static readonly PcmFormat[] s_preference = new PcmFormat[] { PcmFormat.S16Le, PcmFormat.S24PackedLe, PcmFormat.S32Le, PcmFormat.F32Le };

    #endregion

    #region Public methods

    /// <summary>
    /// Bytes of one sample of one channel
    /// </summary>
    /// <param name="format">The format</param>
    /// <returns>The bytes of a sample</returns>
    public static int Bytes(this PcmFormat format)
    {
        return format switch
        {
            PcmFormat.S16Le => 2,
            PcmFormat.S24PackedLe => 3,
            PcmFormat.S24In32Le => 4,
            PcmFormat.S32Le => 4,
            PcmFormat.F32Le => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };
    }

    /// <summary>
    /// Bits of the format, which tell an exact match from a wider carrier
    /// </summary>
    /// <param name="format">The format</param>
    /// <returns>The bits of a sample</returns>
    public static int Bits(this PcmFormat format)
    {
        return format switch
        {
            PcmFormat.S16Le => 16,
            PcmFormat.S24PackedLe => 24,
            PcmFormat.S24In32Le => 24,
            PcmFormat.S32Le => 32,
            PcmFormat.F32Le => 32,
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };
    }

    /// <summary>
    /// The name of the format in the messages
    /// </summary>
    /// <param name="format">The format</param>
    /// <returns>The name</returns>
    public static string Name(this PcmFormat format)
    {
        return format switch
        {
            PcmFormat.S16Le => "16-bit integer",
            PcmFormat.S24PackedLe => "24-bit integer, packed",
            PcmFormat.S24In32Le => "24-bit integer in 32 bits (8.24)",
            PcmFormat.S32Le => "32-bit integer",
            PcmFormat.F32Le => "32-bit float",
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };
    }

    /// <summary>
    /// Whether every sample of <paramref name="bits"/> bits is carried exactly
    /// </summary>
    /// <param name="format">The format</param>
    /// <param name="bits">The bits of the samples</param>
    /// <returns>True when the format carries them</returns>
    public static bool Carries(this PcmFormat format, int bits)
    {
        return format switch
        {
            PcmFormat.S16Le => bits <= 16,
            PcmFormat.S24PackedLe => bits <= 24,
            PcmFormat.S24In32Le => bits <= 24,
            PcmFormat.F32Le => bits <= 24,
            PcmFormat.S32Le => bits <= 32,
            _ => false,
        };
    }

    /// <summary>
    /// The formats among those <paramref name="available"/> that carry PCM of <paramref name="bits"/> bits losslessly,
    /// in order of preference: the exact integer format, wider integer formats, float
    /// </summary>
    /// <param name="bits">The bits of the samples</param>
    /// <param name="available">Whether the driver takes a format</param>
    /// <returns>The carriers</returns>
    public static List<PcmFormat> Carriers(int bits, Func<PcmFormat, bool> available)
    {
        List<PcmFormat> carriers = new List<PcmFormat>(s_preference.Length);

        foreach (PcmFormat format in s_preference)
        {
            if (format.Carries(bits) && available(format))
                carriers.Add(format);
        }
        return carriers;
    }

    /// <summary>
    /// Converts interleaved signed little-endian PCM of <paramref name="bits"/> bits (16, or 24 packed in three bytes)
    /// to <paramref name="to"/>, which carries it losslessly
    /// </summary>
    /// <param name="source">The samples</param>
    /// <param name="bits">The bits of the samples</param>
    /// <param name="to">The format to write</param>
    /// <param name="destination">Holds every sample in <paramref name="to"/></param>
    /// <returns>The bytes written to <paramref name="destination"/></returns>
    public static int Convert(ReadOnlySpan<byte> source, int bits, PcmFormat to, Span<byte> destination)
    {
        int sourceBytes = bits / 8;
        int width = to.Bytes();
        int samples = source.Length / sourceBytes;
        bool wide = sourceBytes == 3;
        int value;
        int shift;
        float scale;

        // One loop per format: the format is chosen once per call; a file already in the format is copied
        switch (to)
        {
            case PcmFormat.S16Le:
                if (!wide)
                {
                    source.Slice(0, samples * 2).CopyTo(destination);
                    break;
                }
                for (int index = 0; index < samples; index++)
                {
                    value = (source[index * 3] << 8 | source[index * 3 + 1] << 16 | source[index * 3 + 2] << 24) >> 8;
                    BinaryPrimitives.WriteInt16LittleEndian(destination.Slice(index * 2, 2), (short)value);
                }
                break;
            case PcmFormat.S24PackedLe:
                if (wide)
                {
                    source.Slice(0, samples * 3).CopyTo(destination);
                    break;
                }
                for (int index = 0; index < samples; index++)
                {
                    value = BinaryPrimitives.ReadInt16LittleEndian(source.Slice(index * 2, 2)) << (24 - bits);
                    destination[index * 3] = (byte)value;
                    destination[index * 3 + 1] = (byte)(value >> 8);
                    destination[index * 3 + 2] = (byte)(value >> 16);
                }
                break;
            case PcmFormat.S24In32Le:
            case PcmFormat.S32Le:
                // 8.24 is right-aligned and sign-extended, as the ring holds it; 32-bit integer is left-aligned
                shift = (to == PcmFormat.S24In32Le ? 24 : 32) - bits;
                for (int index = 0; index < samples; index++)
                {
                    value = wide
                        ? (source[index * 3] << 8 | source[index * 3 + 1] << 16 | source[index * 3 + 2] << 24) >> 8
                        : BinaryPrimitives.ReadInt16LittleEndian(source.Slice(index * 2, 2));
                    BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(index * 4, 4), value << shift);
                }
                break;
            case PcmFormat.F32Le:
                scale = 1u << (bits - 1);
                for (int index = 0; index < samples; index++)
                {
                    value = wide
                        ? (source[index * 3] << 8 | source[index * 3 + 1] << 16 | source[index * 3 + 2] << 24) >> 8
                        : BinaryPrimitives.ReadInt16LittleEndian(source.Slice(index * 2, 2));
                    BinaryPrimitives.WriteSingleLittleEndian(destination.Slice(index * 4, 4), value / scale);
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(to), to, null);
        }
        return samples * width;
    }

    #endregion
}
