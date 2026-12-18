// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LuxDroid.Core;

/// <summary>
/// How the samples of a test file are coded
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<TestFileEncoding>))]
public enum TestFileEncoding
{
    /// <summary>
    /// Interleaved signed little-endian PCM
    /// </summary>
    [JsonStringEnumMemberName("pcm")]
    Pcm,

    /// <summary>
    /// DSD, one byte per channel interleaved, first bit in time most significant
    /// </summary>
    [JsonStringEnumMemberName("dsd")]
    Dsd,
}

/// <summary>
/// A raw PCM or DSD test file bundled with the app, as its entry in <see cref="INDEX_ASSET"/> describes it
/// </summary>
/// <param name="Id">The identity of the file</param>
/// <param name="Name">The name the app shows</param>
/// <param name="Asset">The asset path of the file</param>
/// <param name="Encoding">PCM or DSD</param>
/// <param name="SampleRate">Frames per second; for DSD, one-bit samples per second per channel</param>
/// <param name="BitsPerSample">Bits per PCM sample; 1 for DSD</param>
/// <param name="Channels">The channels</param>
/// <param name="Frames">PCM frames, or DSD bytes per channel</param>
/// <param name="Layout">PCM: <c>little</c>. DSD: <c>msbFirst</c></param>
public sealed record TestFile(
    string Id, string Name, string Asset, TestFileEncoding Encoding, uint SampleRate, uint BitsPerSample, uint Channels, ulong Frames, string Layout)
{
    #region Constants

    /// <summary>
    /// The asset that lists the test files
    /// </summary>
    public const string INDEX_ASSET = "testfiles/index.json";

    #endregion

    #region Public methods

    /// <summary>
    /// The test files of <paramref name="json"/>, the content of <see cref="INDEX_ASSET"/>, when every format is one the
    /// play test reads
    /// </summary>
    /// <param name="json">The content of the index</param>
    /// <returns>The test files</returns>
    /// <exception cref="FormatException">The index does not parse, or lists a format the play test does not read</exception>
    public static IReadOnlyList<TestFile> ParseIndex(ReadOnlySpan<byte> json)
    {
        IReadOnlyList<TestFile> files;
        bool known;

        try
        {
            files = JsonSerializer.Deserialize(json, TestFileContext.Default.TestFileIndex)?.Files
                    ?? throw new FormatException($"{INDEX_ASSET}: no index");
        }
        catch (JsonException error)
        {
            throw new FormatException($"{INDEX_ASSET}: {error.Message}", error);
        }
        foreach (TestFile file in files)
        {
            if (file.Encoding == TestFileEncoding.Pcm)
                known = file.Layout == "little" && (file.BitsPerSample == 16 || file.BitsPerSample == 24);
            else
                known = file.Layout == "msbFirst" && file.BitsPerSample == 1;
            if (!known || file.Channels == 0 || file.SampleRate == 0)
                throw new FormatException(
                    $"{INDEX_ASSET}: unsupported format of {file.Id}: {file.Encoding}, {file.BitsPerSample} bits, layout {file.Layout}");
        }
        return files;
    }

    /// <summary>
    /// Seconds of audio in <paramref name="frames"/> of the file: PCM frames, or DSD bytes per channel
    /// </summary>
    /// <param name="frames">The frames</param>
    /// <returns>The seconds</returns>
    public double Seconds(ulong frames)
    {
        if (this.Encoding == TestFileEncoding.Pcm)
            return frames / (double)this.SampleRate;
        return frames * 8.0 / this.SampleRate;
    }

    /// <summary>
    /// Short description of the format, for example <c>PCM 44.1 kHz 16-bit, 2 channels</c>
    /// </summary>
    /// <returns>The description</returns>
    public string Format()
    {
        string rate = (this.SampleRate / 1000.0).ToString(CultureInfo.InvariantCulture);

        if (this.Encoding == TestFileEncoding.Pcm)
            return $"PCM {rate} kHz {this.BitsPerSample}-bit, {this.Channels} channels";
        return $"DSD{this.SampleRate / 44_100} ({rate} kHz), {this.Channels} channels";
    }

    #endregion

    #region Internal methods

    /// <summary>
    /// Throws unless <paramref name="bytes"/>, the content of the asset, holds exactly the frames the index declares
    /// </summary>
    /// <param name="bytes">The content of the asset</param>
    /// <exception cref="FormatException">The asset holds another length</exception>
    internal void Check(ReadOnlySpan<byte> bytes)
    {
        ulong expected = this.Frames * (ulong)this.FrameBytes;

        if ((ulong)bytes.Length != expected)
            throw new FormatException($"{this.Asset}: {bytes.Length} bytes, the index declares {expected}");
    }

    #endregion

    #region Properties

    /// <summary>
    /// Seconds the whole file plays
    /// </summary>
    public double DurationSeconds => this.Seconds(this.Frames);

    /// <summary>
    /// Bytes of one frame (PCM) or of one byte per channel (DSD)
    /// </summary>
    internal int FrameBytes => this.Encoding == TestFileEncoding.Pcm ? (int)(this.BitsPerSample / 8 * this.Channels) : (int)this.Channels;

    #endregion
}

/// <summary>
/// The content of <see cref="TestFile.INDEX_ASSET"/>
/// </summary>
/// <param name="Files">The test files</param>
internal sealed record TestFileIndex(IReadOnlyList<TestFile> Files);

/// <summary>
/// The reader of the index of the test files
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(TestFileIndex))]
internal sealed partial class TestFileContext : JsonSerializerContext;
