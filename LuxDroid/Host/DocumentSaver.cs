// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.App;
using Android.Content;

namespace LuxDroid.Host;

/// <summary>
/// Saves the dump of the output library where the user chooses, with the file picker of Android
/// (<see cref="Intent.ActionCreateDocument"/>). The activity hands the choice back through
/// <see cref="Picked"/>, which the app registers as the handler of the activity results.
/// </summary>
public sealed class DocumentSaver
{
    #region Constants

    /// <summary>
    /// The request code of the file picker among the results of the activity
    /// </summary>
    private const int REQUEST_CODE = 0x4c44;

    /// <summary>
    /// The name the picker proposes
    /// </summary>
    private const string FILE_NAME = "luxdroid-dump.txt";

    /// <summary>
    /// The type of the content
    /// </summary>
    private const string MIME_TYPE = "text/plain";

    #endregion

    #region Class fields

    /// <summary>
    /// The choice of the picker open, completed by <see cref="Picked"/>; null while no picker is open
    /// </summary>
    private TaskCompletionSource<Android.Net.Uri?>? _picking;

    #endregion

    #region Public methods

    /// <summary>
    /// Asks the user where to save the dump, then writes it there
    /// </summary>
    /// <param name="write">Writes the content to the file chosen</param>
    /// <returns>True when the file was written, false when the user chose no file</returns>
    /// <exception cref="IOException">Android has no file picker, or the file chosen does not take the content</exception>
    public async Task<bool> SaveAsync(Func<Stream, Task> write)
    {
        Activity activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity ?? throw new InvalidOperationException("The app has no activity");
        TaskCompletionSource<Android.Net.Uri?> chosen;
        Intent intent;
        Android.Net.Uri? uri;

        // A picker still open gives way to the new one
        this._picking?.TrySetResult(null);
        chosen = new TaskCompletionSource<Android.Net.Uri?>(TaskCreationOptions.RunContinuationsAsynchronously);
        this._picking = chosen;
        intent = new Intent(Intent.ActionCreateDocument)
            .AddCategory(Intent.CategoryOpenable)
            .SetType(MIME_TYPE)
            .PutExtra(Intent.ExtraTitle, FILE_NAME);
        try
        {
            activity.StartActivityForResult(intent, REQUEST_CODE);
        }
        catch (ActivityNotFoundException)
        {
            this._picking = null;
            throw new IOException("Android has no file picker");
        }

        uri = await chosen.Task;
        if (uri == null)
            return false;

        await using (Stream output = activity.ContentResolver?.OpenOutputStream(uri) ?? throw new IOException($"no output stream for {uri}"))
        {
            await write(output);
        }
        return true;
    }

    /// <summary>
    /// Takes a result of the activity: the file the user chose, when it answers the picker
    /// </summary>
    /// <param name="requestCode">The request the result answers</param>
    /// <param name="resultCode">Whether the user chose</param>
    /// <param name="data">The file chosen</param>
    public void Picked(int requestCode, Result resultCode, Intent? data)
    {
        TaskCompletionSource<Android.Net.Uri?>? chosen = this._picking;
        if (requestCode != REQUEST_CODE || chosen == null)
            return;

        this._picking = null;
        chosen.TrySetResult(resultCode == Result.Ok ? data?.Data : null);
    }

    #endregion
}
