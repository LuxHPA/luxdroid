using Android.Content;
using Android.Text;
using Android.Views;
using Android.Widget;
using Microsoft.Maui.Layouts;
using Microsoft.Maui.Platform;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;
using Layout = Microsoft.Maui.Controls.Layout;
using View = Microsoft.Maui.Controls.View;

namespace LuxDroid.Design;

/// <summary>
/// The column of the fields of a form, within the margins of the page: the fields stand 18 dp apart, a group header
/// keeps its own room above and below it, and a hidden field leaves no room
/// </summary>
public sealed class FormColumn : Layout
{
    #region Constants

    /// <summary>
    /// The distance between two fields, and between two fields side by side
    /// </summary>
    public const double FIELD_GAP = 18;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the column
    /// </summary>
    public FormColumn()
    {
        this.Padding = new Thickness(0, LuxSpace.Space16);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override ILayoutManager CreateLayoutManager()
    {
        return new ColumnManager(this);
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// Stacks the fields shown, with the distance of the form between two of them
    /// </summary>
    /// <param name="column">The column</param>
    private sealed class ColumnManager(FormColumn column) : ILayoutManager
    {
        #region Public methods

        /// <inheritdoc />
        public Size Measure(double widthConstraint, double heightConstraint)
        {
            Thickness padding = column.Padding;
            double width = widthConstraint - padding.HorizontalThickness;
            double height = padding.VerticalThickness;
            double widest = 0;
            IView? previous = null;

            for (int index = 0; index < column.Count; index++)
            {
                IView child = column[index];
                Size size;

                if (child.Visibility == Visibility.Collapsed)
                    continue;
                height += Gap(previous, child);
                size = child.Measure(width, double.PositiveInfinity);
                height += size.Height;
                widest = Math.Max(widest, size.Width);
                previous = child;
            }
            return new Size(double.IsInfinity(widthConstraint) ? widest + padding.HorizontalThickness : widthConstraint, height);
        }

        /// <inheritdoc />
        public Size ArrangeChildren(Rect bounds)
        {
            Thickness padding = column.Padding;
            double width = bounds.Width - padding.HorizontalThickness;
            double y = bounds.Top + padding.Top;
            IView? previous = null;

            for (int index = 0; index < column.Count; index++)
            {
                IView child = column[index];

                if (child.Visibility == Visibility.Collapsed)
                    continue;
                y += Gap(previous, child);
                child.Arrange(new Rect(bounds.Left + padding.Left, y, width, child.DesiredSize.Height));
                y += child.DesiredSize.Height;
                previous = child;
            }
            return new Size(bounds.Width, y + padding.Bottom - bounds.Top);
        }

        #endregion

        #region Private methods

        /// <summary>
        /// The distance before <paramref name="child"/>: none at the top and around a group header, which has its own
        /// </summary>
        /// <param name="previous">The field shown before; null for the first one</param>
        /// <param name="child">The field</param>
        /// <returns>The distance</returns>
        private static double Gap(IView? previous, IView child)
        {
            return previous is null || previous is GroupHeader || child is GroupHeader ? 0 : FIELD_GAP;
        }

        #endregion
    }

    #endregion
}

/// <summary>
/// The header of a group: <c>type.label</c> with 16 dp above and 4 below it
/// </summary>
public sealed class GroupHeader : Label
{
    #region Constructor

    /// <summary>
    /// Creates the header, at the start of the column it stands in
    /// </summary>
    /// <param name="text">The text</param>
    public GroupHeader(string text)
    {
        this.Text = text;
        this.Typed(LuxType.Label).Themed(TextColorProperty, Palette.Text2);
        this.Margin = new Thickness(0, LuxSpace.Space16, 0, LuxSpace.Space4);
    }

    #endregion
}

/// <summary>
/// A text of a page: <c>type.body</c> in <c>text.1</c>, or <c>type.secondary</c> in <c>text.2</c>; it wraps
/// </summary>
public sealed class TextBlock : Label
{
    #region Constructor

    /// <summary>
    /// Creates the text
    /// </summary>
    /// <param name="text">The text</param>
    /// <param name="secondary">Whether it is a secondary text</param>
    public TextBlock(string? text = null, bool secondary = false)
    {
        this.Text = text;
        this.Typed(secondary ? LuxType.Secondary : LuxType.Body).Themed(TextColorProperty, secondary ? Palette.Text2 : Palette.Text1);
    }

    #endregion
}

/// <summary>
/// Two short fields side by side, 18 dp apart, each half of the width
/// </summary>
public sealed class FieldPair : Grid
{
    #region Constructor

    /// <summary>
    /// Creates the pair
    /// </summary>
    /// <param name="start">The field at the start</param>
    /// <param name="end">The field at the end</param>
    public FieldPair(View start, View end)
    {
        this.ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)];
        this.ColumnSpacing = FormColumn.FIELD_GAP;
        this.Add(start, 0);
        this.Add(end, 1);
    }

    #endregion
}

/// <summary>
/// A row of buttons, 22 dp apart, their faces lined up with the edge of the column at the start, or at the end
/// </summary>
public sealed class ActionRow : HorizontalStackLayout
{
    #region Constants

    /// <summary>
    /// The distance between the faces of two buttons
    /// </summary>
    public const double GAP = 22;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the row
    /// </summary>
    /// <param name="buttons">The buttons, in order</param>
    public ActionRow(params View[] buttons)
    {
        this.Spacing = GAP - 2 * Button.RING_ROOM;
        this.Margin = new Thickness(-Button.RING_ROOM, 0);
        foreach (View button in buttons)
            this.Add(button);
    }

    #endregion

    #region Properties

    /// <summary>
    /// Whether the buttons stand at the end of the column
    /// </summary>
    public bool AtEnd
    {
        init { this.HorizontalOptions = value ? LayoutOptions.End : LayoutOptions.Start; }
    }

    #endregion
}

/// <summary>
/// The end of a form, 4 dp further from the last field: its button at the end, and at the start the message in
/// <c>error</c> while fields are not valid
/// </summary>
public sealed class SubmitRow : Grid
{
    #region Class fields

    /// <summary>
    /// The message about the fields not valid
    /// </summary>
    private readonly Label _message;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the row
    /// </summary>
    /// <param name="button">The button</param>
    public SubmitRow(Button button)
    {
        this.ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)];
        this.ColumnSpacing = LuxSpace.Space16;
        this.Margin = new Thickness(0, LuxSpace.Space4, 0, 0);
        this._message = new Label { IsVisible = false, VerticalOptions = LayoutOptions.Center }.Typed(LuxType.Caption).Themed(Label.TextColorProperty, Palette.Error);
        button.Margin = new Thickness(0, 0, -Button.RING_ROOM, 0);
        this.Add(this._message, 0);
        this.Add(button, 1);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The message about the fields not valid; null hides it
    /// </summary>
    public string? Message
    {
        set
        {
            this._message.Text = value;
            this._message.IsVisible = value is not null;
        }
    }

    #endregion
}

/// <summary>
/// A row that turns a choice on and off: the label in <c>type.body</c> at the start, wrapping, and the switch, or the
/// checkbox among many choices, at the end; the whole row toggles it. A disabled row fades.
/// </summary>
public sealed class ToggleRow : Grid
{
    #region Class fields

    /// <summary>
    /// The label, faded while the control is disabled
    /// </summary>
    private readonly Label _label;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the row
    /// </summary>
    /// <param name="text">The label</param>
    /// <param name="on">Whether it starts on</param>
    /// <param name="checkbox">Whether the control is a checkbox, for one choice among many</param>
    public ToggleRow(string text, bool on, bool checkbox = false)
    {
        this.ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)];
        this.ColumnSpacing = LuxSpace.Space16;
        this.MinimumHeightRequest = LuxSizes.RowSwitch;
        this._label = new Label { Text = text, VerticalOptions = LayoutOptions.Center }.Typed(LuxType.Body).Themed(Label.TextColorProperty, Palette.Text1);
        this.Control = checkbox ? new Checkbox() : new Switch();
        this.Control.IsToggled = on;
        this.Control.VerticalOptions = LayoutOptions.Center;
        this.Add(this._label);
        this.Add(this.Control, 1);
        LuxStates.OnTap(this, () =>
        {
            if (this.Control.IsEnabled)
                this.Control.IsToggled = !this.Control.IsToggled;
        });
    }

    #endregion

    #region Properties

    /// <summary>
    /// The switch or the checkbox
    /// </summary>
    public Toggle Control { get; }

    /// <summary>
    /// Whether it is on
    /// </summary>
    public bool On => this.Control.IsToggled;

    /// <summary>
    /// Whether the user can toggle it
    /// </summary>
    public bool Enabled
    {
        set
        {
            this.Control.IsEnabled = value;
            this._label.Opacity = value ? 1 : DisabledFade.OPACITY;
        }
    }

    #endregion
}

/// <summary>
/// What stands at the end of a <see cref="SettingsRow"/>
/// </summary>
public enum SettingsRowEnd
{
    /// <summary>
    /// <c>chevron-right</c>: the row opens a page
    /// </summary>
    Page,

    /// <summary>
    /// <c>external-link</c>: the row opens something outside the app
    /// </summary>
    Outside,

    /// <summary>
    /// Nothing: the row does something at once
    /// </summary>
    Nothing,
}

/// <summary>
/// A row of the settings, 56 dp high and without dividers: the title in <c>type.body</c>, its value under it in
/// <c>type.secondary</c> on one line, after a status dot while the value tells a wait, and at the end
/// <c>chevron-right</c>, <c>external-link</c>, a control of its own or nothing. The chosen row of a master, whose page
/// stands in the detail, has the thread of light under it.
/// </summary>
public sealed class SettingsRow : NativeView
{
    #region Class fields

    /// <summary>
    /// The title
    /// </summary>
    private readonly string _title;

    /// <summary>
    /// What a tap does; null for a row with a control of its own
    /// </summary>
    private readonly Func<Task>? _open;

    /// <summary>
    /// What stands at the end of a row without a control of its own
    /// </summary>
    private readonly SettingsRowEnd _end;

    /// <summary>
    /// The control at the end; null for none
    /// </summary>
    private readonly View? _control;

    /// <summary>
    /// The dot before the value
    /// </summary>
    private readonly StatusDot _dot = new StatusDot(StatusTone.Warning) { IsVisible = false };

    /// <summary>
    /// The value; null for none
    /// </summary>
    private string? _value;

    /// <summary>
    /// The value of Android, once built
    /// </summary>
    private TextView? _valueText;

    /// <summary>
    /// The row of Android, once built
    /// </summary>
    private ChosenLayout? _row;

    /// <summary>
    /// The row is the chosen one of a master
    /// </summary>
    private bool _chosen;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates a row that does something when tapped
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="open">What a tap does</param>
    /// <param name="end">What stands at the end</param>
    public SettingsRow(string title, Func<Task> open, SettingsRowEnd end = SettingsRowEnd.Page)
    {
        this._title = title;
        this._open = open;
        this._end = end;
        this.AddLogicalChild(this._dot);
        this.MinimumHeightRequest = LuxSizes.RowSetting;
    }

    /// <summary>
    /// Creates a row with a control of its own at the end, which the user works
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="control">The control</param>
    public SettingsRow(string title, View control)
    {
        this._title = title;
        this._end = SettingsRowEnd.Nothing;
        this._control = control;
        this.AddLogicalChild(this._dot);
        this.AddLogicalChild(control);
        this.MinimumHeightRequest = LuxSizes.RowSetting;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Context android = context.Context!;
        ChosenLayout row = new ChosenLayout(android) { Chosen = this._chosen };
        LinearLayout column = new LinearLayout(android) { Orientation = Orientation.Vertical };
        LinearLayout value = new LinearLayout(android) { Orientation = Orientation.Horizontal };
        TextView title = new TextView(android) { Text = this._title };
        int dot = android.Px(LuxShape.NodeSmallSide);
        int gap = android.Px(LuxSpace.Space12);

        LuxPaint.Glowing(row);
        row.SetMinimumHeight(android.Px(LuxSizes.RowSetting));
        row.SetGravity(GravityFlags.CenterVertical);
        row.SetPadding(0, android.Px(LuxSpace.Space8), 0, android.Px(LuxSpace.Space8));
        Typography.Apply(title, LuxType.Body);
        title.SetTextColor(Natives.Native(Palette.Text1));
        column.AddView(title);

        value.SetGravity(GravityFlags.CenterVertical);
        value.AddView(this._dot.ToPlatform(context), new LinearLayout.LayoutParams(dot, dot) { MarginEnd = android.Px(LuxSpace.Space8) });
        this._valueText = new TextView(android) { Ellipsize = TextUtils.TruncateAt.End };
        this._valueText.SetMaxLines(1);
        Typography.Apply(this._valueText, LuxType.Secondary);
        this._valueText.SetTextColor(Natives.Native(Palette.Text2));
        value.AddView(this._valueText);
        column.AddView(value);
        row.AddView(column, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));

        if (this._control is not null)
        {
            row.AddView(this._control.ToPlatform(context), new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { MarginStart = gap });
        }
        else if (this._end != SettingsRowEnd.Nothing)
        {
            ImageView icon = new ImageView(android);
            int size = android.Px(LuxSizes.IconSmall);

            icon.Show(this._end == SettingsRowEnd.Page ? LuxIcons.OpensPage : LuxIcons.OpensOutside, Palette.Text2);
            row.AddView(icon, new LinearLayout.LayoutParams(size, size) { MarginStart = gap });
        }

        if (this._open is not null)
        {
            row.Clickable = true;
            row.Focusable = true;
            row.Click += (_, _) => _ = this._open();
            LuxStates.Row(row);
        }
        this.ShowValue();
        this._row = row;
        return row;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the value, once built
    /// </summary>
    private void ShowValue()
    {
        if (this._valueText is null)
            return;

        this._valueText.Text = this._value;
        ((Android.Views.View)this._valueText.Parent!).Visibility = this._value is null ? ViewStates.Gone : ViewStates.Visible;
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
            if (value == this._value)
                return;
            this._value = value;
            this.ShowValue();
        }
    }

    /// <summary>
    /// The row is the chosen one of a master, with the thread of light under it
    /// </summary>
    public bool Chosen
    {
        set
        {
            this._chosen = value;
            this._row?.Chosen = value;
        }
    }

    /// <summary>
    /// Whether the value tells a wait, after the status dot in <c>warning</c>
    /// </summary>
    public bool Waiting
    {
        set { this._dot.IsVisible = value; }
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The row of Android, with the thread of light under it while chosen
    /// </summary>
    /// <param name="context">The context of Android</param>
    private sealed class ChosenLayout(Context context) : WideLayout(context)
    {
        #region Class fields

        /// <summary>
        /// The thread of light
        /// </summary>
        private readonly Android.Graphics.Paint _light = LuxPaint.Thread(context, Palette.Accent);

        /// <summary>
        /// The row is chosen
        /// </summary>
        private bool _chosen;

        #endregion

        #region Protected methods

        /// <inheritdoc />
        protected override void DispatchDraw(Android.Graphics.Canvas canvas)
        {
            base.DispatchDraw(canvas);
            if (this._chosen)
                LuxPaint.DrawLight(canvas, this.Context!, this._light, 0, this.Width, this.Height - this._light.StrokeWidth / 2f);
        }

        #endregion

        #region Properties

        /// <summary>
        /// The row is chosen, with the thread of light under it
        /// </summary>
        public bool Chosen
        {
            set
            {
                this._chosen = value;
                this.Invalidate();
            }
        }

        #endregion
    }

    #endregion
}
