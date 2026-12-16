using Android.Widget;
using AndroidX.Core.Widget;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// The type tokens of the design system on the text of the app: family and weight, size, line height, tracking,
/// capitals and tabular figures, all from the token. A tapered token gives a plain text the weight of its first letter.
/// </summary>
public static class Typography
{
    #region Constants

    /// <summary>
    /// The feature of the tabular figures, always on
    /// </summary>
    internal const string TABULAR_FIGURES = "'tnum'";

    #endregion

    #region Static fields

    /// <summary>
    /// The type token of a label of MAUI, which the mappings of <see cref="LuxHandlers"/> apply to its view
    /// </summary>
    public static readonly BindableProperty StyleProperty =
        BindableProperty.CreateAttached("Style", typeof(LuxTypeStyle), typeof(Typography), null);

    #endregion

    #region Public methods

    /// <summary>
    /// Gives <paramref name="label"/> the type token <paramref name="style"/>
    /// </summary>
    /// <param name="label">The label</param>
    /// <param name="style">The token</param>
    /// <returns><paramref name="label"/></returns>
    public static Label Typed(this Label label, LuxTypeStyle style)
    {
        label.SetValue(StyleProperty, style);
        label.FontSize = style.Size;
        label.TextTransform = style.Uppercase ? TextTransform.Uppercase : TextTransform.Default;
        return label;
    }

    /// <summary>
    /// The type token of <paramref name="element"/>
    /// </summary>
    /// <param name="element">The element</param>
    /// <returns>The token; null for none</returns>
    public static LuxTypeStyle? StyleOf(BindableObject element)
    {
        return (LuxTypeStyle?)element.GetValue(StyleProperty);
    }

    /// <summary>
    /// Gives a text of Android the type token <paramref name="style"/>
    /// </summary>
    /// <param name="text">The text</param>
    /// <param name="style">The token</param>
    /// <param name="active">The text is the active one, such as the row that plays: it takes the active weight of the
    /// token</param>
    public static void Apply(TextView text, LuxTypeStyle style, bool active = false)
    {
        text.Typeface = LuxFonts.Get(style.Family, active ? style.ActiveWeight ?? style.Weight : style.Weight);
        text.SetTextSize(Android.Util.ComplexUnitType.Sp, (float)style.Size);
        text.LetterSpacing = (float)style.TrackingEm;
        text.SetAllCaps(style.Uppercase);
        text.FontFeatureSettings = TABULAR_FIGURES;
        // The line height follows the metrics of the typeface and size just set
        TextViewCompat.SetLineHeight(text, (int)Math.Round(Android.Util.TypedValue.ApplyDimension(
            Android.Util.ComplexUnitType.Sp, (float)style.LineHeight, text.Resources!.DisplayMetrics)));
    }

    /// <summary>
    /// Gives a text of Android the family Geist at <paramref name="weight"/> with the tabular figures, keeping its size
    /// </summary>
    /// <param name="text">The text</param>
    /// <param name="weight">The weight</param>
    public static void ApplyFamily(TextView text, int weight)
    {
        text.Typeface = LuxFonts.Get(LuxFontFamily.Sans, weight);
        text.FontFeatureSettings = TABULAR_FIGURES;
    }

    #endregion
}
