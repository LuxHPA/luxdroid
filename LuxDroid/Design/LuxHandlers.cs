using Android.Widget;
using Microsoft.Maui.Handlers;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// The look of the controls of MAUI in every page, set once for the app: a control used in a new page takes it without
/// code of its own. The mappings run after those of MAUI on the same property, so a later change of size or of
/// attributes, which MAUI maps again, keeps it.
/// </summary>
public static class LuxHandlers
{
    #region Constants

    /// <summary>
    /// The weight of a bold text of MAUI
    /// </summary>
    private const int BOLD = 600;

    #endregion

    #region Public methods

    /// <summary>
    /// Adds the mappings of the look to the handlers of MAUI
    /// </summary>
    public static void Register()
    {
        LabelHandler.Mapper.AppendToMapping(nameof(ILabel.Font), (handler, label) =>
        {
            if (label is BindableObject element && Typography.StyleOf(element) is LuxTypeStyle style)
                Typography.Apply(handler.PlatformView, style);
            else
                Type(handler.PlatformView, label, LuxType.Body);
        });
        ButtonHandler.Mapper.AppendToMapping(nameof(ITextButton.Font), (handler, button) =>
        {
            if (button is ITextButton text)
                Type(handler.PlatformView, text, LuxType.BodyStrong);
        });
        EntryHandler.Mapper.AppendToMapping(nameof(IEntry.Font), (handler, entry) => Type(handler.PlatformView, entry, LuxType.Body));
        EditorHandler.Mapper.AppendToMapping(nameof(IEditor.Font), (handler, editor) => Type(handler.PlatformView, editor, LuxType.Body));
        PickerHandler.Mapper.AppendToMapping(nameof(IPicker.Font), (handler, picker) => Type(handler.PlatformView, picker, LuxType.Body));
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Gives the text of a control without a token of its own the family of the app with the tabular figures: the size
    /// and the weight of <paramref name="fallback"/>, a size or a bold weight the control sets taking their place
    /// </summary>
    /// <param name="text">The text of Android</param>
    /// <param name="control">The control of MAUI</param>
    /// <param name="fallback">The token of the kind of control</param>
    private static void Type(TextView text, ITextStyle control, LuxTypeStyle fallback)
    {
        // Every control of MAUI shares the font size property of the label
        bool sized = control is BindableObject element && element.IsSet(Label.FontSizeProperty);

        Typography.ApplyFamily(text, (control.Font.Weight >= FontWeight.Bold) ? BOLD : fallback.Weight);
        if (!sized)
            text.SetTextSize(Android.Util.ComplexUnitType.Sp, (float)fallback.Size);
    }

    #endregion
}
