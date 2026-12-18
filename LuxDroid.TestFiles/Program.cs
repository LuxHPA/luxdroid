// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

// Generates the raw test files of LuxDroid and their index.
//
// Every file lasts ten seconds: a 1 kHz tone for five seconds, then a logarithmic sweep from 20 Hz
// to 20 kHz for five seconds, both at -20 dBFS with 10 ms raised-cosine fades at the edges of each
// part. The output is deterministic, so the same files come out of every run.
//
// PCM files are interleaved stereo, signed little-endian, 16 bits or 24 bits packed in three bytes.
// The DSD file is DSD64 stereo, one byte per channel interleaved (left, right), most significant bit
// first in time.
//
// Usage: luxdroid-testfiles <output directory>. The directory receives the files and index.json,
// which LuxDroid reads to know each file's format.

using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LuxDroid.TestFiles;

/// <summary>
/// The generator of the test files
/// </summary>
internal static class Program
{
    #region Constants

    /// <summary>
    /// The frequency of the tone
    /// </summary>
    private const uint TONE_HZ = 1000;

    /// <summary>
    /// The frequency the sweep starts from
    /// </summary>
    private const double SWEEP_START_HZ = 20.0;

    /// <summary>
    /// The frequency the sweep ends at
    /// </summary>
    private const double SWEEP_END_HZ = 20_000.0;

    /// <summary>
    /// Seconds of the tone, and of the sweep
    /// </summary>
    private const uint PART_SECONDS = 5;

    /// <summary>
    /// Seconds of the fades at the edges of each part
    /// </summary>
    private const double FADE_SECONDS = 0.010;

    /// <summary>
    /// -20 dBFS
    /// </summary>
    private const double AMPLITUDE = 0.1;

    /// <summary>
    /// The channels of every file
    /// </summary>
    private const int CHANNELS = 2;

    /// <summary>
    /// DSD64: 64 times 44.1 kHz
    /// </summary>
    private const uint DSD64_RATE = 2_822_400;

    /// <summary>
    /// The identity of the DSD file
    /// </summary>
    private const string DSD_ID = "dsd64";

    #endregion

    #region Static fields

    /// <summary>
    /// The rates of the PCM files
    /// </summary>
    private static readonly uint[] s_pcmRates = new uint[] { 44_100, 48_000, 96_000, 192_000 };

    /// <summary>
    /// The bit depths of the PCM files
    /// </summary>
    private static readonly uint[] s_pcmBits = new uint[] { 16, 24 };

    #endregion

    #region Private methods

    /// <summary>
    /// Writes the test files and their index to the directory of the first argument
    /// </summary>
    /// <param name="args">The output directory</param>
    /// <returns>0 on success, 2 on a wrong usage</returns>
    private static int Main(string[] args)
    {
        string output;
        List<Entry> files;

        if (args.Length < 1)
        {
            Console.Error.WriteLine("usage: luxdroid-testfiles <output directory>");
            return 2;
        }
        output = args[0];
        Directory.CreateDirectory(output);

        files = new List<Entry>();
        foreach (uint rate in s_pcmRates)
        {
            foreach (uint bits in s_pcmBits)
                files.Add(WritePcm(output, rate, bits));
        }
        files.Add(WriteDsd(output));

        File.WriteAllBytes(Path.Combine(output, "index.json"), JsonSerializer.SerializeToUtf8Bytes(new Index(files), IndexContext.Default.Index));
        return 0;
    }

    /// <summary>
    /// Writes the PCM file of <paramref name="rate"/> and <paramref name="bits"/> to <paramref name="output"/>:
    /// interleaved stereo, the same sample on both channels, rounded to the bits with no dither
    /// </summary>
    /// <param name="output">The output directory</param>
    /// <param name="rate">Frames per second</param>
    /// <param name="bits">Bits per sample: 16, or 24 packed in three bytes</param>
    /// <returns>The entry of the file in the index</returns>
    private static Entry WritePcm(string output, uint rate, uint bits)
    {
        string id = $"pcm-{rate}-{bits}";
        double[] samples = Signal(rate);
        int bytes = (int)(bits / 8);
        double scale = 1u << (int)(bits - 1);
        byte[] pcm = new byte[samples.Length * bytes * CHANNELS];
        Span<byte> word = stackalloc byte[4];
        int at = 0;
        string khz;

        foreach (double sample in samples)
        {
            BinaryPrimitives.WriteInt32LittleEndian(word, (int)Math.Round(sample * scale, MidpointRounding.AwayFromZero));
            for (int channel = 0; channel < CHANNELS; channel++)
            {
                word.Slice(0, bytes).CopyTo(pcm.AsSpan(at));
                at += bytes;
            }
        }
        File.WriteAllBytes(Path.Combine(output, $"{id}.raw"), pcm);
        if (rate % 1000 == 0)
            khz = (rate / 1000).ToString(CultureInfo.InvariantCulture);
        else
            khz = (rate / 1000.0).ToString(CultureInfo.InvariantCulture);
        return new Entry(id, $"PCM {khz} kHz {bits}-bit", $"testfiles/{id}.raw", "pcm", rate, bits, CHANNELS, (ulong)samples.Length, "little");
    }

    /// <summary>
    /// Writes the DSD64 file to <paramref name="output"/>: the output of a second-order sigma-delta modulator, the same
    /// stream on both channels, packed eight bits per byte, most significant bit first
    /// </summary>
    /// <param name="output">The output directory</param>
    /// <returns>The entry of the file in the index</returns>
    private static Entry WriteDsd(string output)
    {
        double[] signal = Signal(DSD64_RATE);
        byte[] dsd = new byte[signal.Length / 8 * CHANNELS];
        double first = 0.0;
        double second = 0.0;
        double feedback = 0.0;
        int value;
        bool bit;

        for (int chunk = 0; chunk < signal.Length / 8; chunk++)
        {
            value = 0;
            for (int n = chunk * 8; n < chunk * 8 + 8; n++)
            {
                first += signal[n] - feedback;
                second += first - feedback;
                bit = second >= 0.0;
                feedback = bit ? 1.0 : -1.0;
                value = (value << 1) | (bit ? 1 : 0);
            }
            for (int channel = 0; channel < CHANNELS; channel++)
                dsd[chunk * CHANNELS + channel] = (byte)value;
        }
        File.WriteAllBytes(Path.Combine(output, $"{DSD_ID}.raw"), dsd);
        return new Entry(DSD_ID, "DSD64", $"testfiles/{DSD_ID}.raw", "dsd", DSD64_RATE, 1, CHANNELS, (ulong)dsd.Length / CHANNELS, "msbFirst");
    }

    /// <summary>
    /// The mono signal at <paramref name="rate"/>, in [-1, 1]: tone, then sweep
    /// </summary>
    /// <param name="rate">Samples per second</param>
    /// <returns>The samples</returns>
    private static double[] Signal(uint rate)
    {
        int part = (int)(rate * PART_SECONDS);
        double[] samples = new double[2 * part];
        double duration = PART_SECONDS;
        double ratio = Math.Log(SWEEP_END_HZ / SWEEP_START_HZ);
        double phase;
        double time;

        // The tone phase comes from an exact integer modulo, so the tone repeats exactly and compresses well in the APK
        for (int n = 0; n < part; n++)
        {
            phase = (double)(TONE_HZ * (ulong)n % rate) / rate;
            samples[n] = AMPLITUDE * Fade(n, part, rate) * Math.Sin(2.0 * Math.PI * phase);
        }
        for (int n = 0; n < part; n++)
        {
            time = (double)n / rate;
            phase = SWEEP_START_HZ * duration / ratio * (Math.Exp(time / duration * ratio) - 1.0);
            samples[part + n] = AMPLITUDE * Fade(n, part, rate) * Math.Sin(2.0 * Math.PI * (phase - Math.Truncate(phase)));
        }
        return samples;
    }

    /// <summary>
    /// Raised-cosine gain at the edges of a part of <paramref name="length"/> samples
    /// </summary>
    /// <param name="n">The sample in the part</param>
    /// <param name="length">The samples of the part</param>
    /// <param name="rate">Samples per second</param>
    /// <returns>The gain</returns>
    private static double Fade(int n, int length, uint rate)
    {
        int fade = (int)(FADE_SECONDS * rate);
        int edge = Math.Min(n, length - 1 - n);

        return edge >= fade ? 1.0 : 0.5 - 0.5 * Math.Cos(Math.PI * edge / fade);
    }

    #endregion
}

/// <summary>
/// The index of the test files
/// </summary>
/// <param name="Files">Every file, PCM first</param>
internal sealed record Index(IReadOnlyList<Entry> Files);

/// <summary>
/// A test file and its format
/// </summary>
/// <param name="Id">The identity of the file</param>
/// <param name="Name">The name the app shows</param>
/// <param name="Asset">The asset path of the file</param>
/// <param name="Encoding"><c>pcm</c> or <c>dsd</c></param>
/// <param name="SampleRate">Frames per second; for DSD, one-bit samples per second per channel</param>
/// <param name="BitsPerSample">Bits per PCM sample; 1 for DSD</param>
/// <param name="Channels">The channels</param>
/// <param name="Frames">PCM frames, or DSD bytes per channel</param>
/// <param name="Layout">PCM: <c>little</c> (signed little-endian, 24 bits packed in three bytes). DSD: <c>msbFirst</c>
/// (one byte per channel interleaved, first bit in time in the most significant bit)</param>
internal sealed record Entry(
    string Id, string Name, string Asset, string Encoding, uint SampleRate, uint BitsPerSample, uint Channels, ulong Frames, string Layout);

/// <summary>
/// The serializer of the index: camelCase names, indented by two spaces, one line feed per line
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true, NewLine = "\n")]
[JsonSerializable(typeof(Index))]
internal sealed partial class IndexContext : JsonSerializerContext;
