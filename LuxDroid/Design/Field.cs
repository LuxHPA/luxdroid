using Android.Content;
using Android.Text;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// A field of a form: its label in <c>text.2</c> above, the line 36 dp high that carries the value over the underline,
/// and its error in <c>error</c> under it, with the underline of the error. A disabled field fades.
/// </summary>
public abstract class Field : NativeView
{
    #region Class fields

    /// <summary>
    /// The label
    /// </summary>
    private readonly string _label;

    /// <summary>
    /// The error; null for none
    /// </summary>
    private string? _error;

    /// <summary>
    /// The line of Android, once built
    /// </summary>
    private FieldLine? _line;

    /// <summary>
    /// The error of Android, once built
    /// </summary>
    private TextView? _errorText;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the field
    /// </summary>
    /// <param name="label">The label</param>
    protected Field(string label)
    {
        this._label = label;
        DisabledFade.Apply(this);
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Context android = context.Context!;
        WideLayout column = new WideLayout(android, Orientation.Vertical);
        TextView label = new TextView(android) { Text = this._label };

        Typography.Apply(label, LuxType.Caption);
        label.SetTextColor(Natives.Native(Palette.Text2));
        label.SetMaxLines(1);
        label.Ellipsize = TextUtils.TruncateAt.End;
        column.AddView(label);

        this._line = new FieldLine(android);
        this.Compose(android, this._line);
        column.AddView(this._line, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, android.Px(LuxSizes.FieldHeight)) { TopMargin = android.Px(LuxSizes.FieldLabelGap) });

        this._errorText = new TextView(android);
        Typography.Apply(this._errorText, LuxType.Caption);
        this._errorText.SetTextColor(Natives.Native(Palette.Error));
        column.AddView(this._errorText, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = android.Px(LuxSizes.FieldLabelGap) });
        this.ShowError();
        return column;
    }

    #endregion

    #region Protected methods

    /// <summary>
    /// Puts the value in the line
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="line">The line</param>
    protected abstract void Compose(Context context, FieldLine line);

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the error, once built
    /// </summary>
    private void ShowError()
    {
        if (this._line is null)
            return;

        this._line.Failed = this._error is not null;
        this._errorText!.Text = this._error;
        this._errorText.Visibility = this._error is null ? ViewStates.Gone : ViewStates.Visible;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The error the field shows; null for none
    /// </summary>
    public string? Error
    {
        get { return this._error; }
        set
        {
            this._error = value;
            this.ShowError();
        }
    }

    #endregion

}

/// <summary>
/// A text field: the value in <c>type.body</c>, or <c>type.mono-lg</c> for a code, without a hint; a password hides its
/// characters
/// </summary>
public sealed class TextField : Field
{
    #region Class fields

    /// <summary>
    /// The keyboard
    /// </summary>
    private readonly Keyboard _keyboard;

    /// <summary>
    /// Whether the text is hidden
    /// </summary>
    private readonly bool _password;

    /// <summary>
    /// The text as typed
    /// </summary>
    private string _value;

    /// <summary>
    /// The input of Android, once built
    /// </summary>
    private EditText? _input;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the field
    /// </summary>
    /// <param name="label">The label</param>
    /// <param name="text">The text it starts with</param>
    /// <param name="keyboard">The keyboard</param>
    /// <param name="password">Whether the text is hidden</param>
    public TextField(string label, string? text, Keyboard? keyboard = null, bool password = false)
        : base(label)
    {
        this._value = text ?? string.Empty;
        this._keyboard = keyboard ?? Keyboard.Plain;
        this._password = password;
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised when the user confirms the text with the key of the keyboard; a field with a handler when it is built
    /// shows that key as Done
    /// </summary>
    public event Action? Submitted;

    #endregion

    #region Public methods

    /// <summary>
    /// Gives the field the focus at the end of its text, with the keyboard open
    /// </summary>
    public void StartTyping()
    {
        if (this._input is null || !this._input.RequestFocus())
            return;
        this._input.SetSelection(this._input.Text?.Length ?? 0);
        ((InputMethodManager)this._input.Context!.GetSystemService(Context.InputMethodService)!).ShowSoftInput(this._input, ShowFlags.Implicit);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void Compose(Context context, FieldLine line)
    {
        EditText input = new EditText(context);

        // The type of the input comes first: a password one sets a typeface of its own
        input.InputType = this._password
            ? InputTypes.ClassText | InputTypes.TextVariationPassword
            : this._keyboard == Keyboard.Numeric
                ? InputTypes.ClassNumber | InputTypes.NumberFlagDecimal | InputTypes.NumberFlagSigned
                : this._keyboard == Keyboard.Url
                    ? InputTypes.ClassText | InputTypes.TextVariationUri
                    : InputTypes.ClassText | InputTypes.TextFlagNoSuggestions;
        line.Hold(input, this.Mono ? LuxType.MonoLg : LuxType.Body);

        // A single line sets a transformation of its own, and the password hides its characters with its own
        if (this._password)
            input.TransformationMethod = Android.Text.Method.PasswordTransformationMethod.Instance;
        input.Text = this._value;
        input.AfterTextChanged += (_, _) => this._value = input.Text ?? string.Empty;
        if (this.Submitted is not null)
        {
            input.ImeOptions = ImeAction.Done;
            input.EditorAction += (_, action) =>
            {
                action.Handled = true;
                this.Submitted?.Invoke();
            };
        }
        line.AddView(input, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        this._input = input;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The text as typed
    /// </summary>
    public string Value
    {
        get { return this._value; }
        set
        {
            this._value = value;
            if (this._input is not null)
                this._input.Text = value;
        }
    }

    /// <summary>
    /// The text, trimmed; empty for none
    /// </summary>
    public string Text => this._value.Trim();

    /// <summary>
    /// Whether the value is a code, in <c>type.mono-lg</c>
    /// </summary>
    public bool Mono { get; init; }

    #endregion
}

/// <summary>
/// A value of a select with its label
/// </summary>
/// <param name="Value">The value</param>
/// <param name="Label">The label</param>
/// <typeparam name="T">The type of the value</typeparam>
public sealed record Choice<T>(T Value, string Label);

/// <summary>
/// A select: the label of the value picked, with <c>chevron-down</c> at the end; a tap opens the
/// <see cref="DropdownMenu"/> of the values under the field, or above it when there is no room below
/// </summary>
/// <typeparam name="T">The type of the values</typeparam>
public sealed class Select<T> : Field
{
    #region Class fields

    /// <summary>
    /// The values listed
    /// </summary>
    private IReadOnlyList<Choice<T>> _choices = [];

    /// <summary>
    /// The index of the value picked; -1 for none
    /// </summary>
    private int _picked = -1;

    /// <summary>
    /// The label of the value picked, once built
    /// </summary>
    private TextView? _value;

    /// <summary>
    /// The menu open; null for none
    /// </summary>
    private DropdownMenu? _menu;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the select
    /// </summary>
    /// <param name="label">The label</param>
    /// <param name="choices">The values</param>
    /// <param name="value">The value it starts with</param>
    public Select(string label, IReadOnlyList<Choice<T>> choices, T value)
        : base(label)
    {
        this.Fill(choices, value);
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised when the user picks another value
    /// </summary>
    public event Action? Changed;

    #endregion

    #region Public methods

    /// <summary>
    /// Lists <paramref name="values"/> with <paramref name="value"/> picked, when among them; a menu open closes
    /// </summary>
    /// <param name="values">The values</param>
    /// <param name="value">The value picked</param>
    public void Fill(IReadOnlyList<Choice<T>> values, T value)
    {
        this._menu?.Dismiss();
        this._choices = values;
        this._picked = -1;
        for (int index = 0; index < values.Count && this._picked < 0; index++)
        {
            if (EqualityComparer<T>.Default.Equals(values[index].Value, value))
                this._picked = index;
        }
        this.ShowValue();
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void Compose(Context context, FieldLine line)
    {
        ImageView chevron = new ImageView(context);
        int icon = context.Px(LuxSizes.IconField);

        this._value = new TextView(context) { Ellipsize = TextUtils.TruncateAt.End };
        this._value.SetMaxLines(1);
        Typography.Apply(this._value, LuxType.Body);
        this._value.SetTextColor(Natives.Native(Palette.Text1));
        line.AddView(this._value, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        chevron.Show(LuxIcons.Choice, Palette.Text2);
        line.AddView(chevron, new LinearLayout.LayoutParams(icon, icon));
        line.Clickable = true;
        line.Focusable = true;
        line.Click += (_, _) => this.Open(line);
        line.ViewDetachedFromWindow += (_, _) => this._menu?.Dismiss();
        this.ShowValue();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the label of the value picked, once built
    /// </summary>
    private void ShowValue()
    {
        if (this._value is null)
            return;

        this._value.Text = this._picked >= 0 ? this._choices[this._picked].Label : null;
        this._value.ContentDescription = this._value.Text;
    }

    /// <summary>
    /// Opens the menu of the values from <paramref name="line"/>, lit while it is open
    /// </summary>
    /// <param name="line">The line of the field</param>
    private void Open(FieldLine line)
    {
        if (this._menu is not null || this._choices.Count == 0)
            return;

        line.Lit = true;
        this._menu = DropdownMenu.Show(line, [.. this._choices.Select(choice => choice.Label)], this._picked, picked =>
        {
            if (picked == this._picked)
                return;
            this._picked = picked;
            this.ShowValue();
            this.Changed?.Invoke();
        }, () =>
        {
            this._menu = null;
            line.Lit = false;
        });
    }

    #endregion

    #region Properties

    /// <summary>
    /// The value picked; the default of <typeparamref name="T"/> while none is
    /// </summary>
    public T Value => this._picked >= 0 ? this._choices[this._picked].Value : default!;

    /// <summary>
    /// Whether a value is picked
    /// </summary>
    public bool Picked => this._picked >= 0;

    #endregion
}
