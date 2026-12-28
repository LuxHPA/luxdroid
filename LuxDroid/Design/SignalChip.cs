// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// The chip of the signal path of the player: the indicator of the signal path, as «PCM 24/48», and the format at
/// the output, as «→ 16/48», in <c>type.mono</c> and <c>accent</c> inside an outline of <c>accent</c> with the radius
/// of a control; without the format at the output the indicator stands alone. A dot of <c>warning</c> stands before the
/// indicator while LuxDSP is coming back. A tap opens the signal path. When it does not fit, its text scrolls.
/// </summary>
public sealed class SignalChip : NativeView
{
    #region Constants

    /// <summary>
    /// The height of the outline, inside the touch area
    /// </summary>
    private const double FACE_HEIGHT = LuxSizes.ButtonGhostHeight;

    /// <summary>
    /// The room between the outline and its content, at its sides
    /// </summary>
    private const double FACE_PADDING = LuxSpace.Space12;

    /// <summary>
    /// The distance of the dot from the indicator
    /// </summary>
    private const double DOT_GAP = LuxSpace.Space8;

    #endregion

    #region Class fields

    /// <summary>
    /// What a tap does
    /// </summary>
    private readonly Action _tapped;

    /// <summary>
    /// The dot while LuxDSP is coming back
    /// </summary>
    private StatusDot.DotView? _dot;

    /// <summary>
    /// The indicator and the format at the output
    /// </summary>
    private TextView? _text;

    /// <summary>
    /// The indicator shown
    /// </summary>
    private string _indicator = string.Empty;

    /// <summary>
    /// The format at the output shown; null for none
    /// </summary>
    private string? _format;

    /// <summary>
    /// LuxDSP is coming back
    /// </summary>
    private bool _reconnecting;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the chip, as tall as the touch area
    /// </summary>
    /// <param name="tapped">What a tap does: it opens the signal path</param>
    public SignalChip(Action tapped)
    {
        this._tapped = tapped;
        this.HeightRequest = LuxSizes.TouchMin;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Context android = context.Context!;
        int dot = android.Px(LuxShape.NodeSmallSide);
        int height = android.Px(FACE_HEIGHT);
        int room = (android.Px(LuxSizes.TouchMin) - height) / 2;
        LinearLayout chip = new LinearLayout(android) { Orientation = Orientation.Horizontal, Clickable = true, Focusable = true };
        LinearLayout face = new LinearLayout(android) { Orientation = Orientation.Horizontal };
        GradientDrawable outline = new GradientDrawable();

        outline.SetCornerRadius(android.Px(LuxShape.RadiusControl));
        outline.SetStroke(android.Px(LuxShape.StrokeControl), Natives.Native(Palette.Accent));
        face.Background = outline;
        face.SetGravity(GravityFlags.CenterVertical);
        face.SetPadding(android.Px(FACE_PADDING), 0, android.Px(FACE_PADDING), 0);
        this._dot = new StatusDot.DotView(android) { Tone = StatusTone.Warning };
        this._text = android.Text(LuxType.Mono);
        this._text.SetTextColor(Natives.Native(Palette.Accent));
        face.AddView(this._dot, new LinearLayout.LayoutParams(dot, dot) { MarginEnd = android.Px(DOT_GAP) });
        face.AddView(this._text, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));

        chip.SetPadding(android.Px(Button.RING_ROOM), room, android.Px(Button.RING_ROOM), room);
        // MAUI rounds the width of the chip to dp: the outline may reach a pixel into the room at its side
        chip.SetClipToPadding(false);
        chip.AddView(face, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, height));
        LuxStates.Control(chip);
        chip.Click += (_, _) => this._tapped();
        this.Show();
        return chip;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the dot, the indicator and the format at the output
    /// </summary>
    private void Show()
    {
        string text = this._format is null ? this._indicator : $"{this._indicator} → {this._format}";
        ViewStates dot = this._reconnecting ? ViewStates.Visible : ViewStates.Gone;

        if (this._text is null)
            return;

        // A text set again lays the chip out again, and a text that scrolls starts again from its start: the text is set
        // only when it changes
        if (this._text.Text == text && this._dot!.Visibility == dot)
            return;
        if (this._text.Text != text)
            this._text.Text = text;
        this._dot!.Visibility = dot;
        // A text whose width is a share of the row does not ask its row for a new width when it changes, and MAUI
        // keeps the width it measured before: both measure again
        this._text.RequestLayout();
        this.InvalidateMeasure();
    }

    #endregion

    #region Properties

    /// <summary>
    /// The indicator of the signal path
    /// </summary>
    public string Indicator
    {
        set
        {
            if (value == this._indicator)
                return;
            this._indicator = value;
            this.Show();
        }
    }

    /// <summary>
    /// The format at the output, as «16/48»; null for none
    /// </summary>
    public string? Format
    {
        set
        {
            if (value == this._format)
                return;
            this._format = value;
            this.Show();
        }
    }

    /// <summary>
    /// Whether LuxDSP is coming back: the dot of <c>warning</c> stands before the indicator
    /// </summary>
    public bool Reconnecting
    {
        set
        {
            if (value == this._reconnecting)
                return;
            this._reconnecting = value;
            this.Show();
        }
    }

    #endregion
}
