// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Output;

namespace LuxDroid.Core;

/// <summary>
/// What the ring of an output holds for a test file: PCM in its storage format, or DSD as native words or DoP, at the
/// rate the output opens at
/// </summary>
/// <param name="Kind">PCM or DSD</param>
/// <param name="Format">The <see cref="PcmFormat"/> or the <see cref="DsdFormat"/> of the ring</param>
/// <param name="Rate">Frames of the ring per second</param>
internal sealed record RingFormat(SampleKind Kind, uint Format, uint Rate)
{
    #region Static fields

    /// <summary>
    /// The base rates the multiples of DSD are counted from
    /// </summary>
    private static readonly uint[] s_dsdBases = new uint[] { 44_100, 48_000 };

    #endregion

    #region Public methods

    /// <summary>
    /// A packing of <paramref name="file"/> into the ring
    /// </summary>
    /// <param name="file">The test file</param>
    /// <returns>The packing</returns>
    public Packing Packing(TestFile file)
    {
        if (this.Kind == SampleKind.Pcm)
            return new PcmPacking((int)file.BitsPerSample, (PcmFormat)this.Format, (int)file.Channels);
        return new DsdPacking((DsdFormat)this.Format, (int)file.Channels);
    }

    /// <summary>
    /// The formats to open <paramref name="driver"/> with for <paramref name="file"/>, among the
    /// <paramref name="supports"/> the output reports, in order of preference: the one format of a USB DAC, and of the
    /// built-in DAC for a DSD file; otherwise the PCM carriers of the file the driver takes
    /// </summary>
    /// <param name="driver">The driver of the output</param>
    /// <param name="file">The test file</param>
    /// <param name="supports">What the output reports it plays</param>
    /// <returns>The formats, in order of preference</returns>
    /// <exception cref="PlayTestException">The USB DAC or the built-in DAC plays the file in none of them, or the
    /// built-in DAC opens in a format that does not carry it</exception>
    public static List<RingFormat> Candidates(AndroidDriverInfo driver, TestFile file, IReadOnlyList<Support> supports)
    {
        List<RingFormat> candidates = new List<RingFormat>();
        List<PcmFormat> taken;

        if (driver.Backend == Backend.AndroidUsb || (driver.Backend == Backend.AndroidBuiltInDac && file.Encoding == TestFileEncoding.Dsd))
        {
            candidates.Add(Usb(supports, file));
            return candidates;
        }
        taken = new List<PcmFormat>();
        foreach (Support support in supports)
        {
            if (support.Kind == SupportKind.Pcm)
                taken.Add((PcmFormat)support.Format);
        }
        foreach (PcmFormat carrier in SampleFormats.Carriers((int)file.BitsPerSample, taken.Contains))
            candidates.Add(new RingFormat(SampleKind.Pcm, (uint)carrier, file.SampleRate));
        if (driver.Backend == Backend.AndroidBuiltInDac && candidates.Count == 0 && taken.Count > 0)
            throw new PlayTestException($"{driver.Id} opens as {taken[0].Name()}, which does not carry {file.Format()}");
        return candidates;
    }

    /// <summary>
    /// The format to ask a USB DAC, or the built-in DAC for DSD, among the <paramref name="supports"/> it reports: PCM
    /// at the file rate in the file bit depth, or in the narrowest wider one, which carries the samples unchanged; DSD
    /// as native DSD, or else as DoP
    /// </summary>
    /// <param name="supports">What the DAC reports it plays</param>
    /// <param name="file">The test file</param>
    /// <returns>The format of the ring</returns>
    /// <exception cref="PlayTestException">The DAC plays the file in none of them</exception>
    public static RingFormat Usb(IReadOnlyList<Support> supports, TestFile file)
    {
        RingFormat? chosen;

        if (file.Encoding == TestFileEncoding.Pcm)
            chosen = UsbPcm(supports, file);
        else
            chosen = Dsd(supports, file);
        if (chosen is null)
            throw new PlayTestException($"the DAC does not play {file.Format()} on {file.Channels} channels; it plays {Playable(supports)}");
        return chosen;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The PCM format of a USB DAC for a PCM <paramref name="file"/>: the first of the narrowest formats at the file
    /// rate that carry its bits
    /// </summary>
    /// <param name="supports">What the DAC reports it plays</param>
    /// <param name="file">The PCM test file</param>
    /// <returns>The format of the ring, or null when the DAC plays the file in none</returns>
    private static RingFormat? UsbPcm(IReadOnlyList<Support> supports, TestFile file)
    {
        Support? chosen = null;
        int chosenBits = 0;
        int bits;

        foreach (Support support in supports)
        {
            if (support.Kind != SupportKind.Pcm || !support.Rates.Contains(file.SampleRate))
                continue;
            bits = ((PcmFormat)support.Format).Bits();
            if (bits >= file.BitsPerSample && (chosen is null || bits < chosenBits))
            {
                chosen = support;
                chosenBits = bits;
            }
        }
        return chosen is null ? null : new RingFormat(SampleKind.Pcm, chosen.Format, file.SampleRate);
    }

    /// <summary>
    /// The DSD format of a DAC for a DSD <paramref name="file"/>: the first native DSD word at the file rate,
    /// otherwise the first DoP container at it
    /// </summary>
    /// <param name="supports">What the DAC reports it plays</param>
    /// <param name="file">The DSD test file</param>
    /// <returns>The format of the ring, or null when the DAC plays the file in none</returns>
    private static RingFormat? Dsd(IReadOnlyList<Support> supports, TestFile file)
    {
        foreach (Support support in supports)
        {
            if (support.Kind != SupportKind.NativeDsd || !support.Rates.Contains(file.SampleRate))
                continue;
            return (DsdWord)support.Format switch
            {
                DsdWord.U8 => new RingFormat(SampleKind.Dsd, (uint)DsdFormat.U8, file.SampleRate / 8),
                DsdWord.U16Le => new RingFormat(SampleKind.Dsd, (uint)DsdFormat.U16Le, file.SampleRate / 16),
                DsdWord.U16Be => new RingFormat(SampleKind.Dsd, (uint)DsdFormat.U16Be, file.SampleRate / 16),
                DsdWord.U32Le => new RingFormat(SampleKind.Dsd, (uint)DsdFormat.U32Le, file.SampleRate / 32),
                _ => new RingFormat(SampleKind.Dsd, (uint)DsdFormat.U32Be, file.SampleRate / 32),
            };
        }
        foreach (Support support in supports)
        {
            if (support.Kind != SupportKind.Dop || !support.Rates.Contains(file.SampleRate))
                continue;
            if ((PcmFormat)support.Format == PcmFormat.S24PackedLe)
                return new RingFormat(SampleKind.Dsd, (uint)DsdFormat.DopPacked24Le, file.SampleRate / 16);
            return new RingFormat(SampleKind.Dsd, (uint)DsdFormat.DopS32LeftLe, file.SampleRate / 16);
        }
        return null;
    }

    /// <summary>
    /// What a USB DAC plays, as its driver names the formats, each once: PCM by bits, then DoP, then native DSD, each
    /// by rate
    /// </summary>
    /// <param name="supports">What the DAC reports it plays</param>
    /// <returns>The formats, comma-separated, or <c>nothing this driver drives</c></returns>
    private static string Playable(IReadOnlyList<Support> supports)
    {
        List<PlayableFormat> formats = new List<PlayableFormat>();
        List<string> texts;
        PlayableFormat format;
        int bits;

        foreach (Support support in supports)
        {
            foreach (uint rate in support.Rates)
            {
                switch (support.Kind)
                {
                    case SupportKind.Pcm:
                        bits = ((PcmFormat)support.Format).Bits();
                        format = new PlayableFormat(0, bits, rate, $"PCM {rate} Hz {bits} bit");
                        break;
                    case SupportKind.Dop:
                        format = new PlayableFormat(1, 0, rate, $"DoP DSD{DsdLabel(rate)} ({rate} Hz)");
                        break;
                    default:
                        format = new PlayableFormat(2, 0, rate, $"native DSD{DsdLabel(rate)} ({rate} Hz)");
                        break;
                }
                if (!formats.Contains(format))
                    formats.Add(format);
            }
        }
        // The text follows from the order, the bits and the rate, so the sort ties no two formats
        formats.Sort(PlayableFormat.Compare);
        if (formats.Count == 0)
            return "nothing this driver drives";
        texts = new List<string>(formats.Count);
        foreach (PlayableFormat listed in formats)
            texts.Add(listed.Text);
        return string.Join(", ", texts);
    }

    /// <summary>
    /// The DSD multiple of <paramref name="rate"/> as the driver names it: <c>64</c> for 64 times 44.1 kHz,
    /// <c>64x48k</c> for 64 times 48 kHz
    /// </summary>
    /// <param name="rate">The DSD bit rate per channel</param>
    /// <returns>The multiple, or <c>?</c> when it is none</returns>
    private static string DsdLabel(uint rate)
    {
        uint multiple;

        foreach (uint bottom in s_dsdBases)
        {
            multiple = rate / bottom;
            if (rate % bottom == 0 && multiple >= 64 && uint.IsPow2(multiple))
                return rate % 48_000 == 0 && rate % 44_100 != 0 ? $"{multiple}x48k" : $"{multiple}";
        }
        return "?";
    }

    #endregion

    #region Properties

    /// <summary>
    /// The format in the messages
    /// </summary>
    public string Name => this.Kind == SampleKind.Pcm ? ((PcmFormat)this.Format).Name() : ((DsdFormat)this.Format).ToString();

    #endregion

    #region Nested types

    /// <summary>
    /// A format a USB DAC plays, as the refusal of a file lists it
    /// </summary>
    /// <param name="Order">The group of the format: 0 for PCM, 1 for DoP, 2 for native DSD</param>
    /// <param name="Bits">The bits of a PCM format; 0 for DSD</param>
    /// <param name="Rate">The rate</param>
    /// <param name="Text">The format as the driver names it</param>
    private readonly record struct PlayableFormat(int Order, int Bits, uint Rate, string Text)
    {
        /// <summary>
        /// Orders two formats by group, then bits, then rate
        /// </summary>
        /// <param name="left">The first format</param>
        /// <param name="right">The second format</param>
        /// <returns>Negative, zero or positive as <paramref name="left"/> comes before, with or after
        /// <paramref name="right"/></returns>
        public static int Compare(PlayableFormat left, PlayableFormat right)
        {
            if (left.Order != right.Order)
                return left.Order.CompareTo(right.Order);
            if (left.Bits != right.Bits)
                return left.Bits.CompareTo(right.Bits);
            return left.Rate.CompareTo(right.Rate);
        }
    }

    #endregion
}

/// <summary>
/// A play test that does not start: the output does not play the file, or the file is not what its index declares
/// </summary>
internal sealed class PlayTestException : Exception
{
    #region Constructor

    /// <summary>
    /// A play test that does not start for <paramref name="message"/>
    /// </summary>
    /// <param name="message">Why, for the user</param>
    public PlayTestException(string message)
        : base(message)
    {
    }

    #endregion
}
