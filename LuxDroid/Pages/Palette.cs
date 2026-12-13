namespace LuxDroid.Pages;

/// <summary>
/// A colour of the app in the light and in the dark theme
/// </summary>
/// <param name="Light">The colour in the light theme</param>
/// <param name="Dark">The colour in the dark theme</param>
public readonly record struct ThemeColor(Color Light, Color Dark);

/// <summary>
/// The Material 3 colours of the native pages, on the teal of the app, in the light and in the dark theme
/// </summary>
public static class Palette
{
    #region Static fields

    /// <summary>
    /// The teal of the app
    /// </summary>
    public static readonly ThemeColor Primary = new ThemeColor(Color.FromArgb("#0f7572"), Color.FromArgb("#61a4a1"));

    /// <summary>
    /// Text and icons on <see cref="Primary"/>
    /// </summary>
    public static readonly ThemeColor OnPrimary = new ThemeColor(Colors.White, Color.FromArgb("#003735"));

    /// <summary>
    /// The background of the pages
    /// </summary>
    public static readonly ThemeColor Surface = new ThemeColor(Color.FromArgb("#f4fbf9"), Color.FromArgb("#0e1514"));

    /// <summary>
    /// The fill of bars, fields and sheets
    /// </summary>
    public static readonly ThemeColor SurfaceContainer = new ThemeColor(Color.FromArgb("#e9efed"), Color.FromArgb("#1a2120"));

    /// <summary>
    /// The fill of the search bar, of chips and of empty images
    /// </summary>
    public static readonly ThemeColor SurfaceContainerHigh = new ThemeColor(Color.FromArgb("#dde4e2"), Color.FromArgb("#252b2a"));

    /// <summary>
    /// Text and icons
    /// </summary>
    public static readonly ThemeColor OnSurface = new ThemeColor(Color.FromArgb("#171d1c"), Color.FromArgb("#dee4e2"));

    /// <summary>
    /// Secondary text and icons
    /// </summary>
    public static readonly ThemeColor OnSurfaceVariant = new ThemeColor(Color.FromArgb("#3f4948"), Color.FromArgb("#bec9c7"));

    /// <summary>
    /// Lines and dividers
    /// </summary>
    public static readonly ThemeColor Outline = new ThemeColor(Color.FromArgb("#bec9c7"), Color.FromArgb("#3f4948"));

    /// <summary>
    /// The highlight of the current item
    /// </summary>
    public static readonly ThemeColor SecondaryContainer = new ThemeColor(Color.FromArgb("#cce8e5"), Color.FromArgb("#324b49"));

    /// <summary>
    /// Errors, clipping and underruns
    /// </summary>
    public static readonly ThemeColor Error = new ThemeColor(Color.FromArgb("#ba1a1a"), Color.FromArgb("#ffb4ab"));

    /// <summary>
    /// The dot of a reconnection
    /// </summary>
    public static readonly Color Warning = Color.FromArgb("#e0a800");

    /// <summary>
    /// The dot of a player that plays
    /// </summary>
    public static readonly Color Good = Color.FromArgb("#2e9e5b");

    #endregion

    #region Public methods

    /// <summary>
    /// Gives <paramref name="property"/> of <paramref name="target"/> the colour of the theme in use
    /// </summary>
    /// <param name="target">The element</param>
    /// <param name="property">The colour property</param>
    /// <param name="color">The colour in the two themes</param>
    /// <typeparam name="T">The element</typeparam>
    /// <returns><paramref name="target"/></returns>
    public static T Themed<T>(this T target, BindableProperty property, ThemeColor color)
        where T : BindableObject
    {
        target.SetAppThemeColor(property, color.Light, color.Dark);
        return target;
    }

    /// <summary>
    /// The colour of the theme in use
    /// </summary>
    /// <param name="color">The colour in the two themes</param>
    /// <returns>The colour</returns>
    public static Color Current(ThemeColor color)
    {
        return Application.Current?.RequestedTheme == AppTheme.Dark ? color.Dark : color.Light;
    }

    #endregion
}
