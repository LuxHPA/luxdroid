// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Widget;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// Where covers come from: the images of the music server, each asked at a side in pixels
/// </summary>
public interface ICoverSource
{
    /// <summary>
    /// The side in dp of the smallest image asked, which stands for a larger one until that comes
    /// </summary>
    double PreviewSide { get; }

    /// <summary>
    /// The bitmap of an image already at hand; one read but not decoded yet is decoded now only when
    /// <paramref name="decode"/>
    /// </summary>
    /// <param name="key">The key of the image</param>
    /// <param name="pixels">The side asked in pixels</param>
    /// <param name="decode">An image read is decoded now</param>
    /// <returns>The bitmap; null when the image is not at hand</returns>
    Bitmap? Decoded(string key, int pixels, bool decode);

    /// <summary>
    /// The bitmap of an image, read and decoded away from the screen thread when it is not at hand
    /// </summary>
    /// <param name="key">The key of the image</param>
    /// <param name="pixels">The side asked in pixels</param>
    /// <returns>The bitmap; null when there is no image</returns>
    Task<Bitmap?> BitmapAsync(string key, int pixels);
}

/// <summary>
/// A cover: the image in a square with the corners of <c>radius.cover</c>, or a squircle of <c>radius.person</c> for a
/// person, without border or shadow. While the image is read the square stays empty on <c>surface.2</c>; without an
/// image, or when it cannot be read, the placeholder shows the icon of its kind in <c>text.2</c>, 22 dp in a row and
/// 30% of the side in larger covers. An image at hand shows at once; a large one first shows the small one when that is
/// at hand.
/// </summary>
public sealed class CoverView : ImageView
{
    #region Constants

    /// <summary>
    /// The share of the side the icon of the placeholder takes in a cover larger than the image of a row
    /// </summary>
    private const double ICON_RATIO = 0.3;

    #endregion

    #region Class fields

    /// <summary>
    /// Where the images come from
    /// </summary>
    private readonly ICoverSource _source;

    /// <summary>
    /// The side in pixels asked of the source
    /// </summary>
    private readonly int _pixels;

    /// <summary>
    /// The side in pixels of the image that stands for a larger one
    /// </summary>
    private readonly int _previewPixels;

    /// <summary>
    /// The square under the image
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

    /// <summary>
    /// The placeholder shows its icon
    /// </summary>
    private bool _placeholder;

    /// <summary>
    /// The cover is the image of a person, a squircle
    /// </summary>
    private bool _person;

    /// <summary>
    /// Images read but not decoded yet are decoded away from the screen thread
    /// </summary>
    private bool _decodesAway;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the cover
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="source">Where the images come from</param>
    /// <param name="side">The side in dp asked of the source, as large as the cover is shown</param>
    public CoverView(Context context, ICoverSource source, double side)
        : base(context)
    {
        this._source = source;
        this._pixels = context.Px(side);
        this._previewPixels = context.Px(source.PreviewSide);
        this.Background = this._square;
        this.ClipToOutline = true;
        this.SetScaleType(ScaleType.CenterCrop);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Shows the image of <paramref name="key"/>, or the placeholder with <paramref name="icon"/> without one
    /// </summary>
    /// <param name="key">The key of the image; null for none</param>
    /// <param name="icon">The icon of the kind of the image</param>
    public async void Show(string? key, LuxIcon icon)
    {
        int showing;
        Bitmap? bitmap;
        Bitmap? preview;
        bool small = this._pixels <= this._previewPixels;

        if (this._shown == new ShownImage(key, icon))
            return;

        this._shown = new ShownImage(key, icon);
        showing = ++this._showing;
        this._square.SetColor(Natives.Native(Palette.Surface2));
        if (key is null)
        {
            this.ShowIcon(icon);
            return;
        }

        bitmap = this._source.Decoded(key, this._pixels, small && !this._decodesAway);
        if (bitmap is not null)
        {
            this.ShowBitmap(bitmap);
            return;
        }

        preview = small ? null : this._source.Decoded(key, this._previewPixels, !this._decodesAway);
        if (preview is null)
        {
            this._placeholder = false;
            this.SetImageDrawable(null);
        }
        else
        {
            this.ShowBitmap(preview);
        }
        bitmap = await this._source.BitmapAsync(key, this._pixels);
        if (showing != this._showing)
            return;

        if (bitmap is not null)
            this.ShowBitmap(bitmap);
        else if (preview is null)
            this.ShowIcon(icon);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnSizeChanged(int w, int h, int oldw, int oldh)
    {
        base.OnSizeChanged(w, h, oldw, oldh);
        this.Shape();
        if (this._placeholder)
            this.PadIcon();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Gives the square its corners for the side it has
    /// </summary>
    private void Shape()
    {
        this._square.SetCornerRadius(this._person ? (float)(this.Width * LuxShape.RadiusPersonRatio) : this.Context!.Px(LuxShape.RadiusCover));
    }

    /// <summary>
    /// Shows an image over the whole square
    /// </summary>
    /// <param name="bitmap">The image</param>
    private void ShowBitmap(Bitmap bitmap)
    {
        this._placeholder = false;
        this.SetScaleType(ScaleType.CenterCrop);
        this.SetPadding(0, 0, 0, 0);
        this.ImageTintList = null;
        this.SetImageBitmap(bitmap);
    }

    /// <summary>
    /// Shows the icon of the kind in <c>text.2</c>, in the middle of the square
    /// </summary>
    /// <param name="icon">The icon</param>
    private void ShowIcon(LuxIcon icon)
    {
        this._placeholder = true;
        this.SetScaleType(ScaleType.FitCenter);
        this.PadIcon();
        this.Show(icon, Palette.Text2);
    }

    /// <summary>
    /// Pads the placeholder so that its icon takes 22 dp in a cover as small as the image of a row, 30% of the side in
    /// a larger one
    /// </summary>
    private void PadIcon()
    {
        int side = this.Width;
        int icon = side <= this.Context!.Px(LuxSizes.RowMediaImage) ? this.Context!.Px(LuxSizes.Icon) : (int)(side * ICON_RATIO);
        int padding = Math.Max(0, (side - icon) / 2);

        this.SetPadding(padding, padding, padding, padding);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The cover is the image of a person, a squircle of <c>radius.person</c>
    /// </summary>
    public bool Person
    {
        set
        {
            if (value == this._person)
                return;
            this._person = value;
            this.Shape();
        }
    }

    /// <summary>
    /// Images read but not decoded yet are decoded away from the screen thread, for covers in a row that scrolls
    /// sideways, where a decoding on the screen thread stops a fling
    /// </summary>
    public bool DecodesAway
    {
        set { this._decodesAway = value; }
    }

    #endregion

    #region Nested types

    /// <summary>
    /// An image shown, with the icon of its kind
    /// </summary>
    /// <param name="Key">The key of the image; null for none</param>
    /// <param name="Icon">The icon of the kind of the image</param>
    private readonly record struct ShownImage(string? Key, LuxIcon Icon);

    #endregion
}

/// <summary>
/// A <see cref="CoverView"/> for the pages of MAUI, square in the room it is given
/// </summary>
public sealed class Cover : NativeView
{
    #region Static fields

    /// <summary>
    /// The key of the image
    /// </summary>
    public static readonly BindableProperty KeyProperty = BindableProperty.Create(
        nameof(Key), typeof(string), typeof(Cover), propertyChanged: (view, _, _) => ((Cover)view).Show());

    /// <summary>
    /// The icon of the placeholder
    /// </summary>
    public static readonly BindableProperty IconProperty = BindableProperty.Create(
        nameof(Icon), typeof(LuxIcon), typeof(Cover), LuxIcons.TrackPlaceholder, propertyChanged: (view, _, _) => ((Cover)view).Show());

    #endregion

    #region Class fields

    /// <summary>
    /// Where the images come from
    /// </summary>
    private readonly ICoverSource _source;

    /// <summary>
    /// The side in dp asked of the source
    /// </summary>
    private readonly double _side;

    /// <summary>
    /// The cover is the image of a person
    /// </summary>
    private bool _person;

    /// <summary>
    /// The cover of Android, once built
    /// </summary>
    private CoverView? _view;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the cover
    /// </summary>
    /// <param name="source">Where the images come from</param>
    /// <param name="side">The side in dp asked of the source, as large as the cover is shown</param>
    public Cover(ICoverSource source, double side)
    {
        this._source = source;
        this._side = side;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        this._view = new CoverView(context.Context!, this._source, this._side) { Person = this._person };
        this.Show();
        return this._view;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the image of <see cref="Key"/>, once the cover is built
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
    /// The icon of the placeholder
    /// </summary>
    public LuxIcon Icon
    {
        get { return (LuxIcon)this.GetValue(IconProperty); }
        set { this.SetValue(IconProperty, value); }
    }

    /// <summary>
    /// The cover is the image of a person, a squircle
    /// </summary>
    public bool Person
    {
        set
        {
            this._person = value;
            if (this._view is not null)
                this._view.Person = value;
        }
    }

    #endregion
}
