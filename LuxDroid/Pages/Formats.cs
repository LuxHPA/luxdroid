// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxHPA.Api;
using System.Globalization;
using System.Text.RegularExpressions;

namespace LuxDroid.Pages;

/// <summary>
/// The labels of numbers, rates and times, in the language of the phone, as LuxDSP words them
/// </summary>
public sealed partial class Formats
{
    #region Static fields

    /// <summary>
    /// The names of the DSD rates, by bit rate per channel
    /// </summary>
    private static readonly Dictionary<uint, string> s_dsdNames = new Dictionary<uint, string>
    {
        [2_822_400] = "DSD64",
        [5_644_800] = "DSD128",
        [11_289_600] = "DSD256",
        [22_579_200] = "DSD512",
        [45_158_400] = "DSD1024",
    };

    /// <summary>
    /// The units of <see cref="Compact"/>, from the smallest, with the key of their text
    /// </summary>
    private static readonly CompactUnit[] s_compactUnits = new CompactUnit[]
    {
        new CompactUnit(1e3m, "formats.compact.thousands"),
        new CompactUnit(1e6m, "formats.compact.millions"),
        new CompactUnit(1e9m, "formats.compact.billions"),
        new CompactUnit(1e12m, "formats.compact.trillions"),
    };

    /// <summary>
    /// The digits a number needs past the first group before its thousands are grouped, by language: Italian
    /// groups them from five digits
    /// </summary>
    private static readonly Dictionary<string, int> s_minimumGroupingDigits = new Dictionary<string, int> { ["it"] = 2 };

    #endregion

    #region Class fields

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the labels
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    public Formats(IStringLocalizer<AppTexts> texts)
    {
        this._texts = texts;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// The name of a DSD rate, such as DSD64; null for another rate
    /// </summary>
    /// <param name="hz">The bit rate per channel</param>
    /// <returns>The name</returns>
    public static string? DsdName(uint hz)
    {
        return s_dsdNames.GetValueOrDefault(hz);
    }

    /// <summary>
    /// A track time as m:ss, or h:mm:ss from one hour
    /// </summary>
    /// <param name="seconds">The time</param>
    /// <returns>The label</returns>
    public static string TrackTime(double seconds)
    {
        TimeSpan time = TimeSpan.FromSeconds(Math.Floor(Math.Max(0, seconds)));
        return time.ToString(time.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The label of a quality of the resampler
    /// </summary>
    /// <param name="quality">The quality, as LuxDSP names it</param>
    /// <returns>The label; the name for a quality without a text</returns>
    public string ResamplerQuality(string quality)
    {
        return this.KnownOr("formats.resamplerQuality." + quality, quality);
    }

    /// <summary>
    /// The label of a phase of the resampler
    /// </summary>
    /// <param name="phase">The phase, as LuxDSP names it</param>
    /// <returns>The label; the name for a phase without a text</returns>
    public string ResamplerPhase(string phase)
    {
        return this.KnownOr("formats.resamplerPhase." + phase, phase);
    }

    /// <summary>
    /// The label of the verification of the output library, in the language of the phone: the certainty, then
    /// the gaps of the stream as the library counts them, as «bit-exact path, 3 underruns»
    /// </summary>
    /// <param name="label">The label of the library</param>
    /// <returns>The label</returns>
    public string Verification(string label)
    {
        string[] parts = label.Split(", ");

        parts[0] = this.KnownOr("verification." + parts[0], parts[0]);
        for (int index = 1; index < parts.Length; index++)
        {
            Match gap = GapCount().Match(parts[index]);
            if (gap.Success)
                parts[index] = this.KnownOr("verification.gap." + gap.Groups[2].Value, parts[index], this.Number(ulong.Parse(gap.Groups[1].Value, CultureInfo.InvariantCulture)));
        }
        return string.Join(", ", parts);
    }

    /// <summary>
    /// A number with at most <paramref name="digits"/> decimals, grouped as the language groups
    /// </summary>
    /// <param name="value">The number</param>
    /// <param name="digits">The most decimals</param>
    /// <returns>The label</returns>
    public string Number(double value, int digits = 0)
    {
        return Grouped(value, digits, 1);
    }

    /// <summary>
    /// A rate in kHz, or the name of a DSD rate
    /// </summary>
    /// <param name="hz">The rate</param>
    /// <returns>The label</returns>
    public string Rate(uint hz)
    {
        return DsdName(hz) ?? this._texts["formats.kilohertz", Grouped(hz / 1000.0, 3, 1)];
    }

    /// <summary>
    /// The output backend of a LuxDSP player: the provider of an external one, or the name of a native one
    /// </summary>
    /// <param name="backend">The backend</param>
    /// <returns>The label</returns>
    public string Backend(OutputBackend backend)
    {
        return backend.Kind == OutputBackendKind.External
            ? this._texts["formats.externalBackend", backend.Provider ?? string.Empty]
            : backend.Kind.ToString().ToLowerInvariant();
    }

    /// <summary>
    /// The format of a source as the player indicator shows it: the container, then the bits and the rate in kHz, as
    /// «FLAC 24/96», only the rate without the bits, as «FLAC 96», or the container and the DSD rate, as «DSF · DSD64»;
    /// without a container, only the rest
    /// </summary>
    /// <param name="container">The container, as FLAC; empty when unknown</param>
    /// <param name="rateHz">The sample rate, or the bit rate per channel of DSD</param>
    /// <param name="bits">The bits of a PCM sample; 0 when unknown</param>
    /// <param name="dsd">Whether the source is DSD</param>
    /// <returns>The label</returns>
    public string Source(string container, uint rateHz, int bits, bool dsd)
    {
        string quality;

        if (dsd)
            return string.Join(" · ", new string[] { container, DsdName(rateHz) ?? this.Rate(rateHz) }.Where(part => !string.IsNullOrEmpty(part)));
        quality = this.Number(rateHz / 1000.0, 1);
        if (bits > 0)
            quality = $"{bits}/{quality}";
        return string.Join(" ", new string[] { container, quality }.Where(part => !string.IsNullOrEmpty(part)));
    }

    /// <summary>
    /// The format of an album as the player indicator writes it, as «FLAC 24/96» or «DSF · DSD64», DSD by its rate,
    /// or without the codec, as «24/96» or «DSD64», where the room is short; mixed formats for an album whose tracks
    /// differ
    /// </summary>
    /// <param name="codec">The codec of the tracks; null when unknown</param>
    /// <param name="rateHz">The sample rate; null when unknown</param>
    /// <param name="bits">The bits per sample; null when unknown</param>
    /// <param name="mixed">The tracks have different formats</param>
    /// <param name="withCodec">The codec comes before the rate</param>
    /// <returns>The format; empty when the music server tells none</returns>
    public string Album(string? codec, int? rateHz, int? bits, bool mixed, bool withCodec = true)
    {
        string container = withCodec ? codec ?? string.Empty : string.Empty;

        if (mixed)
            return this._texts["music.info.mixedFormats"];
        if (rateHz is int rate)
            return this.Source(container, (uint)rate, bits ?? 0, DsdName((uint)rate) is not null);
        return codec ?? string.Empty;
    }

    /// <summary>
    /// A level in dB with one decimal, minus infinity for silence
    /// </summary>
    /// <param name="level">The level; null for silence</param>
    /// <returns>The label</returns>
    public string Level(double? level)
    {
        string value = level.HasValue
            ? level.Value.ToString("0.0", CultureInfo.CurrentCulture)
            : CultureInfo.CurrentCulture.NumberFormat.NegativeInfinitySymbol;
        return value + " dB";
    }

    /// <summary>
    /// A count of three significant digits with the unit of its size, as 1,2K
    /// </summary>
    /// <param name="value">The count</param>
    /// <returns>The label</returns>
    public string Compact(ulong value)
    {
        decimal rounded = value;
        int digits = value.ToString(CultureInfo.InvariantCulture).Length;

        if (digits > 3)
        {
            decimal step = (decimal)Math.Pow(10, digits - 3);
            rounded = Math.Round(rounded / step, MidpointRounding.AwayFromZero) * step;
        }

        // The largest unit the count reaches
        for (int index = s_compactUnits.Length - 1; index >= 0; index--)
        {
            if (rounded >= s_compactUnits[index].Size)
                return this._texts[s_compactUnits[index].Key, Grouped((double)(rounded / s_compactUnits[index].Size), 2, 2)];
        }
        return rounded.ToString(CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// A count of tracks, as «12 tracks»
    /// </summary>
    /// <param name="count">The tracks</param>
    /// <returns>The label</returns>
    public string Tracks(int count)
    {
        return this._texts[count == 1 ? "player.tracks.one" : "player.tracks.other", count];
    }

    #endregion

    #region Private methods

    /// <summary>
    /// A number with at most <paramref name="digits"/> decimals, its thousands grouped from the size at which
    /// the language groups them
    /// </summary>
    /// <param name="value">The number</param>
    /// <param name="digits">The most decimals</param>
    /// <param name="leastMinimum">The fewest digits past the first group from which the thousands are grouped</param>
    /// <returns>The label</returns>
    private static string Grouped(double value, int digits, int leastMinimum)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        int minimum = Math.Max(leastMinimum, s_minimumGroupingDigits.GetValueOrDefault(culture.TwoLetterISOLanguageName, 1));
        bool grouped = Math.Round(Math.Abs(value), digits, MidpointRounding.AwayFromZero) >= Math.Pow(10, culture.NumberFormat.NumberGroupSizes[0] + minimum - 1);
        return value.ToString((grouped ? "#,0" : "0") + (digits == 0 ? string.Empty : "." + new string('#', digits)), culture);
    }

    /// <summary>
    /// The text of <paramref name="key"/> with <paramref name="arguments"/>, or <paramref name="value"/>
    /// when the app has no such text
    /// </summary>
    /// <param name="key">The key of the text</param>
    /// <param name="value">The label without the text</param>
    /// <param name="arguments">The arguments of the text</param>
    /// <returns>The label</returns>
    private string KnownOr(string key, string value, params object[] arguments)
    {
        LocalizedString known = this._texts[key, arguments];
        return known.ResourceNotFound ? value : known;
    }

    /// <summary>
    /// A gap the output library counts, as «3 underruns»
    /// </summary>
    [GeneratedRegex(@"^(\d+) (packets lost|underruns|frames of silence)$")]
    private static partial Regex GapCount();

    #endregion

    #region Nested types

    /// <summary>
    /// A unit of <see cref="Compact"/>
    /// </summary>
    /// <param name="Size">The count the unit stands for</param>
    /// <param name="Key">The key of its text</param>
    private sealed record CompactUnit(decimal Size, string Key);

    #endregion
}
