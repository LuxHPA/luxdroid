// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Media;
using Microsoft.Extensions.Logging;

namespace LuxDroid.Platform;

/// <summary>
/// A track of silence on the speaker of the phone, from its creation to <see cref="Stop"/>: each sample is one step
/// above zero, below any level a speaker renders, so that Android sees a playback that is never empty
/// </summary>
internal sealed class SilentTrack
{
    #region Constants

    /// <summary>
    /// The sample rate of the track
    /// </summary>
    private const int RATE = 48_000;

    #endregion

    #region Class fields

    /// <summary>
    /// The track plays until <see cref="Stop"/>
    /// </summary>
    private volatile bool _playing = true;

    #endregion

    #region Constructor

    /// <summary>
    /// Starts the track on a thread of its own
    /// </summary>
    /// <param name="audio">The audio manager</param>
    /// <param name="logger">The log</param>
    public SilentTrack(AudioManager audio, ILogger logger)
    {
        AudioDeviceInfo? speaker = audio.GetDevices(GetDevicesTargets.Outputs)?.FirstOrDefault(device => device.Type == AudioDeviceType.BuiltinSpeaker);

        new Thread(() => this.Play(speaker, logger)) { IsBackground = true, Name = "luxdroid-silence" }.Start();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Stops the track at the end of the write under way
    /// </summary>
    public void Stop()
    {
        this._playing = false;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The body of the thread of the track: builds the track, plays it until <see cref="Stop"/> and releases it; a
    /// track that does not build goes to the log
    /// </summary>
    /// <param name="speaker">The speaker of the phone; null for the default output</param>
    /// <param name="logger">The log</param>
    private void Play(AudioDeviceInfo? speaker, ILogger logger)
    {
        int bytes = AudioTrack.GetMinBufferSize(RATE, ChannelOut.Stereo, Encoding.Pcm16bit);
        AudioTrack track;
        Java.Nio.ByteBuffer samples;
        Java.Nio.ShortBuffer shorts;

        try
        {
            if (bytes <= 0)
                throw new InvalidOperationException($"no buffer size, {bytes}");
            track = new AudioTrack.Builder()
                .SetAudioAttributes(OutputCallbacks.Media)!
                .SetAudioFormat(new AudioFormat.Builder().SetEncoding(Encoding.Pcm16bit)!.SetSampleRate(RATE)!.SetChannelMask(ChannelOut.Stereo)!.Build()!)!
                .SetBufferSizeInBytes(bytes)!
                .SetTransferMode(AudioTrackMode.Stream)!
                .Build()!;
        }
        catch (Exception error)
        {
            if (error is not InvalidOperationException && error is not Java.Lang.RuntimeException)
                throw;
            logger.LogWarning("no silent track: {Error}", error.Message);
            return;
        }
        if (speaker is not null)
            track.SetPreferredDevice(speaker);
        // A direct buffer filled once: every write hands the same Java memory to the track, with no copy
        samples = Java.Nio.ByteBuffer.AllocateDirect(bytes)!;
        samples.Order(Java.Nio.ByteOrder.NativeOrder()!);
        shorts = samples.AsShortBuffer()!;
        while (shorts.HasRemaining)
            shorts.Put(1);
        track.Play();
        logger.LogInformation("silent track on {Device}", speaker?.ProductName?.ToString() ?? "the default output");
        while (this._playing)
        {
            samples.Rewind();
            if (track.Write(samples, bytes, WriteMode.Blocking) <= 0)
                break;
        }
        track.Stop();
        track.Release();
        logger.LogInformation("silent track stopped");
    }

    #endregion
}
