// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using LuxHPA.Output;

namespace LuxDroid.Tests;

/// <summary>
/// The format of the ring of an output for a test file, above all of a USB output, and the reading of the file into it
/// </summary>
public class UsbFileTests
{
    #region Public methods

    /// <summary>
    /// A PCM file takes the exact bit depth of the DAC, then the narrowest wider one
    /// </summary>
    [Fact]
    public void PcmTakesTheExactDepthThenTheNarrowestWiderOne()
    {
        Support[] both = [Stream(PcmFormat.S24PackedLe, 44_100), Stream(PcmFormat.S16Le, 44_100)];
        Support[] wide = [Stream(PcmFormat.S32Le, 44_100), Stream(PcmFormat.S24PackedLe, 44_100)];
        Support[] narrow = [Stream(PcmFormat.S16Le, 44_100)];

        Assert.Equal(new RingFormat(SampleKind.Pcm, (uint)PcmFormat.S16Le, 44_100), RingFormat.Usb(both, PcmFile(44_100, 16)));
        Assert.Equal(new RingFormat(SampleKind.Pcm, (uint)PcmFormat.S24PackedLe, 44_100), RingFormat.Usb(wide, PcmFile(44_100, 16)));
        Assert.Throws<PlayTestException>(() => RingFormat.Usb(narrow, PcmFile(44_100, 24)));
        Assert.Throws<PlayTestException>(() => RingFormat.Usb(both, PcmFile(48_000, 16)));
    }

    /// <summary>
    /// A DSD file takes the native DSD word of the DAC, at the rate of the word
    /// </summary>
    [Fact]
    public void DsdTakesTheNativeWordAtItsRate()
    {
        Assert.Equal(new RingFormat(SampleKind.Dsd, (uint)DsdFormat.U8, 352_800), RingFormat.Usb([Native(DsdWord.U8, 2_822_400)], DsdFile()));
        Assert.Equal(new RingFormat(SampleKind.Dsd, (uint)DsdFormat.U16Le, 176_400), RingFormat.Usb([Native(DsdWord.U16Le, 2_822_400)], DsdFile()));
        Assert.Equal(new RingFormat(SampleKind.Dsd, (uint)DsdFormat.U16Be, 176_400), RingFormat.Usb([Native(DsdWord.U16Be, 2_822_400)], DsdFile()));
        Assert.Equal(new RingFormat(SampleKind.Dsd, (uint)DsdFormat.U32Le, 88_200), RingFormat.Usb([Native(DsdWord.U32Le, 2_822_400)], DsdFile()));
        Assert.Equal(new RingFormat(SampleKind.Dsd, (uint)DsdFormat.U32Be, 88_200), RingFormat.Usb([Native(DsdWord.U32Be, 2_822_400)], DsdFile()));
    }

    /// <summary>
    /// A DSD file takes native DSD over DoP, and DoP in the PCM container the DAC reports
    /// </summary>
    [Fact]
    public void DsdTakesNativeDsdOverDop()
    {
        Support packed = Dop(PcmFormat.S24PackedLe, 2_822_400);
        Support wide = Dop(PcmFormat.S32Le, 2_822_400);

        Assert.Equal(new RingFormat(SampleKind.Dsd, (uint)DsdFormat.U32Le, 88_200), RingFormat.Usb([packed, Native(DsdWord.U32Le, 2_822_400)], DsdFile()));
        Assert.Equal(new RingFormat(SampleKind.Dsd, (uint)DsdFormat.DopPacked24Le, 176_400), RingFormat.Usb([packed, Native(DsdWord.U32Le, 5_644_800)], DsdFile()));
        Assert.Equal(new RingFormat(SampleKind.Dsd, (uint)DsdFormat.DopS32LeftLe, 176_400), RingFormat.Usb([wide], DsdFile()));
    }

    /// <summary>
    /// A file the DAC does not play fails with what the DAC plays: PCM by bits, then DoP, then native DSD, each by rate
    /// and each once
    /// </summary>
    [Fact]
    public void AFileTheDacDoesNotPlayListsWhatItPlays()
    {
        Support[] supports =
        [
            Native(DsdWord.U32Le, 6_144_000, 5_644_800),
            Dop(PcmFormat.S24PackedLe, 3_072_000, 2_822_400, 1_000_000),
            Stream(PcmFormat.S32Le, 96_000, 48_000),
            Stream(PcmFormat.S16Le, 48_000),
            Stream(PcmFormat.S24PackedLe, 48_000),
            Stream(PcmFormat.S16Le, 48_000),
        ];

        PlayTestException refused = Assert.Throws<PlayTestException>(() => RingFormat.Usb(supports, PcmFile(44_100, 16)));
        Assert.Equal(
            "the DAC does not play PCM 44.1 kHz 16-bit, 2 channels on 2 channels; it plays PCM 48000 Hz 16 bit, PCM 48000 Hz 24 bit, "
            + "PCM 48000 Hz 32 bit, PCM 96000 Hz 32 bit, DoP DSD? (1000000 Hz), DoP DSD64 (2822400 Hz), DoP DSD64x48k (3072000 Hz), "
            + "native DSD128 (5644800 Hz), native DSD128x48k (6144000 Hz)",
            refused.Message);
        Assert.Equal(
            "the DAC does not play DSD64 (2822.4 kHz), 2 channels on 2 channels; it plays nothing this driver drives",
            Assert.Throws<PlayTestException>(() => RingFormat.Usb([], DsdFile())).Message);
    }

    /// <summary>
    /// A USB driver opens the one format of its DAC; the other drivers, the PCM carriers of the file they take
    /// </summary>
    [Fact]
    public void TheCandidatesAreTheFormatOfTheDacOrTheCarriersTheDriverTakes()
    {
        Support[] supports = [Stream(PcmFormat.F32Le, 48_000), Stream(PcmFormat.S16Le, 48_000), Stream(PcmFormat.S32Le, 48_000)];

        Assert.Equal(
            [new RingFormat(SampleKind.Pcm, (uint)PcmFormat.S16Le, 44_100)],
            RingFormat.Candidates(Driver(Backend.AndroidUsb), PcmFile(44_100, 16), [Stream(PcmFormat.S16Le, 44_100)]));
        Assert.Equal(
            [
                new RingFormat(SampleKind.Pcm, (uint)PcmFormat.S16Le, 44_100),
                new RingFormat(SampleKind.Pcm, (uint)PcmFormat.S32Le, 44_100),
                new RingFormat(SampleKind.Pcm, (uint)PcmFormat.F32Le, 44_100),
            ],
            RingFormat.Candidates(Driver(Backend.AndroidAAudioExclusive), PcmFile(44_100, 16), supports));
        Assert.Equal(
            [new RingFormat(SampleKind.Pcm, (uint)PcmFormat.S24PackedLe, 96_000)],
            RingFormat.Candidates(Driver(Backend.AndroidBuiltInDac), PcmFile(96_000, 24), [Stream(PcmFormat.S24PackedLe, 96_000)]));
        Assert.Empty(RingFormat.Candidates(Driver(Backend.AndroidAudioTrack), PcmFile(44_100, 24), [Stream(PcmFormat.S16Le, 48_000)]));
        Assert.Empty(RingFormat.Candidates(Driver(Backend.AndroidBuiltInDac), PcmFile(44_100, 24), []));
    }

    /// <summary>
    /// The built-in DAC plays a DSD file in the one DSD it reports: native DSD on the players that take it, DoP in the
    /// PCM of its track on the LG phones that carry it, none elsewhere
    /// </summary>
    [Fact]
    public void TheBuiltInDacPlaysDsdAsItReportsIt()
    {
        Support[] native = [Stream(PcmFormat.S32Le, 44_100), Native(DsdWord.U8, 2_822_400)];
        Support[] dop = [Stream(PcmFormat.S24PackedLe, 176_400), Dop(PcmFormat.S24PackedLe, 2_822_400)];

        Assert.Equal(
            [new RingFormat(SampleKind.Dsd, (uint)DsdFormat.U8, 352_800)],
            RingFormat.Candidates(Driver(Backend.AndroidBuiltInDac), DsdFile(), native));
        Assert.Equal(
            [new RingFormat(SampleKind.Dsd, (uint)DsdFormat.DopPacked24Le, 176_400)],
            RingFormat.Candidates(Driver(Backend.AndroidBuiltInDac), DsdFile(), dop));
        Assert.Throws<PlayTestException>(
            () => RingFormat.Candidates(Driver(Backend.AndroidBuiltInDac), DsdFile(), [Stream(PcmFormat.S24PackedLe, 176_400)]));
    }

    /// <summary>
    /// The built-in DAC that opens in a format which does not carry the file refuses it
    /// </summary>
    [Fact]
    public void TheBuiltInDacRefusesAFileItsFormatDoesNotCarry()
    {
        PlayTestException refused = Assert.Throws<PlayTestException>(
            () => RingFormat.Candidates(Driver(Backend.AndroidBuiltInDac), PcmFile(44_100, 24), [Stream(PcmFormat.S16Le, 44_100)]));

        Assert.Equal("AndroidBuiltInDac opens as 16-bit integer, which does not carry PCM 44.1 kHz 24-bit, 2 channels", refused.Message);
    }

    /// <summary>
    /// Widened PCM keeps every sample, in the low bytes of the wider format left free
    /// </summary>
    [Fact]
    public void WidenedPcmKeepsTheSamples()
    {
        FileSource source = new FileSource([0x34, 0x12, 0xcd, 0xab], false, new PcmPacking(16, PcmFormat.S24PackedLe, 2));
        byte[] output = new byte[12];

        Array.Fill(output, (byte)0xff);
        Assert.Equal(new Fill(6, true), source.Fill(output));
        Assert.Equal([0x00, 0x34, 0x12, 0x00, 0xcd, 0xab], output.AsSpan(0, 6).ToArray());
    }

    /// <summary>
    /// A repeated file starts again from the beginning
    /// </summary>
    [Fact]
    public void ARepeatedFileStartsAgain()
    {
        FileSource source = new FileSource([1, 2, 3, 4], true, new PcmPacking(16, PcmFormat.S16Le, 2));
        byte[] output = new byte[12];

        Assert.Equal(new Fill(12, false), source.Fill(output));
        Assert.Equal([1, 2, 3, 4, 1, 2, 3, 4, 1, 2, 3, 4], output);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// A stereo PCM test file of <paramref name="rate"/> and <paramref name="bits"/>
    /// </summary>
    /// <param name="rate">The sample rate</param>
    /// <param name="bits">The bits of a sample</param>
    /// <returns>The test file</returns>
    private static TestFile PcmFile(uint rate, uint bits)
    {
        return new TestFile("test", "test", "test.raw", TestFileEncoding.Pcm, rate, bits, 2, 4, "little");
    }

    /// <summary>
    /// A driver of <paramref name="backend"/>
    /// </summary>
    /// <param name="backend">The backend</param>
    /// <returns>The driver</returns>
    private static AndroidDriverInfo Driver(Backend backend)
    {
        return new AndroidDriverInfo(backend.ToString(), backend, null, false, []);
    }

    /// <summary>
    /// A stereo DSD64 test file
    /// </summary>
    /// <returns>The test file</returns>
    private static TestFile DsdFile()
    {
        return new TestFile("dsd", "dsd", "dsd.raw", TestFileEncoding.Dsd, 2_822_400, 1, 2, 4, "msbFirst");
    }

    /// <summary>
    /// A native DSD stream of the output in <paramref name="word"/> at <paramref name="rates"/>
    /// </summary>
    /// <param name="word">The DSD word</param>
    /// <param name="rates">The DSD bit rates per channel</param>
    /// <returns>The stream the output supports</returns>
    private static Support Native(DsdWord word, params uint[] rates)
    {
        return new Support(SupportKind.NativeDsd, (uint)word, Access.Any, rates, 0, 0);
    }

    /// <summary>
    /// A DoP stream of the output in the PCM container <paramref name="container"/> at <paramref name="rates"/>
    /// </summary>
    /// <param name="container">The PCM format that carries DoP</param>
    /// <param name="rates">The DSD bit rates per channel</param>
    /// <returns>The stream the output supports</returns>
    private static Support Dop(PcmFormat container, params uint[] rates)
    {
        return new Support(SupportKind.Dop, (uint)container, Access.Any, rates, 0, 0);
    }

    /// <summary>
    /// A PCM stream of the output in <paramref name="format"/> at <paramref name="rates"/>
    /// </summary>
    /// <param name="format">The format of the samples</param>
    /// <param name="rates">The sample rates</param>
    /// <returns>The stream the output supports</returns>
    private static Support Stream(PcmFormat format, params uint[] rates)
    {
        return new Support(SupportKind.Pcm, (uint)format, Access.Any, rates, 0, 0);
    }

    #endregion
}
