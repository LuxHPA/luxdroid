using Google.Android.Material.BottomNavigation;
using Microsoft.Extensions.Localization;
using Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific;
using LuxDroid.Localization;
using LuxDroid.Pages.Music;
using LuxDroid.Pages.Settings;
using LuxDroid.Design;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages;

/// <summary>
/// The app after the first run: the bar of the tabs at the bottom, Home, Library, Search, DSP and Settings, each
/// tab with its own pages. The bar shows only the icons, each tab keeping its name for accessibility, and hides on DSP,
/// which takes the whole screen. The pages of the tabs end above the bar as it is laid out, with the room of the
/// navigation bar of Android it covers. Back goes back in the tab in front; from DSP it goes to the tab shown before,
/// from the first page of another tab to Home, and from Home it puts the app in the background.
/// </summary>
public sealed class TabsPage : Microsoft.Maui.Controls.TabbedPage
{
    #region Constants

    /// <summary>
    /// The height of the bar of the tabs without labels, in dp, above the navigation bar of Android
    /// </summary>
    private const int BAR_HEIGHT = 56;

    #endregion

    #region Class fields

    /// <summary>
    /// The tab of Home
    /// </summary>
    private readonly NavigationPage _home;

    /// <summary>
    /// The tab of Library
    /// </summary>
    private readonly NavigationPage _library;

    /// <summary>
    /// The tab of the administration of LuxDSP
    /// </summary>
    private readonly NavigationPage _dsp;

    /// <summary>
    /// The tab in front
    /// </summary>
    private Page _shown;

    /// <summary>
    /// The tab shown before DSP, where back from DSP goes
    /// </summary>
    private Page _beforeDsp;

    /// <summary>
    /// The bar of the tabs of Android, once built
    /// </summary>
    private BottomNavigationView? _bar;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the tabs, with the first page of each
    /// </summary>
    /// <param name="services">The services of the app, with its pages</param>
    public TabsPage(IServiceProvider services)
    {
        IStringLocalizer<AppTexts> texts = services.GetRequiredService<IStringLocalizer<AppTexts>>();
        LibraryPages library = services.GetRequiredService<LibraryPages>();

        // The cards of Home scroll sideways: a swipe does not change the tab
        this.On<Microsoft.Maui.Controls.PlatformConfiguration.Android>()
            .SetToolbarPlacement(ToolbarPlacement.Bottom)
            .SetIsSwipePagingEnabled(false)
            .SetIsSmoothScrollEnabled(false);
        this.Themed(BarBackgroundColorProperty, Palette.Surface1);
        this._home = new NavigationPage(services.GetRequiredService<HomePage>()) { Title = texts["tabs.home"], IconImageSource = Icons.Source(LuxIcons.Home) };
        this._library = new NavigationPage(library.LibraryPage()) { Title = texts["tabs.library"], IconImageSource = Icons.Source(LuxIcons.Library) };
        this._dsp = new NavigationPage(LuxDspAdminPage.Tab(services)) { Title = texts["tabs.dsp"], IconImageSource = Icons.Source(LuxIcons.Dsp) };
        this.Children.Add(this._home);
        this.Children.Add(this._library);
        this.Children.Add(new NavigationPage(library.SearchPage()) { Title = texts["tabs.search"], IconImageSource = Icons.Source(LuxIcons.Search) });
        this.Children.Add(this._dsp);
        this.Children.Add(new NavigationPage(services.GetRequiredService<SettingsPage>()) { Title = texts["tabs.settings"], IconImageSource = Icons.Source(LuxIcons.Settings) });
        this._shown = this._home;
        this._beforeDsp = this._home;
        this.CurrentPageChanged += (_, _) =>
        {
            if (this.CurrentPage == this._dsp)
                this._beforeDsp = this._shown;
            this._shown = this.CurrentPage;
            this.FitBar();
        };
        // MAUI puts back its own room under the pages each time the tabs appear again, also with the bar hidden: the
        // room of the bar goes back after MAUI's
        this.Appearing += (_, _) => this.Dispatcher.Dispatch(this.FitBar);
        this.HandlerChanged += (_, _) => this.TakeBar();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Opens a list in Library, over its first page: the player closes first
    /// </summary>
    /// <param name="open">Opens the list in the tab in front</param>
    /// <returns>A task that completes once the list opened</returns>
    public async Task OpenInLibraryAsync(Func<Task> open)
    {
        while (this.Navigation.ModalStack.Count > 0)
            await this.Navigation.PopModalAsync();
        this.CurrentPage = this._library;
        await this._library.PopToRootAsync(false);
        await open();
    }

    /// <summary>
    /// Shows the administration of LuxDSP: the player closes first
    /// </summary>
    /// <returns>A task that completes once the tab shows</returns>
    public async Task ShowDspAsync()
    {
        while (this.Navigation.ModalStack.Count > 0)
            await this.Navigation.PopModalAsync();
        this.CurrentPage = this._dsp;
    }

    /// <summary>
    /// Back from the first page of a tab: the tab shown before from DSP, Home from another tab, or the app in the
    /// background from Home
    /// </summary>
    public void BackFromRoot()
    {
        if (this.CurrentPage == this._dsp)
        {
            this.CurrentPage = this._beforeDsp;
            return;
        }
        if (this.CurrentPage != this._home)
        {
            this.CurrentPage = this._home;
            return;
        }

        Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.MoveTaskToBack(true);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override bool OnBackButtonPressed()
    {
        if (!this.CurrentPage.SendBackButtonPressed())
            this.BackFromRoot();
        return true;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Takes the bar of Android, which comes with the handler: MAUI makes it with the labels, at the height of
    /// Material 3, and keeps for the pages only the room of a bar of 56 dp, so the pages end under the bar
    /// </summary>
    private void TakeBar()
    {
        if (this.Handler is null)
            return;

        this._bar = this.TabbedPageManager.BottomNavigationView;
        this._bar.LabelVisibilityMode = LabelVisibilityMode.LabelVisibilityUnlabeled;
        // The indicator of the tab shown marks the touch
        this._bar.ItemRippleColor = null;
        this._bar.SetMinimumHeight(this._bar.Context!.Px(BAR_HEIGHT));
        // Without labels the icon stands in the middle of the bar
        this._bar.ItemPaddingTop = 0;
        this._bar.LayoutChange += (_, _) => this.FitBar();
        this.FitBar();
    }

    /// <summary>
    /// Hides the bar of the tabs on DSP and shows it on the other tabs, and gives the pages the bottom margin of the
    /// whole height of the bar shown, the room of the navigation bar of Android included; MAUI keeps a smaller room for
    /// it
    /// </summary>
    private void FitBar()
    {
        Android.Views.ViewStates wanted = this.CurrentPage == this._dsp ? Android.Views.ViewStates.Gone : Android.Views.ViewStates.Visible;
        Android.Views.View? content;
        int room;

        if (this._bar is null)
            return;

        if (this._bar.Visibility != wanted)
            this._bar.Visibility = wanted;
        room = wanted == Android.Views.ViewStates.Visible ? this._bar.Height : 0;
        // A bar not laid out yet tells its height with its first layout
        if (wanted == Android.Views.ViewStates.Visible && room == 0)
            return;

        // The pages lie in the layout of the tabs, next to the room of the bar
        content = (this._bar.Parent?.Parent as Android.Views.View)?.FindViewById(Resource.Id.navigationlayout_content);
        if (content?.LayoutParameters is not Android.Views.ViewGroup.MarginLayoutParams margins || margins.BottomMargin == room)
            return;

        margins.BottomMargin = room;
        content.RequestLayout();
    }

    #endregion

    #region Properties

    /// <summary>
    /// The tabs of the window
    /// </summary>
    public static TabsPage Shown
    {
        get { return (TabsPage)Microsoft.Maui.Controls.Application.Current!.Windows[0].Page!; }
    }

    /// <summary>
    /// The navigation of the tab in front
    /// </summary>
    public INavigation TabNavigation
    {
        get { return this.CurrentPage.Navigation; }
    }

    /// <summary>
    /// The page in front: the modal one on top, or the last of the stack of the tab in front
    /// </summary>
    public Page FrontPage
    {
        get
        {
            IReadOnlyList<Page> stack = this.TabNavigation.NavigationStack;
            return this.TabNavigation.ModalStack.LastOrDefault() ?? stack[stack.Count - 1];
        }
    }

    #endregion
}
