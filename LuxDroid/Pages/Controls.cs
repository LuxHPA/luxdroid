using Microsoft.Maui.Layouts;
using LuxDroid.Pages.Music;

namespace LuxDroid.Pages;

/// <summary>
/// A round icon button of Material 3, without text
/// </summary>
public sealed class IconButton : ImageButton
{
    #region Class fields

    /// <summary>
    /// The drawable shown
    /// </summary>
    private string? _icon;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the button
    /// </summary>
    /// <param name="icon">The drawable</param>
    /// <param name="size">The side of the button; the icon takes half of it</param>
    /// <param name="tapped">What a tap does</param>
    public IconButton(string icon, double size, Action tapped)
    {
        this.Icon = icon;
        this.WidthRequest = size;
        this.HeightRequest = size;
        this.Padding = new Thickness(size / 4);
        this.CornerRadius = (int)(size / 2);
        this.BackgroundColor = Colors.Transparent;
        this.Clicked += (_, _) => tapped();
        DisabledFade.Apply(this);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The drawable; the image is set again only for another one, since each setting loads it anew
    /// </summary>
    public string Icon
    {
        set
        {
            if (value == this._icon)
                return;
            this._icon = value;
            this.Source = value;
        }
    }

    #endregion
}

/// <summary>
/// A filled button of Material 3, in the primary color of the theme; a disabled one fades
/// </summary>
public sealed class FilledButton : Button
{
    /// <summary>
    /// Creates the button
    /// </summary>
    /// <param name="text">The text</param>
    public FilledButton(string text)
    {
        this.Text = text;
        this.CornerRadius = 20;
        this.Themed(BackgroundColorProperty, Palette.Primary).Themed(TextColorProperty, Palette.OnPrimary);
        DisabledFade.Apply(this);
    }
}

/// <summary>
/// The fading of a disabled control of Material 3
/// </summary>
public static class DisabledFade
{
    /// <summary>
    /// The opacity of a disabled control
    /// </summary>
    public const double OPACITY = 0.38;

    /// <summary>
    /// Gives <paramref name="control"/> the opacity of a disabled control while it is disabled
    /// </summary>
    /// <param name="control">The control</param>
    public static void Apply(VisualElement control)
    {
        control.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(VisualElement.IsEnabled))
                control.Opacity = control.IsEnabled ? 1 : OPACITY;
        };
    }
}

/// <summary>
/// The tap of a row with the ripple of Android: the view of Android takes the click itself, so it shows as pressed
/// </summary>
public static class Ripple
{
    /// <summary>
    /// Makes <paramref name="view"/> clickable with the ripple of the theme over its content
    /// </summary>
    /// <param name="view">The row</param>
    /// <param name="tapped">What a tap does</param>
    public static void OnTap(View view, Action tapped)
    {
        view.HandlerChanged += (_, _) =>
        {
            if (view.Handler?.PlatformView is not Android.Views.View native)
                return;

            native.Foreground = native.Context!.Themed(Android.Resource.Attribute.SelectableItemBackground);
            native.Clickable = true;
            native.Click += (_, _) => tapped();
        };
    }
}

/// <summary>
/// The «…» menu of Android over a view
/// </summary>
public static class RowMenu
{
    /// <summary>
    /// Opens the menu of <paramref name="actions"/> under <paramref name="anchor"/>; a divider parts the
    /// groups
    /// </summary>
    /// <param name="anchor">The view the menu opens from</param>
    /// <param name="actions">The entries</param>
    public static void Show(View anchor, IReadOnlyList<RowAction> actions)
    {
        if (anchor.Handler?.PlatformView is Android.Views.View view)
            Show(view, actions);
    }

    /// <summary>
    /// Opens the menu of <paramref name="actions"/> under the view of Android <paramref name="anchor"/>; a divider
    /// parts the groups
    /// </summary>
    /// <param name="anchor">The view the menu opens from</param>
    /// <param name="actions">The entries</param>
    public static void Show(Android.Views.View anchor, IReadOnlyList<RowAction> actions)
    {
        Android.Widget.PopupMenu menu = new Android.Widget.PopupMenu(anchor.Context, anchor);

        if (OperatingSystem.IsAndroidVersionAtLeast(28))
            menu.Menu!.SetGroupDividerEnabled(true);

        for (int index = 0; index < actions.Count; index++)
        {
            RowAction action = actions[index];
            Android.Views.IMenuItem item = menu.Menu!.Add(action.Group, index, index, new Java.Lang.String(action.Text))!;
            if (action.Checked.HasValue)
            {
                item.SetCheckable(true);
                item.SetChecked(action.Checked.Value);
            }
        }
        menu.MenuItemClick += (_, click) => _ = actions[click.Item!.ItemId].Run();
        menu.Show();
    }
}

/// <summary>
/// A room that lays its only child out as the largest square that fits in it, centered, in the same pass as the rest
/// of the page
/// </summary>
public sealed class SquareCell : Layout
{
    #region Properties

    /// <summary>
    /// The child laid out as a square
    /// </summary>
    public View Content
    {
        set
        {
            this.Clear();
            this.Add(value);
        }
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override ILayoutManager CreateLayoutManager()
    {
        return new SquareManager(this);
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// Measures and arranges the child of a <see cref="SquareCell"/>
    /// </summary>
    private sealed class SquareManager : ILayoutManager
    {
        #region Class fields

        /// <summary>
        /// The room
        /// </summary>
        private readonly SquareCell _cell;

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the manager of <paramref name="cell"/>
        /// </summary>
        /// <param name="cell">The room</param>
        public SquareManager(SquareCell cell)
        {
            this._cell = cell;
        }

        #endregion

        #region Public methods

        /// <inheritdoc />
        public Size Measure(double widthConstraint, double heightConstraint)
        {
            double side = Side(widthConstraint, heightConstraint);

            foreach (IView child in this._cell)
                child.Measure(side, side);
            return new Size(double.IsInfinity(widthConstraint) ? side : widthConstraint, double.IsInfinity(heightConstraint) ? side : heightConstraint);
        }

        /// <inheritdoc />
        public Size ArrangeChildren(Rect bounds)
        {
            double side = Side(bounds.Width, bounds.Height);
            Rect square = new Rect(bounds.X + (bounds.Width - side) / 2, bounds.Y + (bounds.Height - side) / 2, side, side);

            foreach (IView child in this._cell)
                child.Arrange(square);
            return bounds.Size;
        }

        #endregion

        #region Private methods

        /// <summary>
        /// The side of the square in a room of <paramref name="width"/> by <paramref name="height"/>; a side without
        /// a limit takes the other one
        /// </summary>
        /// <param name="width">The width of the room</param>
        /// <param name="height">The height of the room</param>
        /// <returns>The side</returns>
        private static double Side(double width, double height)
        {
            if (double.IsInfinity(width) && double.IsInfinity(height))
                return 0;
            if (double.IsInfinity(width))
                return height;
            if (double.IsInfinity(height))
                return width;
            return Math.Max(0, Math.Min(width, height));
        }

        #endregion
    }

    #endregion
}

/// <summary>
/// A view of MAUI drawn by a view of Android it builds itself: a page creates it in a fraction of the time of the same
/// view made of views of MAUI, each of which takes a handler of its own
/// </summary>
public abstract class NativeView : View
{
    #region Internal methods

    /// <summary>
    /// Builds the view of Android, with the state the view has now; a view built again replaces the one before
    /// </summary>
    /// <param name="context">The context of MAUI, for the views of MAUI the view of Android holds</param>
    /// <returns>The view of Android</returns>
    protected internal abstract Android.Views.View Build(IMauiContext context);

    #endregion
}

/// <summary>
/// The handler of every <see cref="NativeView"/>
/// </summary>
public sealed class NativeViewHandler : Microsoft.Maui.Handlers.ViewHandler<NativeView, Android.Views.View>
{
    #region Constructor

    /// <summary>
    /// Creates the handler
    /// </summary>
    public NativeViewHandler()
        : base(ViewMapper)
    {
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override Android.Views.View CreatePlatformView()
    {
        return this.VirtualView.Build(this.MauiContext!);
    }

    #endregion
}

/// <summary>
/// A row of views of Android that takes the whole width it is offered, so that what follows its stretched child
/// stands at the end
/// </summary>
public sealed class WideRow : Android.Widget.LinearLayout
{
    #region Constructor

    /// <summary>
    /// Creates the row, its children centred in its height
    /// </summary>
    /// <param name="context">The context of Android</param>
    public WideRow(Android.Content.Context context)
        : base(context)
    {
        this.Orientation = Android.Widget.Orientation.Horizontal;
        this.SetGravity(Android.Views.GravityFlags.CenterVertical);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        if (MeasureSpec.GetMode(widthMeasureSpec) == Android.Views.MeasureSpecMode.AtMost)
            widthMeasureSpec = MeasureSpec.MakeMeasureSpec(MeasureSpec.GetSize(widthMeasureSpec), Android.Views.MeasureSpecMode.Exactly);
        base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
    }

    #endregion
}

/// <summary>
/// The wheel of Material 3 of something that loads, in the primary colour of the theme
/// </summary>
public sealed class Spinner : NativeView
{
    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Android.Widget.ProgressBar wheel = new Android.Widget.ProgressBar(context.Context) { Indeterminate = true };

        wheel.IndeterminateTintList = Android.Content.Res.ColorStateList.ValueOf(Natives.Native(Palette.Primary));
        return wheel;
    }

    #endregion
}

/// <summary>
/// Native views of Android in the measures and colours of the app
/// </summary>
public static class Natives
{
    /// <summary>
    /// The font of weight medium
    /// </summary>
    public static readonly Android.Graphics.Typeface Medium = Android.Graphics.Typeface.Create("sans-serif-medium", Android.Graphics.TypefaceStyle.Normal)!;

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
    /// The colour of Android of the theme in use
    /// </summary>
    /// <param name="color">The colour in the two themes</param>
    /// <returns>The colour</returns>
    public static Android.Graphics.Color Native(ThemeColor color)
    {
        return Microsoft.Maui.Platform.ColorExtensions.ToPlatform(Palette.Current(color));
    }

    /// <summary>
    /// The drawable of an attribute of the theme
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="attribute">The attribute</param>
    /// <returns>The drawable</returns>
    public static Android.Graphics.Drawables.Drawable? Themed(this Android.Content.Context context, int attribute)
    {
        Android.Util.TypedValue value = new Android.Util.TypedValue();

        context.Theme!.ResolveAttribute(attribute, value, true);
        return context.GetDrawable(value.ResourceId);
    }

    /// <summary>
    /// A line of text cut at the end, in sp
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="sp">The size of the text in sp</param>
    /// <param name="medium">The weight is medium; false for regular</param>
    /// <returns>The text</returns>
    public static Android.Widget.TextView Line(this Android.Content.Context context, float sp, bool medium = false)
    {
        Android.Widget.TextView text = new Android.Widget.TextView(context) { Ellipsize = Android.Text.TextUtils.TruncateAt.End };

        text.SetMaxLines(1);
        text.SetTextSize(Android.Util.ComplexUnitType.Sp, sp);
        if (medium)
            text.Typeface = Medium;
        return text;
    }

    /// <summary>
    /// A round icon button of 48 dp with the ripple of the theme
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="icon">The drawable</param>
    /// <param name="tapped">What a tap does</param>
    /// <returns>The button</returns>
    public static Android.Widget.ImageButton IconButton(this Android.Content.Context context, int icon, Action tapped)
    {
        int padding = context.Px(12);
        Android.Widget.ImageButton button = new Android.Widget.ImageButton(context);

        button.SetImageResource(icon);
        button.SetPadding(padding, padding, padding, padding);
        button.Background = context.Themed(Android.Resource.Attribute.SelectableItemBackgroundBorderless);
        button.Click += (_, _) => tapped();
        return button;
    }
}
