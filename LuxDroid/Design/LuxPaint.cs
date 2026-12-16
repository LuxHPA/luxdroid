using Android.Graphics;
using LuxHPA.Design.Tokens;
using Paint = Android.Graphics.Paint;

namespace LuxDroid.Design;

/// <summary>
/// The paints of the drawn components: the ribbon with its gradient, the thread of light, the dashed outline of a dead
/// chip, the node, and the glow of what is on. The glow is a shadow layer of the paint, which Android draws around
/// shapes from API 28 with hardware acceleration; below, a view with a glow draws on a software layer.
/// </summary>
public static class LuxPaint
{
    #region Constants

    /// <summary>
    /// The length of a dash and of the gap after it in the outline of a dead chip, in dp
    /// </summary>
    private const double DASH = 3;

    #endregion

    #region Public methods

    /// <summary>
    /// The fill of the ribbon: the vertical gradient <c>ribbon.1</c>, <c>ribbon.2</c>, <c>ribbon.3</c> from
    /// <paramref name="top"/> to <paramref name="bottom"/>
    /// </summary>
    /// <param name="top">The top of the ribbon, in pixels</param>
    /// <param name="bottom">The bottom of the ribbon, in pixels</param>
    /// <returns>The paint</returns>
    public static Paint Ribbon(float top, float bottom)
    {
        Paint paint = new Paint(PaintFlags.AntiAlias);

        paint.SetShader(new LinearGradient(0, top, 0, bottom,
            [Natives.Native(Palette.Ribbon1), Natives.Native(Palette.Ribbon2), Natives.Native(Palette.Ribbon3)], null, Shader.TileMode.Clamp!));
        return paint;
    }

    /// <summary>
    /// The stroke of a thread of <paramref name="color"/>: <c>stroke.light</c> wide with round ends, as the thread of
    /// light in <c>accent</c>
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="color">The colour of the thread</param>
    /// <returns>The paint</returns>
    public static Paint Thread(Android.Content.Context context, ThemeColor color)
    {
        Paint paint = new Paint(PaintFlags.AntiAlias) { Color = Natives.Native(color), StrokeWidth = context.Px(LuxShape.StrokeLight) };

        paint.SetStyle(Paint.Style.Stroke);
        paint.StrokeCap = Paint.Cap.Round;
        return paint;
    }

    /// <summary>
    /// The dashed outline of a dead chip: <c>error</c>, <c>stroke.control</c> wide, dashes of 3 every 3
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <returns>The paint</returns>
    public static Paint Dead(Android.Content.Context context)
    {
        Paint paint = new Paint(PaintFlags.AntiAlias) { Color = Natives.Native(Palette.Error), StrokeWidth = context.Px(LuxShape.StrokeControl) };
        float dash = context.Px(DASH);

        paint.SetStyle(Paint.Style.Stroke);
        paint.SetPathEffect(new DashPathEffect([dash, dash], 0));
        return paint;
    }

    /// <summary>
    /// Draws a node: a squircle of <paramref name="side"/> centred on a point, filled or outlined by
    /// <paramref name="paint"/>
    /// </summary>
    /// <param name="canvas">The canvas</param>
    /// <param name="context">The context of Android</param>
    /// <param name="x">The centre, in pixels</param>
    /// <param name="y">The centre, in pixels</param>
    /// <param name="side">The side, in dp</param>
    /// <param name="paint">The paint</param>
    public static void DrawNode(Canvas canvas, Android.Content.Context context, float x, float y, double side, Paint paint)
    {
        float half = context.Px(side) / 2f;
        float radius = context.Px(side <= LuxShape.NodeSmallSide ? LuxShape.RadiusNodeSmall : LuxShape.RadiusNode);

        canvas.DrawRoundRect(x - half, y - half, x + half, y + half, radius, radius, paint);
    }

    /// <summary>
    /// Lets <paramref name="view"/> draw the glow around shapes: below API 28 it draws on a software layer
    /// </summary>
    /// <param name="view">A view that draws with <see cref="DrawGlowing"/></param>
    public static void Glowing(Android.Views.View view)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(28))
            view.SetLayerType(Android.Views.LayerType.Software, null);
    }

    /// <summary>
    /// Draws a shape with the glow of the theme in use: once for each layer of the glow, the shape over it
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="paint">The paint of the shape, which keeps no shadow layer</param>
    /// <param name="draw">Draws the shape with the paint given</param>
    public static void DrawGlowing(Android.Content.Context context, Paint paint, Action<Paint> draw)
    {
        IReadOnlyList<LuxShadow> layers = Application.Current?.RequestedTheme == AppTheme.Dark ? LuxElevation.Glow.Dark : LuxElevation.Glow.Light;

        foreach (LuxShadow layer in layers)
        {
            paint.SetShadowLayer(context.Px(layer.Blur), context.Px(layer.X), context.Px(layer.Y), new Android.Graphics.Color(unchecked((int)layer.Color)));
            draw(paint);
        }
        paint.ClearShadowLayer();
    }

    #endregion
}
