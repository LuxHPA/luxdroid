namespace LuxDroid.Pages.Settings;

/// <summary>
/// A value of a dropdown with its label
/// </summary>
/// <param name="Value">The value</param>
/// <param name="Label">The label</param>
/// <typeparam name="T">The type of the value</typeparam>
public sealed record Choice<T>(T Value, string Label);

/// <summary>
/// The look shared by the controls of the settings, in the Material 3 tones of the theme
/// </summary>
public static class FormLook
{
    /// <summary>
    /// A secondary text, under a title
    /// </summary>
    /// <param name="text">The text</param>
    /// <returns>The label</returns>
    public static Label Secondary(string? text = null) =>
        new Label { Text = text }.Typed(TypeRole.BodyMedium).Themed(Label.TextColorProperty, Palette.OnSurfaceVariant);

    /// <summary>
    /// A title of a row
    /// </summary>
    /// <param name="text">The text</param>
    /// <returns>The label</returns>
    public static Label Title(string? text = null) =>
        new Label { Text = text }.Typed(TypeRole.BodyLarge).Themed(Label.TextColorProperty, Palette.OnSurface);

    /// <summary>
    /// The header of a group of rows, at the left edge of the fields of its page
    /// </summary>
    /// <param name="text">The text</param>
    /// <returns>The label</returns>
    public static Label Group(string text) =>
        new Label { Text = text, Margin = new Thickness(0, 20, 0, 4) }.Typed(TypeRole.TitleSmall).Themed(Label.TextColorProperty, Palette.Primary);
}

/// <summary>
/// A field of Android in the Material 3 theme, with its label above and its error below
/// </summary>
public abstract class FormField : VerticalStackLayout
{
    #region Class fields

    /// <summary>
    /// The error under the input, hidden while there is none
    /// </summary>
    private readonly Label _error = new Label { IsVisible = false }.Typed(TypeRole.BodySmall).Themed(Label.TextColorProperty, Palette.Error);

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the field around <paramref name="input"/>
    /// </summary>
    /// <param name="label">The label</param>
    /// <param name="input">The input</param>
    protected FormField(string label, View input)
    {
        this.Spacing = 4;
        this.Children.Add(FormLook.Secondary(label));
        this.Children.Add(input);
        this.Children.Add(this._error);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The error the field shows; null for none
    /// </summary>
    public string? Error
    {
        get { return this._error.IsVisible ? this._error.Text : null; }
        set
        {
            this._error.Text = value;
            this._error.IsVisible = value is not null;
        }
    }

    #endregion
}

/// <summary>
/// A text field
/// </summary>
public sealed class TextField : FormField
{
    #region Constructor

    /// <summary>
    /// Creates the field
    /// </summary>
    /// <param name="label">The label</param>
    /// <param name="text">The text it starts with</param>
    /// <param name="keyboard">The keyboard</param>
    /// <param name="password">Whether the text is hidden</param>
    public TextField(string label, string? text, Keyboard? keyboard = null, bool password = false)
        : this(new Entry
        {
            Text = text, Keyboard = keyboard ?? Keyboard.Plain, IsPassword = password, IsSpellCheckEnabled = false, IsTextPredictionEnabled = false,
        }, label)
    {
    }

    /// <summary>
    /// Creates the field around <paramref name="entry"/>
    /// </summary>
    /// <param name="entry">The entry</param>
    /// <param name="label">The label</param>
    private TextField(Entry entry, string label) : base(label, entry)
    {
        this.Entry = entry;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The entry
    /// </summary>
    public Entry Entry { get; }

    /// <summary>
    /// The text, trimmed; empty for none
    /// </summary>
    public string Text => this.Entry.Text?.Trim() ?? string.Empty;

    #endregion
}

/// <summary>
/// An exposed dropdown
/// </summary>
/// <typeparam name="T">The type of the values</typeparam>
public sealed class ChoiceField<T> : FormField
{
    #region Class fields

    /// <summary>
    /// The picker with the labels of the values
    /// </summary>
    private readonly Picker _picker;

    /// <summary>
    /// The values listed, in the order of the picker
    /// </summary>
    private IReadOnlyList<Choice<T>> _choices;

    /// <summary>
    /// Set while the values are listed again, when a change of the picked index is not the user's
    /// </summary>
    private bool _filling;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the dropdown
    /// </summary>
    /// <param name="label">The label</param>
    /// <param name="choices">The values</param>
    /// <param name="value">The value it starts with</param>
    public ChoiceField(string label, IReadOnlyList<Choice<T>> choices, T value)
        : this(new Picker { Title = label }, label, choices)
    {
        this.Fill(choices, value);
        this._picker.SelectedIndexChanged += (_, _) =>
        {
            if (!this._filling)
                this.Changed?.Invoke();
        };
    }

    /// <summary>
    /// Creates the dropdown around <paramref name="picker"/>
    /// </summary>
    /// <param name="picker">The picker</param>
    /// <param name="label">The label</param>
    /// <param name="choices">The values</param>
    private ChoiceField(Picker picker, string label, IReadOnlyList<Choice<T>> choices) : base(label, picker)
    {
        this._picker = picker;
        this._choices = choices;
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
    /// Lists <paramref name="values"/> with <paramref name="value"/> picked, when among them
    /// </summary>
    /// <param name="values">The values</param>
    /// <param name="value">The value picked</param>
    public void Fill(IReadOnlyList<Choice<T>> values, T value)
    {
        List<string> labels = new List<string>(values.Count);
        int picked = -1;
        for (int index = 0; index < values.Count; index++)
        {
            labels.Add(values[index].Label);
            if (picked < 0 && EqualityComparer<T>.Default.Equals(values[index].Value, value))
                picked = index;
        }

        this._filling = true;
        this._choices = values;
        this._picker.ItemsSource = labels;
        this._picker.SelectedIndex = picked;
        this._filling = false;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The value picked; the default of <typeparamref name="T"/> while none is
    /// </summary>
    public T Value => this._picker.SelectedIndex >= 0 ? this._choices[this._picker.SelectedIndex].Value : default!;

    /// <summary>
    /// Whether a value is picked
    /// </summary>
    public bool Picked => this._picker.SelectedIndex >= 0;

    #endregion
}

/// <summary>
/// A switch with its label, the whole row toggling it
/// </summary>
public sealed class SwitchField : Grid
{
    #region Class fields

    /// <summary>
    /// The label, dimmed while the switch is disabled
    /// </summary>
    private readonly Label _label;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the switch
    /// </summary>
    /// <param name="text">The label</param>
    /// <param name="on">Whether it starts on</param>
    public SwitchField(string text, bool on)
    {
        this.ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)];
        this.ColumnSpacing = 12;
        this.MinimumHeightRequest = 48;
        this._label = FormLook.Title(text);
        this._label.VerticalOptions = LayoutOptions.Center;
        this.Switch = new Switch { IsToggled = on, VerticalOptions = LayoutOptions.Center };
        this.Add(this._label);
        this.Add(this.Switch, 1);
        Ripple.OnTap(this, () =>
        {
            if (this.Switch.IsEnabled)
                this.Switch.IsToggled = !this.Switch.IsToggled;
        });
    }

    #endregion

    #region Properties

    /// <summary>
    /// The switch
    /// </summary>
    public Switch Switch { get; }

    /// <summary>
    /// Whether it is on
    /// </summary>
    public bool On => this.Switch.IsToggled;

    /// <summary>
    /// Whether the user can toggle it
    /// </summary>
    public bool Enabled
    {
        set
        {
            this.Switch.IsEnabled = value;
            this._label.Opacity = value ? 1 : DisabledFade.OPACITY;
        }
    }

    #endregion
}

/// <summary>
/// A row of a list of the settings: a title with its value under it, which opens its page, with an optional
/// control at the end
/// </summary>
public sealed class SettingsRow : Grid
{
    #region Class fields

    /// <summary>
    /// The value under the title, hidden while there is none
    /// </summary>
    private readonly Label _value;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the row
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="open">What a tap does</param>
    /// <param name="end">The control at the end, if any</param>
    public SettingsRow(string title, Func<Task> open, View? end = null)
    {
        this.ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)];
        this.Padding = new Thickness(16, 12);
        this.MinimumHeightRequest = 56;
        this._value = FormLook.Secondary();
        this._value.IsVisible = false;
        this.Add(new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { FormLook.Title(title), this._value } });
        if (end is not null)
        {
            end.VerticalOptions = LayoutOptions.Center;
            this.Add(end, 1);
        }
        Ripple.OnTap(this, () => _ = open());
    }

    #endregion

    #region Properties

    /// <summary>
    /// The value under the title; null hides it
    /// </summary>
    public string? Value
    {
        set
        {
            this._value.Text = value;
            this._value.IsVisible = value is not null;
        }
    }

    #endregion
}
