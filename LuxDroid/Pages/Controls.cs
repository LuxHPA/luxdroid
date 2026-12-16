using Microsoft.Maui.Layouts;
using LuxDroid.Design;
using LuxDroid.Pages.Music;

namespace LuxDroid.Pages;

/// <summary>
/// A filled button in the accent of the design system, its icon in <c>on-accent</c> as its text, with the common states of
/// <see cref="LuxStates"/>; a disabled one fades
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
        this.Themed(BackgroundColorProperty, Palette.Accent).Themed(TextColorProperty, Palette.OnAccent);
        this.HandlerChanged += (_, _) =>
        {
            if (this.Handler?.PlatformView is Google.Android.Material.Button.MaterialButton button)
            {
                button.IconTint = Android.Content.Res.ColorStateList.ValueOf(Natives.Native(Palette.OnAccent));
                button.IconTintMode = Android.Graphics.PorterDuff.Mode.SrcIn;
                LuxStates.Control(button);
            }
        };
        DisabledFade.Apply(this);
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
/// The wheel of something that loads, in the accent of the design system
/// </summary>
public sealed class Spinner : NativeView
{
    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Android.Widget.ProgressBar wheel = new Android.Widget.ProgressBar(context.Context) { Indeterminate = true };

        wheel.IndeterminateTintList = Android.Content.Res.ColorStateList.ValueOf(Natives.Native(Palette.Accent));
        return wheel;
    }

    #endregion
}
