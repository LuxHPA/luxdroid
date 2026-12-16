using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Widget;
using Microsoft.Maui.Platform;
using LuxDroid.Design;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages.Music;

/// <summary>
/// The image of the music server in a rounded square of Android. An image at hand shows in the same frame: a small one
/// read is decoded at once, a large one first shows the small one when that is at hand. Otherwise the square stays
/// empty until the image comes; the icon of its kind shows only without an image.
/// </summary>
public sealed class CoverView : ImageView
{
    #region Constants

    /// <summary>
    /// The margin of the icon in dp
    /// </summary>
    private const int ICON_MARGIN = 8;

    #endregion

    #region Class fields

    /// <summary>
    /// The images of the music server
    /// </summary>
    private readonly MusicServerImages _images;

    /// <summary>
    /// The side in pixels asked of LuxDSP
    /// </summary>
    private readonly int _pixels;

    /// <summary>
    /// The side in pixels asked for the image of a row, which stands for a larger one until that comes
    /// </summary>
    private readonly int _rowPixels;

    /// <summary>
    /// The rounded square under the image
    /// </summary>
    private readonly GradientDrawable _square = new GradientDrawable();

    /// <summary>
    /// The showing asked last: a reading that ends after another one is dropped
    /// </summary>
    private int _showing;

    /// <summary>
    /// The key shown, with its icon
    /// </summary>
    private ShownImage? _shown;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the view
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="images">The images of the music server</param>
    /// <param name="side">The side in dp asked of LuxDSP, as large as the image is shown</param>
    /// <param name="corner">The radius of the corners in dp</param>
    public CoverView(Context context, MusicServerImages images, double side, double corner)
        : base(context)
    {
        this._images = images;
        this._pixels = context.Px(side);
        this._rowPixels = context.Px(MusicServerImages.ROW_SIDE);
        this._square.SetCornerRadius((float)context.ToPixels(corner));
        this.Background = this._square;
        this.ClipToOutline = true;
        this.SetScaleType(ScaleType.CenterCrop);
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised with each image of the size asked once shown
    /// </summary>
    public event Action<Bitmap>? Fetched;

    #endregion

    #region Public methods

    /// <summary>
    /// Shows the image of <paramref name="key"/>, or the icon without one
    /// </summary>
    /// <param name="key">The key of the image; null for none</param>
    /// <param name="icon">The icon of the kind of the image</param>
    public async void Show(string? key, LuxIcon icon)
    {
        int showing;
        Bitmap? bitmap;
        Bitmap? preview;

        if (this._shown == new ShownImage(key, icon))
            return;

        this._shown = new ShownImage(key, icon);
        showing = ++this._showing;
        this._square.SetColor(Palette.Current(Palette.Surface2).ToPlatform());
        if (key is null)
        {
            this.ShowIcon(icon);
            return;
        }

        bitmap = this._images.Decoded(key, this._pixels, this._pixels <= this._rowPixels);
        if (bitmap is not null)
        {
            this.ShowBitmap(bitmap, true);
            return;
        }

        preview = this._pixels <= this._rowPixels ? null : this._images.Decoded(key, this._rowPixels, true);
        if (preview is null)
            this.SetImageDrawable(null);
        else
            this.ShowBitmap(preview, false);
        bitmap = await this._images.BitmapAsync(key, this._pixels);
        if (showing != this._showing)
            return;

        if (bitmap is not null)
            this.ShowBitmap(bitmap, true);
        else if (preview is null)
            this.ShowIcon(icon);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows an image over the whole square
    /// </summary>
    /// <param name="bitmap">The image</param>
    /// <param name="asked">The image is of the size asked; false for the small one that stands for it</param>
    private void ShowBitmap(Bitmap bitmap, bool asked)
    {
        this.SetScaleType(ScaleType.CenterCrop);
        this.SetPadding(0, 0, 0, 0);
        this.ImageTintList = null;
        this.SetImageBitmap(bitmap);
        if (asked)
            this.Fetched?.Invoke(bitmap);
    }

    /// <summary>
    /// Shows the icon of the kind in <c>text.2</c>, in the middle of the square
    /// </summary>
    /// <param name="icon">The icon</param>
    private void ShowIcon(LuxIcon icon)
    {
        int margin = (int)this.Context!.ToPixels(ICON_MARGIN);

        this.SetScaleType(ScaleType.FitCenter);
        this.SetPadding(margin, margin, margin, margin);
        this.Show(icon, Palette.Text2);
    }

    #endregion

    #region Nested types

    /// <summary>
    /// An image shown, with the icon of its kind
    /// </summary>
    /// <param name="Key">The key of the image; null for none</param>
    /// <param name="Icon">The drawable of the kind of the image</param>
    private readonly record struct ShownImage(string? Key, LuxIcon Icon);

    #endregion
}
