// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Graphics;
using LuxHPA.Design.Geometry;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;
using LuxDroid.Localization;
using Microsoft.Extensions.Localization;
using Paint = Android.Graphics.Paint;

namespace LuxDroid.Design;

/// <summary>
/// The state of a tile
/// </summary>
public enum TileState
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

    /// <summary>
    /// The active destination on the ribbon: <c>surface.bg</c> scooped into the ribbon, the icon in
    /// <c>accent</c>
    /// </summary>
    Nav,
}

/// <summary>
/// The tile: the squircle where something happens. Its shape comes from <see cref="TileGeometry"/> for its
/// side; its view keeps around the body the room of the glow and of the focus ring, so the body stands at <see cref="Reach"/> from each edge. An idle tile takes the colour of its outline, <c>text.1</c> unless
/// told otherwise. Pressed it shrinks to 0.94, disabled it fades, focused it has the ring of <c>accent</c>.
/// </summary>
public sealed class TileView : Android.Views.View
{
    #region Constants

    /// <summary>
    /// The scale of a pressed tile
    /// </summary>
    private const float PRESSED_SCALE = 0.94f;

    #endregion

    #region Static fields

    /// <summary>
    /// The room a tile keeps around its body for its glow, which holds its focus ring too, in dp
    /// </summary>
    public static readonly double Reach = LuxElevation.Glow.Reach;

    #endregion

    #region Class fields

    /// <summary>
    /// The shape of the tile
    /// </summary>
    private TileGeometry _shape;

    /// <summary>
    /// The paint of the body
    /// </summary>
    private readonly Paint _paint = new Paint(PaintFlags.AntiAlias);

    /// <summary>
    /// The state of the tile
    /// </summary>
    private TileState _state;

    /// <summary>
    /// The icon in the body; null for an empty tile
    /// </summary>
    private LuxIcon? _icon;

    /// <summary>
    /// The side of the icon, in dp
    /// </summary>
    private double _iconSide;

    /// <summary>
    /// The outline of an idle tile
    /// </summary>
    private ThemeColor _outline = Palette.Text1;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the tile
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="side">The side of the body, in dp</param>
    /// <param name="state">The state it starts in</param>
    public TileView(Context context, double side, TileState state)
        : base(context)
    {
        this._shape = TileGeometry.For(side);
        this._iconSide = side * TileGeometry.IconRatio;
        this._state = state;
        LuxPaint.Glowing(this);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Shows on the tile of the foot or of the player the state of the track: lit while it plays, outlined in
    /// <c>text.1</c> otherwise, in <c>line</c> without a track and in <c>warning</c> while LuxDSP is coming back, dashed
    /// while LuxDSP is out of reach. A tile that plays or pauses shows pause while the track plays and play otherwise,
    /// is named after what a tap does and takes taps; any other is empty.
    /// </summary>
    /// <param name="state">The state of the track</param>
    /// <param name="reconnecting">LuxDSP is coming back</param>
    /// <param name="toggles">The tile plays or pauses the track</param>
    public void Play(FootState state, bool reconnecting, bool toggles)
    {
        this._state = state switch
        {
            FootState.Unreachable => TileState.Dead,
            FootState.Playing when !reconnecting => TileState.On,
            _ => TileState.Idle,
        };
        this._outline = state == FootState.NoTrack ? Palette.Line : reconnecting ? Palette.Warning : Palette.Text1;
        this._icon = !toggles ? null : state == FootState.Playing ? LuxIcons.Pause : LuxIcons.Play;
        this.ContentDescription = !toggles ? null
            : IPlatformApplication.Current!.Services.GetRequiredService<IStringLocalizer<AppTexts>>()[state == FootState.Playing ? "player.pause" : "player.play"].Value;
        this.Clickable = toggles;
        this.Focusable = toggles;
        this.Invalidate();
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        int box = this.Context!.Px(this._shape.Side + 2 * Reach);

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

        // The outline of an idle tile leaves the paint on its stroke
        this._paint.SetStyle(Paint.Style.Fill);
        switch (this._state)
        {
            case TileState.On:
                this._paint.Color = Natives.Native(Palette.Accent);
                LuxPaint.DrawGlowing(context, this._paint, paint => canvas.DrawRoundRect(left, top, left + side, top + side, radius, radius, paint));
                break;
            case TileState.Idle:
                float half = context.Px(LuxShape.StrokeControl) / 2f;
                this._paint.Color = Natives.Native(Palette.SurfaceBg);
                canvas.DrawRoundRect(left, top, left + side, top + side, radius, radius, this._paint);
                this._paint.SetStyle(Paint.Style.Stroke);
                this._paint.StrokeWidth = context.Px(LuxShape.StrokeControl);
                this._paint.Color = Natives.Native(this._outline);
                canvas.DrawRoundRect(left + half, top + half, left + side - half, top + side - half, radius, radius, this._paint);
                break;
            case TileState.Nav:
                this._paint.Color = Natives.Native(Palette.SurfaceBg);
                canvas.DrawRoundRect(left, top, left + side, top + side, radius, radius, this._paint);
                break;
            default:
                Paint dead = LuxPaint.Dead(context);
                float inset = dead.StrokeWidth / 2f;
                canvas.DrawRoundRect(left + inset, top + inset, left + side - inset, top + side - inset, radius, radius, dead);
                break;
        }

        if (this._icon is not null)
            this.DrawIcon(canvas, context, this.Width / 2f, top + side / 2f);
        if (this.IsFocused)
            this.DrawFocus(canvas, context, left, top, side);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Draws the icon at the centre of the body, in <c>on-accent</c> on a lit tile, in <c>accent</c> on the active
    /// destination and in <c>text.1</c> otherwise
    /// </summary>
    /// <param name="canvas">The canvas</param>
    /// <param name="context">The context of Android</param>
    /// <param name="x">The centre, in pixels</param>
    /// <param name="y">The centre, in pixels</param>
    private void DrawIcon(Canvas canvas, Context context, float x, float y)
    {
        Android.Graphics.Drawables.Drawable icon = context.GetDrawable(Icons.Drawable(this._icon!))!.Mutate()!;
        int half = context.Px(this._iconSide) / 2;

        icon.SetTint(Natives.Native(this._state switch { TileState.On => Palette.OnAccent, TileState.Nav => Palette.Accent, _ => Palette.Text1 }));
        icon.SetBounds((int)x - half, (int)y - half, (int)x + half, (int)y + half);
        icon.Draw(canvas);
    }

    /// <summary>
    /// Draws the focus ring around the body
    /// </summary>
    /// <param name="canvas">The canvas</param>
    /// <param name="context">The context of Android</param>
    /// <param name="left">The left of the body, in pixels</param>
    /// <param name="top">The top of the body, in pixels</param>
    /// <param name="side">The side of the body, in pixels</param>
    private void DrawFocus(Canvas canvas, Context context, float left, float top, float side)
    {
        float distance = context.Px(LuxShape.FocusOffset);
        float radius = context.Px(LuxShape.RadiusControl);
        Paint ring = LuxPaint.Thread(context, Palette.Accent);

        canvas.DrawRoundRect(left - distance, top - distance, left + side + distance, top + side + distance, radius, radius, ring);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The state of the tile
    /// </summary>
    public TileState State
    {
        set
        {
            this._state = value;
            this.Invalidate();
        }
    }

    /// <summary>
    /// The icon in the body; null for an empty tile
    /// </summary>
    public LuxIcon? Icon
    {
        set
        {
            this._icon = value;
            this.Invalidate();
        }
    }

    /// <summary>
    /// The side of the body in dp, for the window class now: the icon takes its share of it again
    /// </summary>
    public double Side
    {
        set
        {
            if (value == this._shape.Side)
                return;
            this._shape = TileGeometry.For(value);
            this._iconSide = value * TileGeometry.IconRatio;
            this.RequestLayout();
            this.Invalidate();
        }
    }

    /// <summary>
    /// The side of the icon in dp, <see cref="TileGeometry.IconRatio"/> of the side of the body unless told otherwise
    /// </summary>
    public double IconSide
    {
        set
        {
            this._iconSide = value;
            this.Invalidate();
        }
    }

    /// <summary>
    /// The outline of an idle tile, <c>text.1</c> unless told otherwise
    /// </summary>
    public ThemeColor Outline
    {
        set
        {
            this._outline = value;
            this.Invalidate();
        }
    }

    #endregion
}
