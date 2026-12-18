// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Database;
using Android.OS;
using LuxDroid.Pages.Music;
using System.Globalization;
using AndroidUri = Android.Net.Uri;

namespace LuxDroid.Platform;

/// <summary>
/// The images of the music server for Android Auto, which reads them as <c>content://</c> addresses of the app,
/// <c>content://io.github.luxhpa.luxdroid.art/{key}/{pixels}</c>: each one comes from the files of
/// <see cref="MusicServerImages"/>, read from LuxDSP with the session of the app when not at hand. The provider only
/// opens these files for reading.
/// </summary>
[ContentProvider(new string[] { AUTHORITY }, Exported = true)]
public sealed class CarArt : ContentProvider
{
    #region Constants

    /// <summary>
    /// The authority of the addresses of the images
    /// </summary>
    private const string AUTHORITY = "io.github.luxhpa.luxdroid.art";

    /// <summary>
    /// The largest side in pixels of an image asked
    /// </summary>
    private const int MAX_PIXELS = 4096;

    #endregion

    #region Public methods

    /// <summary>
    /// The address of an image of the music server for Android Auto
    /// </summary>
    /// <param name="key">The key of the image</param>
    /// <param name="pixels">The side in pixels of the square the image is scaled to fit</param>
    /// <returns>The address</returns>
    public static AndroidUri Address(string key, int pixels)
    {
        return new AndroidUri.Builder().Scheme(ContentResolver.SchemeContent)!.Authority(AUTHORITY)!
            .AppendPath(key)!.AppendPath(pixels.ToString(CultureInfo.InvariantCulture))!.Build()!;
    }

    /// <inheritdoc />
    public override bool OnCreate()
    {
        return true;
    }

    /// <summary>
    /// Opens the file of the image of <paramref name="uri"/> for reading, read from LuxDSP first when not at hand
    /// </summary>
    /// <param name="uri">The address of the image, as <see cref="Address"/> makes it</param>
    /// <param name="mode">The mode, which must be reading</param>
    /// <returns>The file opened for reading</returns>
    /// <exception cref="Java.IO.FileNotFoundException">The address is not of an image, the mode is not reading, or
    /// LuxDSP does not give the image</exception>
    public override ParcelFileDescriptor? OpenFile(AndroidUri uri, string mode)
    {
        IList<string>? segments = uri.PathSegments;
        string? file;
        int pixels;

        if (mode != "r" || segments is null || segments.Count != 2
            || !int.TryParse(segments[1], NumberStyles.None, CultureInfo.InvariantCulture, out pixels) || pixels == 0 || pixels > MAX_PIXELS)
            throw new Java.IO.FileNotFoundException(uri.ToString());
        file = IPlatformApplication.Current!.Services.GetRequiredService<MusicServerImages>().ReadFile(segments[0], pixels);
        if (file is null)
            throw new Java.IO.FileNotFoundException(uri.ToString());
        return ParcelFileDescriptor.Open(new Java.IO.File(file), ParcelFileMode.ReadOnly);
    }

    /// <inheritdoc />
    public override string? GetType(AndroidUri uri)
    {
        return null;
    }

    /// <inheritdoc />
    public override ICursor? Query(AndroidUri uri, string[]? projection, string? selection, string[]? selectionArgs, string? sortOrder)
    {
        return null;
    }

    /// <inheritdoc />
    public override AndroidUri? Insert(AndroidUri uri, ContentValues? values)
    {
        throw new Java.Lang.UnsupportedOperationException();
    }

    /// <inheritdoc />
    public override int Delete(AndroidUri uri, string? selection, string[]? selectionArgs)
    {
        throw new Java.Lang.UnsupportedOperationException();
    }

    /// <inheritdoc />
    public override int Update(AndroidUri uri, ContentValues? values, string? selection, string[]? selectionArgs)
    {
        throw new Java.Lang.UnsupportedOperationException();
    }

    #endregion
}
