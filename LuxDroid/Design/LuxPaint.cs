// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Graphics;
using LuxHPA.Design.Geometry;
using LuxHPA.Design.Tokens;
using Paint = Android.Graphics.Paint;

namespace LuxDroid.Design;

/// <summary>
/// The paints of the drawn components: the ribbon with its gradient, the thread of light and the light after a chip,
/// the waveform, the dashed outline of a dead chip, the node, and the glow of what is on. The glow is a shadow layer of
/// the paint, which Android draws around shapes from API 28 with hardware acceleration; below, a view with a glow draws
/// on a software layer.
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
    /// The fill of the ribbon: the gradient <c>ribbon.1</c>, <c>ribbon.2</c>, <c>ribbon.3</c> from
    /// <paramref name="start"/> to <paramref name="end"/>, down the stem or across the wings of the player, where
    /// <c>ribbon.2</c> lies a little past the middle
    /// </summary>
    /// <param name="start">Where the ribbon starts, in pixels</param>
    /// <param name="end">Where the ribbon ends, in pixels</param>
    /// <param name="across">The gradient runs from left to right, as in the wings; from top to bottom otherwise</param>
    /// <returns>The paint</returns>
    public static Paint Ribbon(float start, float end, bool across = false)
    {
        Paint paint = new Paint(PaintFlags.AntiAlias);
        int[] colors = [Natives.Native(Palette.Ribbon1), Natives.Native(Palette.Ribbon2), Natives.Native(Palette.Ribbon3)];

        paint.SetShader(across
            ? new LinearGradient(start, 0, end, 0, colors, [0, (float)WingsGeometry.RibbonMiddle, 1], Shader.TileMode.Clamp!)
            : new LinearGradient(0, start, 0, end, colors, null, Shader.TileMode.Clamp!));
        return paint;
    }

    /// <summary>
    /// Draws the light that leaves a lit chip: the thread of <paramref name="light"/> from <paramref name="from"/> to
    /// <paramref name="to"/>, in <c>accent</c> at full strength for most of its length, then fading out, with its glow
    /// </summary>
    /// <param name="canvas">The canvas</param>
    /// <param name="context">The context of Android</param>
    /// <param name="light">The paint of the light, from <see cref="Thread"/></param>
    /// <param name="from">Where the light starts, after the chip, in pixels</param>
    /// <param name="to">Where the light ends, at the edge of the screen, in pixels</param>
    /// <param name="y">The height of the light, in pixels</param>
    public static void DrawLight(Canvas canvas, Android.Content.Context context, Paint light, float from, float to, float y)
    {
        Android.Graphics.Color accent = Natives.Native(Palette.Accent);

        light.SetShader(new LinearGradient(from, 0, to, 0,
            [accent.ToArgb(), Android.Graphics.Color.Argb((int)(WingsGeometry.LightSolidOpacity * 255), accent.R, accent.G, accent.B).ToArgb(), Android.Graphics.Color.Argb(0, accent.R, accent.G, accent.B).ToArgb()],
            [0, (float)WingsGeometry.LightSolid, 1], Shader.TileMode.Clamp!));
        DrawGlowing(context, light, paint => canvas.DrawLine(from, y, to, y, paint));
    }

    /// <summary>
    /// Draws a waveform behind the cursor, as <see cref="WaveformTrack.Place"/> places it from
    /// <paramref name="channels"/>: its bars in <c>text.1</c> on one side of an axis or on both, mirrored, each half
    /// rising from <paramref name="gap"/> off the axis, and the thread of what played in <c>text.1</c> on the axis
    /// where a bar is missing. Ahead of the cursor nothing is drawn, and the thread to play stays.
    /// </summary>
    /// <param name="canvas">The canvas</param>
    /// <param name="context">The context of Android</param>
    /// <param name="paint">The paint of the bars and of the thread</param>
    /// <param name="channels">The envelopes of the channels drawn</param>
    /// <param name="step">The length of a point of the envelopes, as a share of the track</param>
    /// <param name="from">The left of the first bar, in pixels</param>
    /// <param name="to">Where the track ends, in pixels; the bars fill it from <paramref name="from"/></param>
    /// <param name="axis">The axis, in pixels</param>
    /// <param name="gap">The distance of each half from the axis, in pixels</param>
    /// <param name="tallest">The tallest half, in pixels</param>
    /// <param name="played">How far the track played, from 0 to 1</param>
    /// <param name="above">The bars rise above the axis</param>
    /// <param name="below">The bars fall below the axis</param>
    /// <param name="room">The tallest half at a place, in pixels, from the place in pixels; null for no limit</param>
    public static void DrawBars(Canvas canvas, Android.Content.Context context, Paint paint, IReadOnlyList<byte[]> channels, double step, float from, float to,
        float axis, float gap, float tallest, double played, bool above, bool below, Func<double, double>? room = null)
    {
        float density = context.Density();
        float width = (float)(WaveformGeometry.BarWidth * density);
        WaveformTrack track = WaveformTrack.Place(channels, step, played, from, to, tallest, density, room);

        paint.Color = Natives.Native(Palette.Text1);
        paint.StrokeWidth = context.Px(LuxShape.StrokeControl);
        paint.SetStyle(Paint.Style.Stroke);
        foreach (WaveformThread thread in track.Threads)
            canvas.DrawLine((float)thread.From, axis, (float)thread.To, axis, paint);
        paint.SetStyle(Paint.Style.Fill);
        foreach (WaveformBar bar in track.Bars)
        {
            float x = (float)bar.X;
            float half = (float)bar.Half;

            if (above)
                canvas.DrawRoundRect(x, axis - gap - half, x + width, axis - gap, width / 2, width / 2, paint);
            if (below)
                canvas.DrawRoundRect(x, axis + gap, x + width, axis + gap + half, width / 2, width / 2, paint);
        }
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
