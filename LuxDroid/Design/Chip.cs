using Android.Content;
using Android.Graphics;
using LuxHPA.Design.Geometry;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;
using Paint = Android.Graphics.Paint;

namespace LuxDroid.Design;

/// <summary>
/// The state of a chip
/// </summary>
public enum ChipState
{
    /// <summary>
    /// Lit: filled with <c>accent</c>, with the glow
    /// </summary>
    On,

    /// <summary>
    /// Outlined in <c>text.1</c> on <c>surface.bg</c>, without light
    /// </summary>
    Idle,

    /// <summary>
    /// Dashed in <c>error</c>, empty, without light
    /// </summary>
    Dead,
}

/// <summary>
/// The chip: a squircle with three pins above and three below, the place where something happens. Its shape comes from
/// <see cref="ChipGeometry"/> for its side; its view keeps around the body the room of the pins and of the glow, so the
/// body stands at <see cref="Reach"/> from each edge. Pressed it shrinks to 0.94, disabled it fades, focused it has the
/// ring of <c>accent</c>.
/// </summary>
public sealed class ChipView : Android.Views.View
{
    #region Constants

    /// <summary>
    /// The scale of a pressed chip
    /// </summary>
    private const float PRESSED_SCALE = 0.94f;

    /// <summary>
    /// The share of the side the icon takes
    /// </summary>
    private const double ICON_RATIO = 0.46;

    /// <summary>
    /// The widest glow of the light, the room it takes around the body
    /// </summary>
    private const double GLOW_REACH = 14;

    /// <summary>
    /// The distance of the focus ring from the body
    /// </summary>
    private const double FOCUS_OFFSET = 3;

    #endregion

    #region Class fields

    /// <summary>
    /// The shape of the chip
    /// </summary>
    private readonly ChipGeometry _shape;

    /// <summary>
    /// The paint of the body and of the pins
    /// </summary>
    private readonly Paint _paint = new Paint(PaintFlags.AntiAlias);

    /// <summary>
    /// The state of the chip
    /// </summary>
    private ChipState _state;

    /// <summary>
    /// The icon in the body; null for an empty chip
    /// </summary>
    private LuxIcon? _icon;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the chip
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="side">The side of the body, in dp</param>
    /// <param name="state">The state it starts in</param>
    public ChipView(Context context, double side, ChipState state)
        : base(context)
    {
        this._shape = ChipGeometry.For(side);
        this._state = state;
        LuxPaint.Glowing(this);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// The room a chip of <paramref name="side"/> keeps around its body for its pins, its glow and its focus ring
    /// </summary>
    /// <param name="side">The side of the body, in dp</param>
    /// <returns>The room on each side, in dp</returns>
    public static double Reach(double side)
    {
        ChipGeometry shape = ChipGeometry.For(side);

        return Math.Max(GLOW_REACH, shape.PinOffset + shape.PinLength + FOCUS_OFFSET + LuxShape.StrokeLight);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        int box = this.Context!.Px(this._shape.Side + 2 * Reach(this._shape.Side));

        this.SetMeasuredDimension(ResolveSize(box, widthMeasureSpec), ResolveSize(box, heightMeasureSpec));
    }

    /// <inheritdoc />
    protected override void DrawableStateChanged()
    {
        float scale = this.Pressed ? PRESSED_SCALE : 1f;

        base.DrawableStateChanged();
        this.Animate()!.ScaleX(scale).ScaleY(scale).SetDuration((long)LuxMotion.Press.Duration.TotalMilliseconds).Start();
        this.Invalidate();
    }

    /// <inheritdoc />
    protected override void OnDraw(Canvas canvas)
    {
        Context context = this.Context!;
        float side = context.Px(this._shape.Side);
        float left = (this.Width - side) / 2f;
        float top = (this.Height - side) / 2f;
        float radius = context.Px(this._shape.CornerRadius);
        float pinWidth = context.Px(this._shape.PinWidth);
        float pinLength = context.Px(this._shape.PinLength);
        float pinOffset = context.Px(this._shape.PinOffset);
        float pitch = context.Px(this._shape.PinPitch);
        float pinRadius = pinWidth / 2f;
        float centre = this.Width / 2f;
        ThemeColor pins = this._state switch { ChipState.On => Palette.Accent, ChipState.Idle => Palette.Text1, _ => Palette.Error };

        this._paint.SetStyle(Paint.Style.Fill);
        this._paint.Color = Natives.Native(pins);
        for (int index = -1; index <= 1; index++)
        {
            float x = centre + index * pitch - pinWidth / 2f;
            canvas.DrawRoundRect(x, top - pinOffset - pinLength, x + pinWidth, top - pinOffset, pinRadius, pinRadius, this._paint);
            canvas.DrawRoundRect(x, top + side + pinOffset, x + pinWidth, top + side + pinOffset + pinLength, pinRadius, pinRadius, this._paint);
        }

        switch (this._state)
        {
            case ChipState.On:
                this._paint.Color = Natives.Native(Palette.Accent);
                LuxPaint.DrawGlowing(context, this._paint, paint => canvas.DrawRoundRect(left, top, left + side, top + side, radius, radius, paint));
                break;
            case ChipState.Idle:
                float half = context.Px(LuxShape.StrokeControl) / 2f;
                this._paint.Color = Natives.Native(Palette.SurfaceBg);
                canvas.DrawRoundRect(left, top, left + side, top + side, radius, radius, this._paint);
                this._paint.SetStyle(Paint.Style.Stroke);
                this._paint.StrokeWidth = context.Px(LuxShape.StrokeControl);
                this._paint.Color = Natives.Native(Palette.Text1);
                canvas.DrawRoundRect(left + half, top + half, left + side - half, top + side - half, radius, radius, this._paint);
                break;
            default:
                Paint dead = LuxPaint.Dead(context);
                float inset = dead.StrokeWidth / 2f;
                canvas.DrawRoundRect(left + inset, top + inset, left + side - inset, top + side - inset, radius, radius, dead);
                break;
        }

        if (this._icon is not null)
            this.DrawIcon(canvas, context, centre, top + side / 2f);
        if (this.IsFocused)
            this.DrawFocus(canvas, context, left, top, side);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Draws the icon at the centre of the body, in <c>on-accent</c> on a lit chip and in <c>text.1</c> otherwise
    /// </summary>
    /// <param name="canvas">The canvas</param>
    /// <param name="context">The context of Android</param>
    /// <param name="x">The centre, in pixels</param>
    /// <param name="y">The centre, in pixels</param>
    private void DrawIcon(Canvas canvas, Context context, float x, float y)
    {
        Android.Graphics.Drawables.Drawable icon = context.GetDrawable(Icons.Drawable(this._icon!))!.Mutate()!;
        int half = context.Px(this._shape.Side * ICON_RATIO) / 2;

        icon.SetTint(Natives.Native(this._state == ChipState.On ? Palette.OnAccent : Palette.Text1));
        icon.SetBounds((int)x - half, (int)y - half, (int)x + half, (int)y + half);
        icon.Draw(canvas);
    }

    /// <summary>
    /// Draws the focus ring around the body and its pins
    /// </summary>
    /// <param name="canvas">The canvas</param>
    /// <param name="context">The context of Android</param>
    /// <param name="left">The left of the body, in pixels</param>
    /// <param name="top">The top of the body, in pixels</param>
    /// <param name="side">The side of the body, in pixels</param>
    private void DrawFocus(Canvas canvas, Context context, float left, float top, float side)
    {
        float distance = context.Px(FOCUS_OFFSET + this._shape.PinOffset + this._shape.PinLength);
        float radius = context.Px(LuxShape.RadiusControl);
        Paint ring = LuxPaint.Thread(context, Palette.Accent);

        canvas.DrawRoundRect(left - distance, top - distance, left + side + distance, top + side + distance, radius, radius, ring);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The state of the chip
    /// </summary>
    public ChipState State
    {
        set
        {
            this._state = value;
            this.Invalidate();
        }
    }

    /// <summary>
    /// The icon in the body; null for an empty chip
    /// </summary>
    public LuxIcon? Icon
    {
        set
        {
            this._icon = value;
            this.Invalidate();
        }
    }

    #endregion
}
