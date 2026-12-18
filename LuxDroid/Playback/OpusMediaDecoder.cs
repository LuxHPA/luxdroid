// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Media;
using Java.Nio;
using LuxDroid.Core;
using LuxHPA.Player.Configuration;

namespace LuxDroid.Playback;

/// <summary>
/// Android's Opus decoder, <c>MediaCodec</c> for <c>audio/opus</c>, in synchronous mode: each packet goes in and its
/// 16-bit stereo PCM at 48 kHz comes out before <see cref="Decode"/> returns. The pre-skip, the codec delay and the seek
/// pre-roll of the codec-specific data are zero: each packet decodes to the units of its TOC, and the player drops the
/// pre-skip. One thread at a time uses it.
/// </summary>
internal sealed unsafe class OpusMediaDecoder : IOpusDecoder
{
    #region Constants

    /// <summary>
    /// How long a buffer of the codec is awaited, in microseconds: a software decoder answers a packet in far less
    /// </summary>
    private const long TIMEOUT_US = 500_000;

    /// <summary>
    /// The bytes of a decoded frame: two 16-bit samples
    /// </summary>
    private const int FRAME_BYTES = 2 * sizeof(short);

    #endregion

    #region Class fields

    /// <summary>
    /// The codec
    /// </summary>
    private readonly MediaCodec _codec;

    /// <summary>
    /// The name of the codec, as the failures give it
    /// </summary>
    private readonly string _name;

    /// <summary>
    /// Receives the size and offset of each output buffer
    /// </summary>
    private readonly MediaCodec.BufferInfo _info = new MediaCodec.BufferInfo();

    /// <summary>
    /// The frames decoded since the codec started: the presentation time of the next packet
    /// </summary>
    private long _frames;

    /// <summary>
    /// A packet was offered to the codec since it started
    /// </summary>
    private bool _queued;

    #endregion

    #region Constructor

    /// <summary>
    /// A decoder at the start of a stream
    /// </summary>
    /// <exception cref="OpusDecodeException">Android has no Opus decoder, or it failed to start</exception>
    public OpusMediaDecoder()
    {
        try
        {
            this._codec = MediaCodec.CreateDecoderByType(MediaFormat.MimetypeAudioOpus);
        }
        catch (Java.Lang.Exception error)
        {
            throw new OpusDecodeException($"no decoder for {MediaFormat.MimetypeAudioOpus}: {error.Message}", error);
        }
        this._name = this._codec.Name;
        try
        {
            this.Start();
        }
        catch (Java.Lang.Exception error)
        {
            this._codec.Release();
            throw new OpusDecodeException($"{this._name} failed to start: {error.Message}", error);
        }
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Decodes one packet into <paramref name="pcm"/>, interleaved
    /// </summary>
    /// <param name="packet">The packet</param>
    /// <param name="pcm">Receives the frames: <see cref="IOpusDecoder.MAX_PACKET_FRAMES"/> frames hold any packet</param>
    /// <returns>The frames decoded</returns>
    /// <exception cref="OpusDecodeException">The codec refused the packet, did not answer it in time, or answered
    /// with PCM other than 16-bit stereo at 48 kHz</exception>
    public int Decode(ReadOnlySpan<byte> packet, Span<short> pcm)
    {
        int index;

        this._queued = true;
        try
        {
            index = this._codec.DequeueInputBuffer(TIMEOUT_US);
            if (index < 0)
                throw new OpusDecodeException($"{this._name} has no input buffer free");
            using (ByteBuffer input = this._codec.GetInputBuffer(index)!)
            {
                if (input.Capacity() < packet.Length)
                    throw new OpusDecodeException($"{this._name} input buffer of {input.Capacity()} bytes, packet of {packet.Length}");
                packet.CopyTo(new Span<byte>((void*)input.GetDirectBufferAddress(), packet.Length));
            }
            this._codec.QueueInputBuffer(index, 0, packet.Length, this._frames * 1_000_000 / OpusCodecData.RATE_HZ, MediaCodecBufferFlags.None);
            while (true)
            {
                int frames;

                index = this._codec.DequeueOutputBuffer(this._info, TIMEOUT_US);
                if (index == (int)MediaCodecInfoState.TryAgainLater)
                    throw new OpusDecodeException($"{this._name} did not decode a packet of {packet.Length} bytes in time");
                if (index == (int)MediaCodecInfoState.OutputFormatChanged)
                {
                    using MediaFormat format = this._codec.OutputFormat;

                    if (format.GetInteger(MediaFormat.KeyChannelCount) != IOpusDecoder.CHANNELS
                        || format.GetInteger(MediaFormat.KeySampleRate) != OpusCodecData.RATE_HZ
                        || (format.ContainsKey(MediaFormat.KeyPcmEncoding) && format.GetInteger(MediaFormat.KeyPcmEncoding) != (int)Encoding.Pcm16bit))
                        throw new OpusDecodeException($"{this._name} decodes to {format}, not 16-bit stereo at 48 kHz");
                    continue;
                }
                if (index < 0)
                    continue;
                // A packet decodes to 120 frames at least: only a buffer with frames answers it
                if (this._info.Size == 0)
                {
                    this._codec.ReleaseOutputBuffer(index, false);
                    continue;
                }
                frames = this._info.Size / FRAME_BYTES;
                if (frames * IOpusDecoder.CHANNELS > pcm.Length)
                {
                    this._codec.ReleaseOutputBuffer(index, false);
                    throw new OpusDecodeException($"{this._name} decoded {frames} frames, past the {IOpusDecoder.MAX_PACKET_FRAMES} of a packet");
                }
                using (ByteBuffer output = this._codec.GetOutputBuffer(index)!)
                    new ReadOnlySpan<short>((byte*)output.GetDirectBufferAddress() + this._info.Offset, frames * IOpusDecoder.CHANNELS).CopyTo(pcm);
                this._codec.ReleaseOutputBuffer(index, false);
                this._frames += frames;
                return frames;
            }
        }
        catch (Java.Lang.Exception error)
        {
            throw new OpusDecodeException($"{this._name}: {error.Message}", error);
        }
    }

    /// <summary>
    /// Returns the decoder to the start of a stream: the codec resets, which also leaves the error state, and starts
    /// again with its codec-specific data, since a flush before the first output loses them. A codec offered no packet
    /// since it started is already there.
    /// </summary>
    /// <exception cref="OpusDecodeException">The codec failed to restart</exception>
    public void Reset()
    {
        if (!this._queued)
            return;
        try
        {
            this._codec.Reset();
            this.Start();
        }
        catch (Java.Lang.Exception error)
        {
            throw new OpusDecodeException($"{this._name} failed to restart: {error.Message}", error);
        }
    }

    /// <summary>
    /// Releases the codec
    /// </summary>
    public void Dispose()
    {
        this._codec.Release();
        this._codec.Dispose();
        this._info.Dispose();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Configures the uninitialized codec for stereo Opus at 48 kHz with the codec-specific data of
    /// <see cref="OpusCodecData"/>, and starts it
    /// </summary>
    private void Start()
    {
        using MediaFormat format = MediaFormat.CreateAudioFormat(MediaFormat.MimetypeAudioOpus, OpusCodecData.RATE_HZ, IOpusDecoder.CHANNELS);

        format.SetByteBuffer("csd-0", ByteBuffer.Wrap(OpusCodecData.Header()));
        format.SetByteBuffer("csd-1", ByteBuffer.Wrap(OpusCodecData.Duration(0)));
        format.SetByteBuffer("csd-2", ByteBuffer.Wrap(OpusCodecData.Duration(0)));
        this._codec.Configure(format, null, null, MediaCodecConfigFlags.None);
        this._codec.Start();
        this._frames = 0;
        this._queued = false;
    }

    #endregion
}
