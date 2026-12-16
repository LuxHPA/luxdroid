using Android.Graphics;
using Microsoft.Extensions.Logging;
using LuxDroid.Design;
using LuxDroid.Server;
using System.Security.Cryptography;
using System.Text;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages.Music;

/// <summary>
/// The images of the music server: each one asked at the pixels the pages show it, read once into a file of the cache
/// of the app and decoded by Android from the file, so that no image passes through the memory of .NET; the last ones
/// decoded stay as bitmaps
/// </summary>
public sealed class MusicServerImages
{
    #region Constants

    /// <summary>
    /// The side in dp asked for the image of a row, the smallest one asked
    /// </summary>
    public const double ROW_SIDE = 52;

    /// <summary>
    /// The side in dp asked for the image of a card of Home
    /// </summary>
    public const double CARD_SIDE = 150;

    /// <summary>
    /// The bytes of the files kept
    /// </summary>
    private const long KEPT_FILE_BYTES = 256L * 1024 * 1024;

    /// <summary>
    /// The bytes of the bitmaps kept
    /// </summary>
    private const int KEPT_BITMAP_BYTES = 32 * 1024 * 1024;

    #endregion

    #region Class fields

    /// <summary>
    /// The API of LuxDSP
    /// </summary>
    private readonly LuxDspClient _client;

    /// <summary>
    /// The log
    /// </summary>
    private readonly ILogger<MusicServerImages> _logger;

    /// <summary>
    /// The folder of the files of the images
    /// </summary>
    private readonly string _folder;

    /// <summary>
    /// The readings under way, by key and pixels, shared by the views that ask for the same image
    /// </summary>
    private readonly Dictionary<AskedImage, Task<bool>> _readings = new Dictionary<AskedImage, Task<bool>>();

    /// <summary>
    /// The files of the images, by key and pixels, so that each name is made once
    /// </summary>
    private readonly Dictionary<AskedImage, string> _files = new Dictionary<AskedImage, string>();

    /// <summary>
    /// The bitmaps decoded, by key and pixels, with their place in <see cref="_order"/>
    /// </summary>
    private readonly Dictionary<AskedImage, LinkedListNode<KeptBitmap>> _bitmaps = new Dictionary<AskedImage, LinkedListNode<KeptBitmap>>();

    /// <summary>
    /// The bitmaps decoded, the one used last first
    /// </summary>
    private readonly LinkedList<KeptBitmap> _order = new LinkedList<KeptBitmap>();

    /// <summary>
    /// The bytes of the bitmaps kept
    /// </summary>
    private int _bitmapBytes;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the images; the oldest files go once they exceed <see cref="KEPT_FILE_BYTES"/>
    /// </summary>
    /// <param name="client">The API of LuxDSP</param>
    /// <param name="logger">The log</param>
    public MusicServerImages(LuxDspClient client, ILogger<MusicServerImages> logger)
    {
        this._client = client;
        this._logger = logger;
        this._folder = System.IO.Path.Combine(FileSystem.CacheDirectory, "images");
        Directory.CreateDirectory(this._folder);
        _ = Task.Run(this.Trim);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// The bitmap of an image already decoded; one already read but not decoded yet is decoded now only when
    /// <paramref name="decode"/>, as a small image costs little
    /// </summary>
    /// <param name="key">The key of the image</param>
    /// <param name="pixels">The side asked of LuxDSP in pixels</param>
    /// <param name="decode">An image read is decoded now</param>
    /// <returns>The bitmap; null when the image is not at hand</returns>
    public Bitmap? Decoded(string key, int pixels, bool decode)
    {
        AskedImage image = new AskedImage(key, pixels);
        Bitmap? bitmap = this.Kept(image);
        string file;

        if (bitmap is not null || !decode)
            return bitmap;

        file = this.File(image);
        if (!System.IO.File.Exists(file))
            return null;

        bitmap = BitmapFactory.DecodeFile(file);
        if (bitmap is not null)
            this.Keep(image, bitmap);
        return bitmap;
    }

    /// <summary>
    /// The bitmap of an image, read and decoded away from the screen thread when it is not at hand
    /// </summary>
    /// <param name="key">The key of the image</param>
    /// <param name="pixels">The side asked of LuxDSP in pixels</param>
    /// <returns>The bitmap; null when LuxDSP does not give the image</returns>
    public async Task<Bitmap?> BitmapAsync(string key, int pixels)
    {
        AskedImage image = new AskedImage(key, pixels);
        Bitmap? bitmap = this.Kept(image);
        string file;

        if (bitmap is not null)
            return bitmap;

        file = this.File(image);
        if (!System.IO.File.Exists(file))
        {
            if (!this._readings.TryGetValue(image, out Task<bool>? reading))
            {
                reading = this.ReadAsync(image, file);
                if (!reading.IsCompleted)
                    this._readings[image] = reading;
            }
            if (!await reading)
                return null;
        }

        bitmap = await Task.Run(() => BitmapFactory.DecodeFile(file));
        if (bitmap is not null && this.Kept(image) is null)
            this.Keep(image, bitmap);
        return bitmap;
    }

    /// <summary>
    /// The file of an image for Android Auto, read from LuxDSP when it is not at hand; it runs on any thread, waits
    /// for the reading and reads into a file of its own, apart from the readings of the pages
    /// </summary>
    /// <param name="key">The key of the image</param>
    /// <param name="pixels">The side asked of LuxDSP in pixels</param>
    /// <returns>The path of the file; null when LuxDSP does not give the image</returns>
    public string? ReadFile(string key, int pixels)
    {
        string file = System.IO.Path.Combine(this._folder, FileName(new AskedImage(key, pixels)));
        string part = $"{file}.{Guid.NewGuid():N}.part";

        if (System.IO.File.Exists(file))
            return file;
        try
        {
            this._client.WriteImage(key, pixels, part);
            System.IO.File.Move(part, file, true);
            return file;
        }
        catch (Exception error)
        {
            if (!(error is IOException || error is Java.IO.IOException))
                throw;
            this._logger.LogDebug("image {Key} not read for the car: {Error}", key, error.Message);
            System.IO.File.Delete(part);
            return null;
        }
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The file of an image
    /// </summary>
    /// <param name="image">The image</param>
    /// <returns>The path of the file, which may not exist yet</returns>
    private string File(AskedImage image)
    {
        if (!this._files.TryGetValue(image, out string? file))
        {
            file = System.IO.Path.Combine(this._folder, FileName(image));
            this._files[image] = file;
        }
        return file;
    }

    /// <summary>
    /// The name of the file of an image in the folder of the images
    /// </summary>
    /// <param name="image">The image</param>
    /// <returns>The name, from the key and the pixels</returns>
    private static string FileName(AskedImage image)
    {
        return $"{Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(image.Key)))}-{image.Pixels}";
    }

    /// <summary>
    /// The bitmap of an image among those kept, which becomes the one used last
    /// </summary>
    /// <param name="image">The image</param>
    /// <returns>The bitmap; null when not kept</returns>
    private Bitmap? Kept(AskedImage image)
    {
        if (!this._bitmaps.TryGetValue(image, out LinkedListNode<KeptBitmap>? node))
            return null;

        this._order.Remove(node);
        this._order.AddFirst(node);
        return node.Value.Bitmap;
    }

    /// <summary>
    /// Keeps the bitmap of an image; those used longest ago go once all exceed <see cref="KEPT_BITMAP_BYTES"/>. A
    /// bitmap that goes may still be on screen: only its object of .NET is released, Android keeps the pixels while
    /// a view draws them.
    /// </summary>
    /// <param name="image">The image</param>
    /// <param name="bitmap">The bitmap</param>
    private void Keep(AskedImage image, Bitmap bitmap)
    {
        KeptBitmap kept = new KeptBitmap(image, bitmap, bitmap.ByteCount);

        this._bitmaps[kept.Image] = this._order.AddFirst(kept);
        this._bitmapBytes += kept.Bytes;
        while (this._bitmapBytes > KEPT_BITMAP_BYTES && this._order.Last!.Value != kept)
        {
            KeptBitmap old = this._order.Last.Value;

            this._order.RemoveLast();
            this._bitmaps.Remove(old.Image);
            this._bitmapBytes -= old.Bytes;
            old.Bitmap.Dispose();
        }
    }

    /// <summary>
    /// Reads an image from LuxDSP into its file; a failed reading leaves no file, so the image is read again when
    /// asked again
    /// </summary>
    /// <param name="image">The image</param>
    /// <param name="file">The file of the image</param>
    /// <returns>Whether the image was read</returns>
    private async Task<bool> ReadAsync(AskedImage image, string file)
    {
        string part = file + ".part";

        try
        {
            await Task.Run(() => this._client.WriteImage(image.Key, image.Pixels, part));
            System.IO.File.Move(part, file, true);
            return true;
        }
        catch (Exception error)
        {
            if (!(error is IOException || error is Java.IO.IOException))
                throw;
            this._logger.LogDebug("image {Key} not read: {Error}", image.Key, error.Message);
            System.IO.File.Delete(part);
            return false;
        }
        finally
        {
            this._readings.Remove(image);
        }
    }

    /// <summary>
    /// Takes away the files read longest ago, once all of them exceed <see cref="KEPT_FILE_BYTES"/>, down to three
    /// quarters of it
    /// </summary>
    private void Trim()
    {
        FileInfo[] files = new DirectoryInfo(this._folder).GetFiles();
        long bytes = files.Sum(file => file.Length);

        if (bytes <= KEPT_FILE_BYTES)
            return;

        foreach (FileInfo file in files.OrderBy(file => file.LastWriteTimeUtc))
        {
            if (bytes <= KEPT_FILE_BYTES / 4 * 3)
                break;
            bytes -= file.Length;
            file.Delete();
        }
    }

    #endregion
}

/// <summary>
/// An image asked of LuxDSP, at a side
/// </summary>
/// <param name="Key">The key of the image</param>
/// <param name="Pixels">The side asked of LuxDSP in pixels</param>
internal readonly record struct AskedImage(string Key, int Pixels);

/// <summary>
/// A bitmap kept, with the image it is of and its bytes
/// </summary>
/// <param name="Image">The image</param>
/// <param name="Bitmap">The bitmap</param>
/// <param name="Bytes">The bytes of its pixels</param>
internal sealed record KeptBitmap(AskedImage Image, Bitmap Bitmap, int Bytes);

/// <summary>
/// An image of the music server in a rounded square, drawn by a <see cref="CoverView"/> of Android
/// </summary>
public sealed class MusicServerImage : NativeView
{
    #region Static fields

    /// <summary>
    /// The key of the image
    /// </summary>
    public static readonly BindableProperty KeyProperty = BindableProperty.Create(
        nameof(Key), typeof(string), typeof(MusicServerImage), propertyChanged: (view, _, _) => ((MusicServerImage)view).Show());

    /// <summary>
    /// The icon shown without the image
    /// </summary>
    public static readonly BindableProperty IconProperty = BindableProperty.Create(
        nameof(Icon), typeof(LuxIcon), typeof(MusicServerImage), LuxIcons.TrackPlaceholder, propertyChanged: (view, _, _) => ((MusicServerImage)view).Show());

    #endregion

    #region Class fields

    /// <summary>
    /// The images of the music server
    /// </summary>
    private readonly MusicServerImages _images;

    /// <summary>
    /// The side in dp asked of LuxDSP
    /// </summary>
    private readonly double _side;

    /// <summary>
    /// The radius of the corners
    /// </summary>
    private readonly double _corner;

    /// <summary>
    /// The square of Android, once built
    /// </summary>
    private CoverView? _view;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the image
    /// </summary>
    /// <param name="images">The images of the music server</param>
    /// <param name="side">The side in dp asked of LuxDSP, as large as the image is shown</param>
    /// <param name="corner">The radius of the corners</param>
    public MusicServerImage(MusicServerImages images, double side, double corner)
    {
        this._images = images;
        this._side = side;
        this._corner = corner;
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised with each image of the side asked once shown
    /// </summary>
    public event Action<Bitmap>? Fetched;

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        this._view = new CoverView(context.Context!, this._images, this._side, this._corner);
        this._view.Fetched += bitmap => this.Fetched?.Invoke(bitmap);
        this.Show();
        return this._view;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the image of <see cref="Key"/>, once the square is built
    /// </summary>
    private void Show()
    {
        this._view?.Show(this.Key, this.Icon);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The key of the image; null for none
    /// </summary>
    public string? Key
    {
        get { return (string?)this.GetValue(KeyProperty); }
        set { this.SetValue(KeyProperty, value); }
    }

    /// <summary>
    /// The icon shown without the image
    /// </summary>
    public LuxIcon Icon
    {
        get { return (LuxIcon)this.GetValue(IconProperty); }
        set { this.SetValue(IconProperty, value); }
    }

    #endregion
}
