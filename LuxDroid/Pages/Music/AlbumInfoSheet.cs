using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxHPA.Api;
using System.Globalization;
using LuxDroid.Design;

namespace LuxDroid.Pages.Music;

/// <summary>
/// The information of an album of the library in a sheet, under its title, a row of data for each fact: year, duration,
/// tracks, discs when more than one, format, date of addition, folder in <c>type.mono</c> and dynamic range, each only
/// when the music server has it. The format is
/// written as the player indicator writes it, as «FLAC 24/96» or «DSF · DSD64»; an album whose tracks differ has mixed
/// formats.
/// </summary>
public sealed class AlbumInfoSheet : ScrollView
{
    #region Constructor

    /// <summary>
    /// Creates the sheet
    /// </summary>
    /// <param name="title">The title of the album</param>
    /// <param name="rows">The facts</param>
    private AlbumInfoSheet(string title, IEnumerable<AlbumFact> rows)
    {
        VerticalStackLayout body = new VerticalStackLayout();

        body.Add(new SheetTitle(title));
        foreach (AlbumFact row in rows)
            body.Add(new KeyValue(row.Label, row.Value) { Mono = row.Mono });
        this.Content = body;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Opens the information of an album
    /// </summary>
    /// <param name="services">The services of the app</param>
    /// <param name="title">The title of the album</param>
    /// <param name="info">The information, as the music server tells it</param>
    public static void Show(IServiceProvider services, string title, AlbumInfo info)
    {
        IStringLocalizer<AppTexts> texts = services.GetRequiredService<IStringLocalizer<AppTexts>>();
        Formats formats = services.GetRequiredService<Formats>();
        List<AlbumFact> rows = new List<AlbumFact>();
        string format = Format(info, texts, formats);

        if (info.Year is int year)
            rows.Add(new AlbumFact(texts["music.info.year"], year.ToString(CultureInfo.CurrentCulture)));
        if (info.Duration is double duration)
            rows.Add(new AlbumFact(texts["music.info.duration"], Formats.TrackTime(duration)));
        if (info.Tracks is int tracks)
            rows.Add(new AlbumFact(texts["music.info.tracks"], formats.Number(tracks)));
        if (info.Discs is int discs && discs > 1)
            rows.Add(new AlbumFact(texts["music.info.discs"], formats.Number(discs)));
        if (!string.IsNullOrEmpty(format))
            rows.Add(new AlbumFact(texts["music.info.format"], format));
        if (info.Added is DateTimeOffset added)
            rows.Add(new AlbumFact(texts["music.info.added"], added.ToLocalTime().ToString("d", CultureInfo.CurrentCulture)));
        if (!string.IsNullOrEmpty(info.Path))
            rows.Add(new AlbumFact(texts["music.info.path"], info.Path, Mono: true));
        if (info.DynamicRange is double range)
            rows.Add(new AlbumFact(texts["music.info.dynamicRange"], formats.Number(range)));

        Sheet.Show(new AlbumInfoSheet(title, rows), null, () => { });
    }

    /// <summary>
    /// The format of an album as the player indicator writes it, as «FLAC 24/96» or «DSF · DSD64», DSD by its rate;
    /// mixed formats for an album whose tracks differ
    /// </summary>
    /// <param name="info">The information of the album</param>
    /// <param name="texts">The texts of the app</param>
    /// <param name="formats">The labels of numbers and rates</param>
    /// <returns>The format; empty when the music server tells none</returns>
    public static string Format(AlbumInfo info, IStringLocalizer<AppTexts> texts, Formats formats)
    {
        if (info.MixedFormats)
            return texts["music.info.mixedFormats"];
        if (info.SampleRate is int rate)
            return formats.Source(info.Codec ?? string.Empty, (uint)rate, info.BitDepth ?? 0, Formats.DsdName((uint)rate) is not null);
        return info.Codec ?? string.Empty;
    }

    #endregion

    #region Nested types

    /// <summary>
    /// A fact of the album
    /// </summary>
    /// <param name="Label">What it is</param>
    /// <param name="Value">Its value</param>
    /// <param name="Mono">The value is technical, in <c>type.mono</c></param>
    private sealed record AlbumFact(string Label, string Value, bool Mono = false);

    #endregion
}
