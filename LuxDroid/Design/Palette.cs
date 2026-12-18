// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// A colour of the app in the light and in the dark theme
/// </summary>
/// <param name="Light">The colour in the light theme</param>
/// <param name="Dark">The colour in the dark theme</param>
public readonly record struct ThemeColor(Color Light, Color Dark)
{
    #region Public methods

    /// <summary>
    /// The colour of a token of the design system
    /// </summary>
    /// <param name="token">The token</param>
    /// <returns>The colour in the two themes</returns>
    public static ThemeColor Of(LuxColor token)
    {
        return new ThemeColor(Color.FromUint(token.Light), Color.FromUint(token.Dark));
    }

    /// <summary>
    /// The colour with <paramref name="alpha"/> of its own opacity in both themes
    /// </summary>
    /// <param name="alpha">The share of the opacity kept, from 0 to 1</param>
    /// <returns>The colour in the two themes</returns>
    public ThemeColor Faded(float alpha)
    {
        return new ThemeColor(this.Light.WithAlpha(this.Light.Alpha * alpha), this.Dark.WithAlpha(this.Dark.Alpha * alpha));
    }

    #endregion
}

/// <summary>
/// The colours of the design system in the app, in the light and in the dark theme, by the names of the design system
/// </summary>
public static class Palette
{
    #region Static fields

    /// <summary>
    /// <c>surface.bg</c>: the background of a page
    /// </summary>
    public static readonly ThemeColor SurfaceBg = ThemeColor.Of(LuxColors.SurfaceBg);

    /// <summary>
    /// <c>surface.1</c>: sheets, dialogs, menus, cards and bars
    /// </summary>
    public static readonly ThemeColor Surface1 = ThemeColor.Of(LuxColors.Surface1);

    /// <summary>
    /// <c>surface.2</c>: cover placeholders and keys; text on it is only <see cref="Text1"/> or <see cref="Text2"/>
    /// </summary>
    public static readonly ThemeColor Surface2 = ThemeColor.Of(LuxColors.Surface2);

    /// <summary>
    /// <c>rule</c>: hairlines and the ring of raised surfaces
    /// </summary>
    public static readonly ThemeColor Rule = ThemeColor.Of(LuxColors.Rule);

    /// <summary>
    /// <c>text.1</c>: main text and icons
    /// </summary>
    public static readonly ThemeColor Text1 = ThemeColor.Of(LuxColors.Text1);

    /// <summary>
    /// <c>text.2</c>: secondary text and icons
    /// </summary>
    public static readonly ThemeColor Text2 = ThemeColor.Of(LuxColors.Text2);

    /// <summary>
    /// <c>text.3</c>: tertiary text
    /// </summary>
    public static readonly ThemeColor Text3 = ThemeColor.Of(LuxColors.Text3);

    /// <summary>
    /// <c>line</c>: outlines of controls, tracks and nodes that are off
    /// </summary>
    public static readonly ThemeColor Line = ThemeColor.Of(LuxColors.Line);

    /// <summary>
    /// <c>ribbon.1</c>: the top of the ribbon and the start of the snackbar
    /// </summary>
    public static readonly ThemeColor Ribbon1 = ThemeColor.Of(LuxColors.Ribbon1);

    /// <summary>
    /// <c>ribbon.2</c>: the middle of the ribbon and the end of the snackbar
    /// </summary>
    public static readonly ThemeColor Ribbon2 = ThemeColor.Of(LuxColors.Ribbon2);

    /// <summary>
    /// <c>ribbon.3</c>: the bottom of the ribbon
    /// </summary>
    public static readonly ThemeColor Ribbon3 = ThemeColor.Of(LuxColors.Ribbon3);

    /// <summary>
    /// <c>on-ribbon</c>: icons and text on the ribbon
    /// </summary>
    public static readonly ThemeColor OnRibbon = ThemeColor.Of(LuxColors.OnRibbon);

    /// <summary>
    /// <c>accent</c>, the pine teal: light, active, focus, primary button
    /// </summary>
    public static readonly ThemeColor Accent = ThemeColor.Of(LuxColors.Accent);

    /// <summary>
    /// <c>on-accent</c>: text and icons on <see cref="Accent"/>
    /// </summary>
    public static readonly ThemeColor OnAccent = ThemeColor.Of(LuxColors.OnAccent);

    /// <summary>
    /// <c>error</c>: errors, destructive actions, clipping and underruns
    /// </summary>
    public static readonly ThemeColor Error = ThemeColor.Of(LuxColors.Error);

    /// <summary>
    /// <c>on-error</c>: text on <see cref="Error"/>
    /// </summary>
    public static readonly ThemeColor OnError = ThemeColor.Of(LuxColors.OnError);

    /// <summary>
    /// <c>warning</c>: reconnection and warnings
    /// </summary>
    public static readonly ThemeColor Warning = ThemeColor.Of(LuxColors.Warning);

    /// <summary>
    /// <c>good</c>: a player that plays
    /// </summary>
    public static readonly ThemeColor Good = ThemeColor.Of(LuxColors.Good);

    /// <summary>
    /// <c>scrim</c>: the veil behind sheets and dialogs
    /// </summary>
    public static readonly ThemeColor Scrim = ThemeColor.Of(LuxColors.Scrim);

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
