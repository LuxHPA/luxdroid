using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// An icon button without text and without a background: the icon in <c>text.2</c>, or in <c>accent</c> while the
/// button is selected, with the common states of <see cref="LuxStates"/>
/// </summary>
public sealed class IconButton : ImageButton
{
    #region Class fields

    /// <summary>
    /// The icon shown
    /// </summary>
    private LuxIcon? _icon;

    /// <summary>
    /// The button is selected, such as shuffle or repeat that are on
    /// </summary>
    private bool _selected;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the button, as large as the touch area: the icon 22, the states drawn on 40
    /// </summary>
    /// <param name="icon">The icon</param>
    /// <param name="tapped">What a tap does</param>
    public IconButton(LuxIcon icon, Action tapped)
        : this(icon, LuxSizes.TouchMin, tapped)
    {
    }

    /// <summary>
    /// Creates the button
    /// </summary>
    /// <param name="icon">The icon</param>
    /// <param name="size">The side of the button; the icon takes the share of the touch area it has in the design
    /// system</param>
    /// <param name="tapped">What a tap does</param>
    public IconButton(LuxIcon icon, double size, Action tapped)
    {
        this.Icon = icon;
        this.WidthRequest = size;
        this.HeightRequest = size;
        this.Padding = new Thickness(size * (1 - LuxSizes.Icon / LuxSizes.TouchMin) / 2);
        this.BackgroundColor = Colors.Transparent;
        this.Clicked += (_, _) => tapped();
        this.HandlerChanged += (_, _) =>
        {
            if (this.Handler?.PlatformView is not Android.Widget.ImageView image)
                return;

            LuxStates.Control(image);
            this.ShowTint();
        };
        DisabledFade.Apply(this);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Tints the icon for the state of the button
    /// </summary>
    private void ShowTint()
    {
        if (this.Handler?.PlatformView is Android.Widget.ImageView image)
            image.ImageTintList = Android.Content.Res.ColorStateList.ValueOf(Natives.Native(this._selected ? Palette.Accent : this.Tint));
    }

    #endregion

    #region Properties

    /// <summary>
    /// The icon; the image is set again only for another one, since each setting loads it anew
    /// </summary>
    public LuxIcon Icon
    {
        set
        {
            if (value == this._icon)
                return;
            this._icon = value;
            this.Source = Icons.Source(value);
        }
    }

    /// <summary>
    /// Whether the button is selected: its icon is in <c>accent</c>
    /// </summary>
    public bool Selected
    {
        set
        {
            if (value == this._selected)
                return;
            this._selected = value;
            this.ShowTint();
        }
    }

    /// <summary>
    /// The colour of the icon while the button is not selected: <c>text.2</c>, <c>text.1</c> for the main action,
    /// <c>on-accent</c> on a button filled with <c>accent</c>
    /// </summary>
    public ThemeColor Tint { get; init; } = Palette.Text2;

    /// <summary>
    /// Whether the button is a round one filled with <c>accent</c>, its icon in <c>on-accent</c>, as the play button of
    /// the player
    /// </summary>
    public bool Filled
    {
        init
        {
            if (!value)
                return;
            this.Tint = Palette.OnAccent;
            this.CornerRadius = (int)(this.WidthRequest / 2);
            this.Themed(BackgroundColorProperty, Palette.Accent);
        }
    }

    #endregion
}
