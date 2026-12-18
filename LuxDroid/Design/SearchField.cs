// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;
using LuxDroid.Localization;
using Microsoft.Extensions.Localization;

namespace LuxDroid.Design;

/// <summary>
/// The search field, 48 dp high on the underline of a field: <c>search</c> at the start, the text in
/// <c>type.title</c>, and <c>x</c> that empties it while it has the focus and text. The search starts after a short
/// pause in the typing, or at once with the key of the keyboard.
/// </summary>
public sealed class SearchField : NativeView
{
    #region Constants

    /// <summary>
    /// The side of the magnifier
    /// </summary>
    private const double MAGNIFIER = 20;

    #endregion

    #region Static fields

    /// <summary>
    /// The pause in the typing after which the search starts
    /// </summary>
    private static readonly TimeSpan s_pause = TimeSpan.FromMilliseconds(400);

    #endregion

    #region Class fields

    /// <summary>
    /// Runs the search, or goes back to the list without it when the field is empty
    /// </summary>
    private readonly Action _search;

    /// <summary>
    /// The text of the empty field
    /// </summary>
    private readonly string _hint;

    /// <summary>
    /// The text in the field
    /// </summary>
    private string _text = string.Empty;

    /// <summary>
    /// Stops the pause after the last key typed
    /// </summary>
    private CancellationTokenSource _typing = new CancellationTokenSource();

    /// <summary>
    /// The input of Android, once built
    /// </summary>
    private EditText? _input;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the field
    /// </summary>
    /// <param name="hint">The text of the empty field</param>
    /// <param name="search">Runs the search, or goes back to the list without it when the field is empty</param>
    public SearchField(string hint, Action search)
    {
        this._hint = hint;
        this._search = search;
        this.HeightRequest = LuxSizes.SearchFieldHeight;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Puts the cursor in the field and opens the keyboard, or closes the keyboard and takes the cursor away
    /// </summary>
    /// <param name="editing">The field is being written in</param>
    public void Edit(bool editing)
    {
        InputMethodManager keyboard;

        if (this._input is null)
            return;
        keyboard = (InputMethodManager)this._input.Context!.GetSystemService(Context.InputMethodService)!;
        if (editing)
        {
            this._input.RequestFocus();
            keyboard.ShowSoftInput(this._input, ShowFlags.Implicit);
        }
        else
        {
            this._input.ClearFocus();
            keyboard.HideSoftInputFromWindow(this._input.WindowToken, HideSoftInputFlags.None);
        }
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Context android = context.Context!;
        FieldLine line = new FieldLine(android);
        ImageView magnifier = new ImageView(android);
        EditText input = new EditText(android) { Hint = this._hint, ImeOptions = ImeAction.Search };
        Android.Widget.ImageButton clear = android.IconButton(LuxIcons.Clear, IPlatformApplication.Current!.Services.GetRequiredService<IStringLocalizer<AppTexts>>()["common.clear"], () => input.Text = string.Empty);
        int touch = android.Px(LuxSizes.TouchMin);

        magnifier.Show(LuxIcons.Search, Palette.Text2);
        line.AddView(magnifier, new LinearLayout.LayoutParams(android.Px(MAGNIFIER), android.Px(MAGNIFIER)) { MarginEnd = android.Px(LuxSpace.Space12) });

        input.InputType = Android.Text.InputTypes.ClassText;
        line.Hold(input, LuxType.Title);
        input.Text = this._text;
        input.AfterTextChanged += async (_, _) =>
        {
            CancellationToken token;

            this._text = input.Text ?? string.Empty;
            clear.Visibility = input.HasFocus && !string.IsNullOrEmpty(this._text) ? ViewStates.Visible : ViewStates.Gone;
            this._typing.Cancel();
            this._typing = new CancellationTokenSource();
            token = this._typing.Token;
            try
            {
                await Task.Delay(s_pause, token);
            }
            catch (TaskCanceledException)
            {
                return;
            }
            this._search();
        };
        input.EditorAction += (_, action) =>
        {
            this._typing.Cancel();
            ((InputMethodManager)android.GetSystemService(Context.InputMethodService)!).HideSoftInputFromWindow(input.WindowToken, HideSoftInputFlags.None);
            this._search();
            action.Handled = true;
        };
        input.FocusChange += (_, _) => clear.Visibility = input.HasFocus && !string.IsNullOrEmpty(this._text) ? ViewStates.Visible : ViewStates.Gone;
        line.AddView(input, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));

        clear.Visibility = ViewStates.Gone;
        line.AddView(clear, new LinearLayout.LayoutParams(touch, touch));

        this._input = input;
        return line;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The text in the field
    /// </summary>
    public string Text
    {
        get { return this._text; }
        set
        {
            this._text = value;
            if (this._input is not null)
                this._input.Text = value;
        }
    }

    #endregion
}
