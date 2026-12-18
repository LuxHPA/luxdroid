// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// An icon button without text and without a background: the icon in <c>text.2</c>, or in <c>accent</c> while the
/// button is selected, with the common states of <see cref="LuxStates"/>; its name is what assistive technologies read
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
    /// Creates the button, as large as the touch area: the icon <see cref="LuxSizes.Icon"/>, the states drawn on <see cref="LuxSizes.IconButton"/>
    /// </summary>
    /// <param name="icon">The icon</param>
    /// <param name="name">The name, for assistive technologies</param>
    /// <param name="tapped">What a tap does</param>
    public IconButton(LuxIcon icon, string name, Action tapped)
    {
        this.Icon = icon;
        this.Name = name;
        this.WidthRequest = LuxSizes.TouchMin;
        this.HeightRequest = LuxSizes.TouchMin;
        this.Padding = new Thickness((LuxSizes.TouchMin - LuxSizes.Icon) / 2);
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
            image.ImageTintList = Android.Content.Res.ColorStateList.ValueOf(Natives.Native(this._selected ? Palette.Accent : this.Main ? Palette.Text1 : Palette.Text2));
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
    /// The name, for assistive technologies, such as the state a toggle takes
    /// </summary>
    public string Name
    {
        set { SemanticProperties.SetDescription(this, value); }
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
    /// Whether the button is the main action of its row, as previous and next in the player: its icon is in
    /// <c>text.1</c> while it is not selected, in <c>text.2</c> otherwise
    /// </summary>
    public bool Main { get; init; }

    #endregion
}
