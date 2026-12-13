namespace LuxDroid.Pages;

/// <summary>
/// The roles of the type scale of Material 3 the pages use
/// </summary>
public enum TypeRole
{
    /// <summary>
    /// 24 sp: the title of the track playing and of an item opened
    /// </summary>
    HeadlineSmall,

    /// <summary>
    /// 22 sp: the title of a top app bar
    /// </summary>
    TitleLarge,

    /// <summary>
    /// 16 sp medium: the title of a sheet
    /// </summary>
    TitleMedium,

    /// <summary>
    /// 14 sp medium: the header of a group of rows and the title of the bar of the track
    /// </summary>
    TitleSmall,

    /// <summary>
    /// 16 sp: the title of a row and the text of a message
    /// </summary>
    BodyLarge,

    /// <summary>
    /// 14 sp: the line under the title of a row
    /// </summary>
    BodyMedium,

    /// <summary>
    /// 12 sp: small text, as the error of a field
    /// </summary>
    BodySmall,

    /// <summary>
    /// 14 sp medium: the text of a control
    /// </summary>
    LabelLarge,

    /// <summary>
    /// 12 sp medium: a small value next to a control
    /// </summary>
    LabelMedium,

    /// <summary>
    /// 11 sp medium: the text at the end of a row
    /// </summary>
    LabelSmall,
}

/// <summary>
/// The type scale of Material 3: the size and the weight of each role
/// </summary>
public static class Typography
{
    #region Constants

    /// <summary>
    /// The medium weight of the font of Android
    /// </summary>
    private const string MEDIUM = "sans-serif-medium";

    #endregion

    #region Public methods

    /// <summary>
    /// Gives <paramref name="label"/> the size and the weight of <paramref name="role"/>
    /// </summary>
    /// <param name="label">The label</param>
    /// <param name="role">The role</param>
    /// <returns><paramref name="label"/></returns>
    public static Label Typed(this Label label, TypeRole role)
    {
        switch (role)
        {
            case TypeRole.HeadlineSmall:
                label.FontSize = 24;
                break;
            case TypeRole.TitleLarge:
                label.FontSize = 22;
                break;
            case TypeRole.TitleMedium:
            case TypeRole.BodyLarge:
                label.FontSize = 16;
                break;
            case TypeRole.TitleSmall:
            case TypeRole.BodyMedium:
            case TypeRole.LabelLarge:
                label.FontSize = 14;
                break;
            case TypeRole.BodySmall:
            case TypeRole.LabelMedium:
                label.FontSize = 12;
                break;
            default:
                label.FontSize = 11;
                break;
        }
        label.FontAttributes = FontAttributes.None;
        switch (role)
        {
            case TypeRole.TitleMedium:
            case TypeRole.TitleSmall:
            case TypeRole.LabelLarge:
            case TypeRole.LabelMedium:
            case TypeRole.LabelSmall:
                label.FontFamily = MEDIUM;
                break;
            default:
                label.FontFamily = null;
                break;
        }
        return label;
    }

    #endregion
}
