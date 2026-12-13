using AndroidX.Core.View;
using Microsoft.Extensions.Localization;
using Microsoft.Maui.Platform;
using LuxDroid.Localization;

namespace LuxDroid.Pages;

/// <summary>
/// A page of the app with the top app bar of Material 3 inside its own content: the arrow, the title and the actions
/// of the page are one view with its body, so a push or a pop draws and animates the whole page at once. The bar of
/// NavigationPage stays hidden: it lives outside the pages, changes as soon as a page appears and does not take part in
/// the animation. The page keeps clear of the bars of the system and of the keyboard by itself, from the insets of the
/// window as they are when it lays out: the safe area of MAUI reaches a page pushed only after its first frames, which
/// then draw under the navigation bar and move up at the end of the transition. A page without the bar gives its body
/// the whole room between the bars of the system.
/// </summary>
public abstract class AppPage : ContentPage
{
    #region Class fields

    /// <summary>
    /// The top app bar; null for a page without it
    /// </summary>
    private readonly TopAppBar? _bar;

    /// <summary>
    /// The page: the bar, when the page has it, above the body
    /// </summary>
    private readonly Grid _frame = new Grid { RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)] };

    /// <summary>
    /// The body of the page, under the bar
    /// </summary>
    private View? _body;

    /// <summary>
    /// The keyboard is on the screen
    /// </summary>
    private bool _typing;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="title">The title</param>
    /// <param name="back">The bar has the arrow back: false only for the first page of the stack</param>
    protected AppPage(IStringLocalizer<AppTexts> texts, string title, bool back = true)
        : this()
    {
        this.Title = title;
        this._bar = new TopAppBar(texts, title, back ? this.GoBackAsync : null);
        this._frame.Add(this._bar, 0, 0);
    }

    /// <summary>
    /// Creates a page without the top app bar: its body takes the whole room between the bars of the system, and only
    /// Back of Android leaves it
    /// </summary>
    protected AppPage()
    {
        NavigationPage.SetHasNavigationBar(this, false);
        this.Themed(BackgroundColorProperty, Palette.Surface);
        this._frame.SafeAreaEdges = SafeAreaEdges.None;
        // On the first frame of a push every view at the edges would pad itself again
        this._frame.DescendantAdded += (_, added) =>
        {
            switch (added.Element)
            {
                case Layout layout:
                    layout.SafeAreaEdges = SafeAreaEdges.None;
                    break;
                case ScrollView scroll:
                    scroll.SafeAreaEdges = SafeAreaEdges.None;
                    break;
                case ContentView view:
                    view.SafeAreaEdges = SafeAreaEdges.None;
                    break;
                case Border border:
                    border.SafeAreaEdges = SafeAreaEdges.None;
                    break;
            }
        };
        this.FitBars();
        // A turn of the screen moves the navigation bar, the keyboard takes the bottom; both lay the window out again
        WindowEdges.Follow(this, this.FitBars);
        base.Content = this._frame;
    }

    #endregion

    #region Protected methods

    /// <summary>
    /// The keyboard came on the screen or went away
    /// </summary>
    /// <param name="typing">The keyboard is on the screen</param>
    protected virtual void OnTyping(bool typing)
    {
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Keeps the page clear of the bars of the system and of the keyboard, as the window has them now
    /// </summary>
    private void FitBars()
    {
        WindowCover? edges = WindowEdges.Read(this);
        bool typing;

        if (edges is null)
            return;
        this._frame.Padding = new Thickness(edges.Bars.Left, edges.Bars.Top, edges.Bars.Right, Math.Max(edges.Bars.Bottom, edges.Keyboard));
        // Whether the keyboard is on the screen, also when it covers only the bar of the tabs
        typing = WindowEdges.Read()!.Keyboard > 0;
        if (typing == this._typing)
            return;

        this._typing = typing;
        this.OnTyping(typing);
    }

    /// <summary>
    /// The arrow back of the bar: Back of Android, which a page may take for itself, otherwise the page closes
    /// </summary>
    private async Task GoBackAsync()
    {
        if (!this.SendBackButtonPressed())
            await this.Navigation.PopAsync();
    }

    #endregion

    #region Properties

    /// <summary>
    /// The body of the page, under the bar; a new one replaces the one before
    /// </summary>
    protected View Body
    {
        set
        {
            if (this._body is not null)
                this._frame.Remove(this._body);
            this._body = value;
            this._frame.Add(value, 0, 1);
        }
    }

    /// <summary>
    /// The top app bar, for the actions of the page; only a page created with the bar has it
    /// </summary>
    protected TopAppBar Bar
    {
        get { return this._bar ?? throw new InvalidOperationException("The page has no top app bar"); }
    }

    #endregion
}

/// <summary>
/// The small top app bar of Material 3: 64 dp tall, the arrow back in a 48 dp button 4 dp from the edge, the title in
/// Title Large and the action buttons at the end. Over content scrolled under it the bar takes the tone of a surface
/// container, as the elevation of Material 3 on scroll.
/// </summary>
public sealed class TopAppBar : NativeView
{
    #region Class fields

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// What the arrow back does; null for a bar without it
    /// </summary>
    private readonly Func<Task>? _back;

    /// <summary>
    /// The action buttons at the end
    /// </summary>
    private readonly List<View> _actions = new List<View>();

    /// <summary>
    /// The title
    /// </summary>
    private string _title;

    /// <summary>
    /// The content is scrolled under the bar
    /// </summary>
    private bool _lifted;

    /// <summary>
    /// The title shows
    /// </summary>
    private bool _titleShown = true;

    /// <summary>
    /// The context of MAUI the bar was built in
    /// </summary>
    private IMauiContext? _context;

    /// <summary>
    /// The bar of Android, once built
    /// </summary>
    private WideRow? _row;

    /// <summary>
    /// The title of Android, once built
    /// </summary>
    private Android.Widget.TextView? _titleView;

    /// <summary>
    /// The room of the actions, once built
    /// </summary>
    private Android.Widget.LinearLayout? _actionsView;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the bar
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="title">The title</param>
    /// <param name="back">What the arrow back does; null for a bar without it</param>
    public TopAppBar(IStringLocalizer<AppTexts> texts, string title, Func<Task>? back)
    {
        this._texts = texts;
        this._title = title;
        this._back = back;
        this.HeightRequest = 64;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Adds an action button at the end of the bar
    /// </summary>
    /// <param name="action">The button</param>
    public void AddAction(View action)
    {
        this._actions.Add(action);
        this.AddLogicalChild(action);
        if (this._context is not null)
            this._actionsView!.AddView(action.ToPlatform(this._context));
    }

    /// <summary>
    /// Follows the scrolling of the content under the bar: scrolled, the bar takes the tone of a surface container
    /// </summary>
    /// <param name="offset">How far the content is scrolled</param>
    public void Follow(double offset)
    {
        bool lifted = offset > 0;

        if (lifted == this._lifted)
            return;
        this._lifted = lifted;
        this._row?.SetBackgroundColor(Natives.Native(lifted ? Palette.SurfaceContainer : Palette.Surface));
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Android.Content.Context android = context.Context!;

        this._context = context;
        this._row = new WideRow(android);
        this._row.SetPadding(android.Px(4), 0, android.Px(4), 0);
        this._row.SetBackgroundColor(Natives.Native(this._lifted ? Palette.SurfaceContainer : Palette.Surface));
        if (this._back is not null)
        {
            Android.Widget.ImageButton arrow = android.IconButton(Resource.Drawable.ic_arrow_back, () => _ = this._back());
            arrow.ContentDescription = this._texts["common.back"];
            this._row.AddView(arrow, new Android.Widget.LinearLayout.LayoutParams(android.Px(48), android.Px(48)) { MarginEnd = android.Px(4) });
        }

        this._titleView = android.Line(22);
        this._titleView.Text = this._title;
        this._titleView.SetTextColor(Natives.Native(Palette.OnSurface));
        this._titleView.Alpha = this._titleShown ? 1 : 0;
        // Without the arrow the title starts 16 dp from the edge
        this._row.AddView(this._titleView, new Android.Widget.LinearLayout.LayoutParams(0, Android.Views.ViewGroup.LayoutParams.WrapContent, 1)
        {
            MarginStart = this._back is null ? android.Px(12) : 0,
            MarginEnd = android.Px(4),
        });

        this._actionsView = new Android.Widget.LinearLayout(android) { Orientation = Android.Widget.Orientation.Horizontal };
        this._actionsView.SetGravity(Android.Views.GravityFlags.CenterVertical);
        foreach (View action in this._actions)
            this._actionsView.AddView(action.ToPlatform(context));
        this._row.AddView(this._actionsView);
        return this._row;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The title
    /// </summary>
    public string Title
    {
        set
        {
            this._title = value;
            if (this._titleView is not null)
                this._titleView.Text = value;
        }
    }

    /// <summary>
    /// Whether the title shows: a detail shows it only once its own title scrolled under the bar
    /// </summary>
    public bool TitleShown
    {
        set
        {
            if (value == this._titleShown)
                return;
            this._titleShown = value;
            this._titleView?.Animate()!.Alpha(value ? 1 : 0).SetDuration(150);
        }
    }

    #endregion
}

/// <summary>
/// What covers the window or a page, in dp
/// </summary>
/// <param name="Bars">The room of the bars of the system on each edge</param>
/// <param name="Keyboard">The height of the keyboard; 0 without it</param>
public sealed record WindowCover(Thickness Bars, double Keyboard);

/// <summary>
/// The bars of the system and the keyboard over the window, in dp
/// </summary>
public static class WindowEdges
{
    /// <summary>
    /// The bars and the keyboard as the window has them now
    /// </summary>
    /// <returns>The bars and the keyboard; null before the window has them</returns>
    public static WindowCover? Read()
    {
        Android.Views.View? decor = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.Window?.DecorView;
        WindowInsetsCompat? insets = decor is null ? null : ViewCompat.GetRootWindowInsets(decor);
        double density = DeviceDisplay.Current.MainDisplayInfo.Density;
        AndroidX.Core.Graphics.Insets? bars = insets?.GetInsets(WindowInsetsCompat.Type.SystemBars());
        AndroidX.Core.Graphics.Insets? keyboard = insets?.GetInsets(WindowInsetsCompat.Type.Ime());

        if (insets is null || bars is null || keyboard is null || density <= 0)
            return null;

        return new WindowCover(
            new Thickness(bars.Left / density, bars.Top / density, bars.Right / density, bars.Bottom / density),
            insets.IsVisible(WindowInsetsCompat.Type.Ime()) ? keyboard.Bottom / density : 0);
    }

    /// <summary>
    /// The bars and the keyboard as they cover <paramref name="page"/>: a page above the bottom bar of the tabs leaves
    /// to the bar the room of the navigation bar, and the keyboard covers it only past the bar
    /// </summary>
    /// <param name="page">The page</param>
    /// <returns>The bars and the keyboard over the page; null before the window has them</returns>
    public static WindowCover? Read(Page page)
    {
        WindowCover? edges = Read();
        // The page in a tab lays out within its navigation, which is laid out before the first frame of a push
        Android.Views.View? view = ((page.Parent as NavigationPage) ?? (VisualElement)page).Handler?.PlatformView as Android.Views.View;
        Android.Views.View? decor = view?.RootView;
        double density = DeviceDisplay.Current.MainDisplayInfo.Density;
        int[] at = new int[2];
        double below;

        if (edges is null || view is null || decor is null || view.Height == 0 || density <= 0)
            return edges;

        view.GetLocationInWindow(at);
        below = Math.Max(0, decor.Height - at[1] - view.Height) / density;
        return new WindowCover(
            new Thickness(edges.Bars.Left, edges.Bars.Top, edges.Bars.Right, Math.Max(0, edges.Bars.Bottom - below)), Math.Max(0, edges.Keyboard - below));
    }

    /// <summary>
    /// Calls <paramref name="changed"/> each time the window is laid out again while <paramref name="view"/> is on
    /// it: a turn of the screen moves the navigation bar, the keyboard takes the bottom
    /// </summary>
    /// <param name="view">The view</param>
    /// <param name="changed">What follows the bars and the keyboard</param>
    public static void Follow(VisualElement view, Action changed)
    {
        EventHandler laidOut = (_, _) => changed();

        view.Loaded += (_, _) => Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.Window?.DecorView.ViewTreeObserver?.GlobalLayout += laidOut;
        view.Unloaded += (_, _) => Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.Window?.DecorView.ViewTreeObserver?.GlobalLayout -= laidOut;
    }
}
