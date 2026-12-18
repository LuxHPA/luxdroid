// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// Native views of Android in the measures, colours and type of the design system
/// </summary>
public static class Natives
{
    #region Public methods

    /// <summary>
    /// The interpolator of Android that follows <paramref name="curve"/>
    /// </summary>
    /// <param name="curve">The curve</param>
    /// <returns>The interpolator</returns>
    public static Android.Views.Animations.PathInterpolator Interpolator(LuxCurve curve)
    {
        return new Android.Views.Animations.PathInterpolator((float)curve.X1, (float)curve.Y1, (float)curve.X2, (float)curve.Y2);
    }

    /// <summary>
    /// The pixels of <paramref name="dp"/>
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="dp">The length in dp</param>
    /// <returns>The pixels</returns>
    public static int Px(this Android.Content.Context context, double dp)
    {
        return (int)Microsoft.Maui.Platform.ContextExtensions.ToPixels(context, dp);
    }

    /// <summary>
    /// The pixels of a dp as MAUI lays its views out: the density of the start of the app, which MAUI keeps also when
    /// the density of the screen changes while the app runs, so that the frame and the pages keep the same scale
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <returns>The pixels of a dp</returns>
    public static float Density(this Android.Content.Context context)
    {
        return Microsoft.Maui.Platform.ContextExtensions.GetDisplayDensity(context);
    }

    /// <summary>
    /// The colour of Android of the theme in use
    /// </summary>
    /// <param name="color">The colour in the two themes</param>
    /// <returns>The colour</returns>
    public static Android.Graphics.Color Native(ThemeColor color)
    {
        return Microsoft.Maui.Platform.ColorExtensions.ToPlatform(Palette.Current(color));
    }

    /// <summary>
    /// A line of text in the type token <paramref name="style"/>, that scrolls when it does not fit (see
    /// <see cref="Marquee(Android.Widget.TextView)"/>)
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="style">The type token</param>
    /// <returns>The text</returns>
    public static Android.Widget.TextView Text(this Android.Content.Context context, LuxTypeStyle style)
    {
        Android.Widget.TextView text = new Android.Widget.TextView(context);

        text.Marquee();
        Typography.Apply(text, style);
        return text;
    }

    /// <summary>
    /// A line of text of a row of a list in the type token <paramref name="style"/>: cut with «…» when it does not fit,
    /// it scrolls only while its row plays (see <see cref="Scrolls(Android.Widget.TextView, bool)"/>)
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="style">The type token</param>
    /// <returns>The text</returns>
    public static Android.Widget.TextView RowText(this Android.Content.Context context, LuxTypeStyle style)
    {
        Android.Widget.TextView text = new Android.Widget.TextView(context);

        text.SetSingleLine(true);
        text.Scrolls(false);
        Typography.Apply(text, style);
        return text;
    }

    /// <summary>
    /// Makes a line whose text does not fit scroll in a loop, as <see cref="MarqueeScroll"/> does; a text that fits
    /// stands still. With reduced motion the line is cut at the end
    /// </summary>
    /// <param name="text">The line</param>
    public static void Marquee(this Android.Widget.TextView text)
    {
        text.SetSingleLine(true);
        text.Scrolls(true);
    }

    /// <summary>
    /// Makes a line of one line scroll when its text does not fit, as <see cref="Marquee(Android.Widget.TextView)"/>
    /// does, or cuts it at the end with «…», back at its start. A line that scrolls fades over 8 dp at each edge where
    /// its text is hidden past it
    /// </summary>
    /// <param name="text">The line</param>
    /// <param name="scrolls">The line scrolls; with reduced motion it is cut all the same</param>
    public static void Scrolls(this Android.Widget.TextView text, bool scrolls)
    {
        text.Ellipsize = scrolls && Android.Animation.ValueAnimator.AreAnimatorsEnabled() ? null : Android.Text.TextUtils.TruncateAt.End;
        // The fade of Android is an alpha mask, on any background, and strong only where the scroll hides text
        text.HorizontalFadingEdgeEnabled = text.Ellipsize is null;
        text.SetFadingEdgeLength((int)Math.Round(8 * text.Context!.Density()));
        MarqueeScroll.Follow(text);
    }

    /// <summary>
    /// Makes a label of one line scroll as <see cref="Marquee(Android.Widget.TextView)"/> does
    /// </summary>
    /// <param name="label">The label</param>
    /// <returns>The label</returns>
    public static Microsoft.Maui.Controls.Label Marquee(this Microsoft.Maui.Controls.Label label)
    {
        label.HandlerChanged += (_, _) => (label.Handler?.PlatformView as Android.Widget.TextView)?.Marquee();
        return label;
    }

    /// <summary>
    /// An image of <paramref name="icon"/> tinted <paramref name="color"/>
    /// </summary>
    /// <param name="image">The image</param>
    /// <param name="icon">The icon</param>
    /// <param name="color">The colour of the icon</param>
    public static void Show(this Android.Widget.ImageView image, LuxIcon icon, ThemeColor color)
    {
        image.SetImageResource(Icons.Drawable(icon));
        image.ImageTintList = Android.Content.Res.ColorStateList.ValueOf(Native(color));
    }

    /// <summary>
    /// An icon button of 48 dp in <c>text.2</c>, with the common states
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="icon">The icon</param>
    /// <param name="name">The name, for assistive technologies</param>
    /// <param name="tapped">What a tap does</param>
    /// <returns>The button</returns>
    public static Android.Widget.ImageButton IconButton(this Android.Content.Context context, LuxIcon icon, string name, Action tapped)
    {
        int padding = context.Px((LuxSizes.TouchMin - LuxSizes.Icon) / 2);
        Android.Widget.ImageButton button = new Android.Widget.ImageButton(context) { Background = null, ContentDescription = name };

        button.Show(icon, Palette.Text2);
        button.SetPadding(padding, padding, padding, padding);
        LuxStates.Control(button);
        button.Click += (_, _) => tapped();
        return button;
    }

    #endregion
}
