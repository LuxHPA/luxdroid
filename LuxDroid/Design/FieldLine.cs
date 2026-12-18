// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Tokens;
using Paint = Android.Graphics.Paint;

namespace LuxDroid.Design;

/// <summary>
/// The line of a field, which carries the value and draws the underline under it: a hairline that fades from
/// <c>text.2</c> to <c>rule</c>; lit, while the field takes the input, a line of light 2 dp high that fades out after
/// 60% of the width, with the glow; failed, a line of <c>error</c> 2 dp high. Every field, the select and the search
/// field share it.
/// </summary>
public sealed class FieldLine : WideLayout
{
    #region Constants

    /// <summary>
    /// The share of the width the line of light keeps at full strength before it fades out
    /// </summary>
    private const float LIGHT_SHARE = 0.6f;

    #endregion

    #region Class fields

    /// <summary>
    /// The paint of the underline
    /// </summary>
    private readonly Paint _paint = new Paint(PaintFlags.AntiAlias);

    /// <summary>
    /// The field takes the input
    /// </summary>
    private bool _lit;

    /// <summary>
    /// The field has an error
    /// </summary>
    private bool _failed;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the line, its children in a row centred in its height
    /// </summary>
    /// <param name="context">The context of Android</param>
    public FieldLine(Context context)
        : base(context)
    {
        this.SetWillNotDraw(false);
        LuxPaint.Glowing(this);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Gives <paramref name="text"/>, the input of a field, the look of the value: no background and no padding of its
    /// own, the type token <paramref name="style"/> in <c>text.1</c>, the hint in <c>text.2</c>, from Android 10 the cursor in
    /// <c>accent</c>; the line lights up while it has the focus
    /// </summary>
    /// <param name="text">The input</param>
    /// <param name="style">The type token of the value</param>
    public void Hold(EditText text, LuxTypeStyle style)
    {
        text.Background = null;
        text.SetPadding(0, 0, 0, 0);
        text.SetSingleLine(true);
        Typography.Apply(text, style);
        text.SetTextColor(Natives.Native(Palette.Text1));
        text.SetHintTextColor(Natives.Native(Palette.Text2));
        text.FocusChange += (_, change) => this.Lit = change.HasFocus;
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            Android.Graphics.Drawables.GradientDrawable cursor = new Android.Graphics.Drawables.GradientDrawable();

            cursor.SetColor(Natives.Native(Palette.Accent));
            cursor.SetSize(text.Context!.Px(LuxShape.StrokeLight), 1);
            text.TextCursorDrawable = cursor;
        }
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void DispatchDraw(Canvas canvas)
    {
        Context context = this.Context!;
        float width = this.Width;
        float bottom = this.Height;
        float high = context.Px(this._lit || this._failed ? LuxShape.StrokeLight : LuxShape.StrokeHair);

        base.DispatchDraw(canvas);
        if (this._failed)
        {
            this._paint.SetShader(null);
            this._paint.Color = Natives.Native(Palette.Error);
        }
        else if (this._lit)
        {
            Android.Graphics.Color accent = Natives.Native(Palette.Accent);
            this._paint.SetShader(new LinearGradient(0, 0, width, 0,
                [accent, accent, new Android.Graphics.Color(accent.R, accent.G, accent.B, (byte)0)], [0f, LIGHT_SHARE, 1f], Shader.TileMode.Clamp!));
            LuxPaint.DrawGlowing(context, this._paint, paint => canvas.DrawRect(0, bottom - high, width, bottom, paint));
            return;
        }
        else
        {
            this._paint.SetShader(new LinearGradient(0, 0, width, 0, Natives.Native(Palette.Text2), Natives.Native(Palette.Rule), Shader.TileMode.Clamp!));
        }
        canvas.DrawRect(0, bottom - high, width, bottom, this._paint);
    }

    #endregion

    #region Properties

    /// <summary>
    /// Whether the field takes the input: the line of light
    /// </summary>
    public bool Lit
    {
        set
        {
            this._lit = value;
            this.Invalidate();
        }
    }

    /// <summary>
    /// Whether the field has an error: the line of <c>error</c>
    /// </summary>
    public bool Failed
    {
        set
        {
            this._failed = value;
            this.Invalidate();
        }
    }

    #endregion
}
