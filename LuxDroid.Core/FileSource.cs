// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Output;

namespace LuxDroid.Core;

/// <summary>
/// How the samples of a file become the frames of the ring
/// </summary>
internal abstract class Packing
{
    #region Public methods

    /// <summary>
    /// Packs the whole frames of <paramref name="input"/>, which <paramref name="output"/> holds
    /// </summary>
    /// <param name="input">The bytes of the file</param>
    /// <param name="output">The frames of the ring</param>
    /// <returns>The bytes written</returns>
    public abstract int Pack(ReadOnlySpan<byte> input, Span<byte> output);

    #endregion

    #region Properties

    /// <summary>
    /// Bytes of the file that make one frame of the ring
    /// </summary>
    public abstract int InFrame { get; }

    /// <summary>
    /// Bytes of one frame of the ring
    /// </summary>
    public abstract int OutFrame { get; }

    /// <summary>
    /// Units of the file (PCM frames, DSD bytes per channel) in one frame of the ring
    /// </summary>
    public abstract int UnitsPerFrame { get; }

    #endregion
}

/// <summary>
/// PCM of the file, widened to a format that carries it unchanged
/// </summary>
internal sealed class PcmPacking : Packing
{
    #region Class fields

    /// <summary>
    /// Bits of the samples of the file: 16, or 24 packed in three bytes
    /// </summary>
    private readonly int _bits;

    /// <summary>
    /// The format of the ring
    /// </summary>
    private readonly PcmFormat _to;

    /// <summary>
    /// The channels of the file
    /// </summary>
    private readonly int _channels;

    #endregion

    #region Constructor

    /// <summary>
    /// A packing into <paramref name="to"/> of a file of <paramref name="bits"/> bits and <paramref name="channels"/>
    /// channels
    /// </summary>
    /// <param name="bits">Bits of the samples of the file: 16, or 24 packed in three bytes</param>
    /// <param name="to">The format of the ring</param>
    /// <param name="channels">The channels of the file</param>
    public PcmPacking(int bits, PcmFormat to, int channels)
    {
        this._bits = bits;
        this._to = to;
        this._channels = channels;
    }

    #endregion

    #region Public methods

    /// <inheritdoc />
    public override int Pack(ReadOnlySpan<byte> input, Span<byte> output)
    {
        return SampleFormats.Convert(input, this._bits, this._to, output);
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public override int InFrame => this._bits / 8 * this._channels;

    /// <inheritdoc />
    public override int OutFrame => this._to.Bytes() * this._channels;

    /// <inheritdoc />
    public override int UnitsPerFrame => 1;

    #endregion
}

/// <summary>
/// DSD of the file, one byte per channel interleaved and first bit in time most significant, as native DSD words or
/// DoP, in the storage of the ring
/// </summary>
internal sealed class DsdPacking : Packing
{
    #region Constants

    /// <summary>
    /// The DoP marker of the frames with an even phase
    /// </summary>
    private const byte DOP_MARKER_EVEN = 0x05;

    /// <summary>
    /// The DoP marker of the frames with an odd phase
    /// </summary>
    private const byte DOP_MARKER_ODD = 0xfa;

    #endregion

    #region Class fields

    /// <summary>
    /// The format of the ring
    /// </summary>
    private readonly DsdFormat _to;

    /// <summary>
    /// The channels of the file
    /// </summary>
    private readonly int _channels;

    /// <summary>
    /// Bytes of each channel in one frame, in time order
    /// </summary>
    private readonly int _payload;

    /// <summary>
    /// Bytes of each channel in one frame of the ring
    /// </summary>
    private readonly int _storage;

    /// <summary>
    /// The DoP marker of the next frame; the markers alternate frame by frame
    /// </summary>
    private int _phase;

    #endregion

    #region Constructor

    /// <summary>
    /// A packing into <paramref name="to"/> of a file of <paramref name="channels"/> channels
    /// </summary>
    /// <param name="to">The format of the ring</param>
    /// <param name="channels">The channels of the file</param>
    public DsdPacking(DsdFormat to, int channels)
    {
        switch (to)
        {
            case DsdFormat.U8:
                this._payload = 1;
                this._storage = 1;
                break;
            case DsdFormat.U16Le:
            case DsdFormat.U16Be:
                this._payload = 2;
                this._storage = 2;
                break;
            case DsdFormat.U32Le:
            case DsdFormat.U32Be:
                this._payload = 4;
                this._storage = 4;
                break;
            case DsdFormat.DopPacked24Le:
                this._payload = 2;
                this._storage = 3;
                break;
            case DsdFormat.DopS32LeftLe:
                this._payload = 2;
                this._storage = 4;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(to), to, null);
        }
        this._to = to;
        this._channels = channels;
    }

    #endregion

    #region Public methods

    /// <inheritdoc />
    public override int Pack(ReadOnlySpan<byte> input, Span<byte> output)
    {
        int channels = this._channels;
        int inFrame = this._payload * channels;
        int outFrame = this._storage * channels;
        int frames = input.Length / inFrame;
        bool littleEndian = this._to == DsdFormat.U16Le || this._to == DsdFormat.U32Le;
        int source;
        int word;
        byte marker;

        // One loop per format: the format is chosen once per call. The bytes of a channel in a frame, earliest first,
        // are at the channel and then one input frame of bytes apart
        switch (this._to)
        {
            case DsdFormat.U8:
                // The ring holds the bytes as the file does
                input.Slice(0, frames * inFrame).CopyTo(output);
                break;
            case DsdFormat.U16Le:
            case DsdFormat.U16Be:
                for (int frame = 0; frame < frames; frame++)
                {
                    for (int channel = 0; channel < channels; channel++)
                    {
                        source = frame * inFrame + channel;
                        word = (frame * channels + channel) * 2;
                        if (littleEndian)
                        {
                            output[word] = input[source + channels];
                            output[word + 1] = input[source];
                        }
                        else
                        {
                            output[word] = input[source];
                            output[word + 1] = input[source + channels];
                        }
                    }
                }
                break;
            case DsdFormat.U32Le:
            case DsdFormat.U32Be:
                for (int frame = 0; frame < frames; frame++)
                {
                    for (int channel = 0; channel < channels; channel++)
                    {
                        source = frame * inFrame + channel;
                        word = (frame * channels + channel) * 4;
                        if (littleEndian)
                        {
                            output[word] = input[source + 3 * channels];
                            output[word + 1] = input[source + 2 * channels];
                            output[word + 2] = input[source + channels];
                            output[word + 3] = input[source];
                        }
                        else
                        {
                            output[word] = input[source];
                            output[word + 1] = input[source + channels];
                            output[word + 2] = input[source + 2 * channels];
                            output[word + 3] = input[source + 3 * channels];
                        }
                    }
                }
                break;
            case DsdFormat.DopPacked24Le:
                for (int frame = 0; frame < frames; frame++)
                {
                    marker = this._phase == 0 ? DOP_MARKER_EVEN : DOP_MARKER_ODD;
                    this._phase ^= 1;
                    for (int channel = 0; channel < channels; channel++)
                    {
                        source = frame * inFrame + channel;
                        word = (frame * channels + channel) * 3;
                        output[word] = input[source + channels];
                        output[word + 1] = input[source];
                        output[word + 2] = marker;
                    }
                }
                break;
            default:
                // DoP in the top 24 bits of a 32-bit word
                for (int frame = 0; frame < frames; frame++)
                {
                    marker = this._phase == 0 ? DOP_MARKER_EVEN : DOP_MARKER_ODD;
                    this._phase ^= 1;
                    for (int channel = 0; channel < channels; channel++)
                    {
                        source = frame * inFrame + channel;
                        word = (frame * channels + channel) * 4;
                        output[word] = 0;
                        output[word + 1] = input[source + channels];
                        output[word + 2] = input[source];
                        output[word + 3] = marker;
                    }
                }
                break;
        }
        return frames * outFrame;
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public override int InFrame => this._payload * this._channels;

    /// <inheritdoc />
    public override int OutFrame => this._storage * this._channels;

    /// <inheritdoc />
    public override int UnitsPerFrame => this._payload;

    #endregion
}

/// <summary>
/// What a fill wrote: <paramref name="Bytes"/> of the ring, and whether the file ended with them
/// </summary>
/// <param name="Bytes">Bytes written</param>
/// <param name="End">The file ended: nothing follows</param>
internal readonly record struct Fill(int Bytes, bool End);

/// <summary>
/// Plays a test file held in memory, packed on the fly into the frames of the ring. It only copies and packs: the
/// writer of the ring calls it at steady state
/// </summary>
internal sealed class FileSource
{
    #region Class fields

    /// <summary>
    /// The content of the file
    /// </summary>
    private readonly byte[] _content;

    /// <summary>
    /// Starts again from the beginning at the end of the file
    /// </summary>
    private readonly bool _repeat;

    /// <summary>
    /// How the file becomes the frames of the ring
    /// </summary>
    private readonly Packing _packing;

    /// <summary>
    /// The byte of the file the next fill starts from
    /// </summary>
    private int _position;

    #endregion

    #region Constructor

    /// <summary>
    /// Plays <paramref name="content"/> through <paramref name="packing"/>
    /// </summary>
    /// <param name="content">The content of the file</param>
    /// <param name="repeat">Starts again from the beginning at the end of the file</param>
    /// <param name="packing">How the file becomes the frames of the ring</param>
    public FileSource(byte[] content, bool repeat, Packing packing)
    {
        this._content = content;
        this._repeat = repeat;
        this._packing = packing;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Packs the next frames of the file into <paramref name="output"/>, as many whole frames as it holds
    /// </summary>
    /// <param name="output">The free part of the ring</param>
    /// <returns>What the fill wrote</returns>
    public Fill Fill(Span<byte> output)
    {
        int inFrame = this._packing.InFrame;
        int outFrame = this._packing.OutFrame;
        int written = 0;
        int frames;

        while (true)
        {
            frames = Math.Min((output.Length - written) / outFrame, (this._content.Length - this._position) / inFrame);
            written += this._packing.Pack(this._content.AsSpan(this._position, frames * inFrame), output.Slice(written));
            this._position += frames * inFrame;
            if (this._content.Length - this._position >= inFrame)
                return new Fill(written, false);
            if (!this._repeat || this._content.Length < inFrame)
                return new Fill(written, true);
            this._position = 0;
            if (output.Length - written < outFrame)
                return new Fill(written, false);
        }
    }

    #endregion
}
