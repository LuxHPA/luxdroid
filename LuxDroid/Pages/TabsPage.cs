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
/// The app after the first run: Home, Library, Search, DSP and Settings, each tab with its own pages, as the
/// destinations on the stem of the frame, each with its name for accessibility. The frame hides on DSP, which takes the
/// whole screen. The bar of the tabs of Android stays hidden, and the pages take the whole window. Back goes back in the
/// tab in front; from DSP it goes to the tab shown before, from the first page of another tab to Home, and from Home it
/// puts the app in the background.
/// </summary>
public sealed class TabsPage : Microsoft.Maui.Controls.TabbedPage
{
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
    /// The frame of the window, with the destinations
    /// </summary>
    private readonly LFrame _frame;

    /// <summary>
    /// The tab in front
    /// </summary>
    private Page _shown;

    /// <summary>
    /// The tab shown before DSP, where back from DSP goes
    /// </summary>
    private Page _beforeDsp;

    /// <summary>
    /// The bar of the tabs of Android, hidden, once built
    /// </summary>
    private BottomNavigationView? _bar;

    /// <summary>
    /// The layout of the pages, next to the room of the bar, once found
    /// </summary>
    private Android.Views.View? _pages;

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
        (NavigationPage Tab, LuxIcon Icon)[] tabs;

        // The cards of Home scroll sideways: a swipe does not change the tab
        this.On<Microsoft.Maui.Controls.PlatformConfiguration.Android>()
            .SetToolbarPlacement(ToolbarPlacement.Bottom)
            .SetIsSwipePagingEnabled(false)
            .SetIsSmoothScrollEnabled(false);
        this._frame = services.GetRequiredService<LFrame>();
        this._home = new NavigationPage(services.GetRequiredService<HomePage>()) { Title = texts["tabs.home"] };
        this._library = new NavigationPage(library.LibraryPage()) { Title = texts["tabs.library"] };
        this._dsp = new NavigationPage(LuxDspAdminPage.Tab(services)) { Title = texts["tabs.dsp"] };
        tabs =
        [
            (this._home, LuxIcons.Home),
            (this._library, LuxIcons.Library),
            (new NavigationPage(library.SearchPage()) { Title = texts["tabs.search"] }, LuxIcons.Search),
            (this._dsp, LuxIcons.Dsp),
            (new NavigationPage(services.GetRequiredService<SettingsPage>()) { Title = texts["tabs.settings"] }, LuxIcons.Settings),
        ];
        foreach ((NavigationPage tab, LuxIcon _) in tabs)
            this.Children.Add(tab);
        this._shown = this._home;
        this._beforeDsp = this._home;
        this._frame.Destinations = tabs.Select(tab => new FrameDestination(tab.Icon, tab.Tab.Title, () => this.CurrentPage = tab.Tab)).ToList();
        this.ShowInFrame();
        this.CurrentPageChanged += (_, _) =>
        {
            if (this.CurrentPage == this._dsp)
                this._beforeDsp = this._shown;
            this._shown = this.CurrentPage;
            this.ShowInFrame();
        };
        // The layout of the pages is there once the tabs appear
        this.Appearing += (_, _) => this.Dispatcher.Dispatch(this.HideBar);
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
    /// Shows in the frame the tab in front: no frame on DSP, which draws its own
    /// </summary>
    private void ShowInFrame()
    {
        this._frame.Mode = this.CurrentPage == this._dsp ? FrameMode.Hidden : FrameMode.Tabs;
        this._frame.Selected = this.Children.IndexOf(this.CurrentPage);
    }

    /// <summary>
    /// Takes the bar of Android, which comes with the handler, to keep it hidden
    /// </summary>
    private void TakeBar()
    {
        if (this.Handler is null)
            return;

        this._bar = this.TabbedPageManager.BottomNavigationView;
        this._pages = null;
        this._bar.LayoutChange += (_, _) => this.HideBar();
        this.HideBar();
    }

    /// <summary>
    /// Hides the bar of the tabs and gives the pages the whole window, without the room MAUI keeps for the bar. MAUI puts
    /// that room back as the tabs appear again, as after a modal page, also with the bar hidden: the layout of the pages
    /// takes it away again each time it changes.
    /// </summary>
    private void HideBar()
    {
        if (this._bar is null)
            return;

        if (this._bar.Visibility != Android.Views.ViewStates.Gone)
            this._bar.Visibility = Android.Views.ViewStates.Gone;
        if (this._pages is null)
        {
            this._pages = (this._bar.Parent?.Parent as Android.Views.View)?.FindViewById(Resource.Id.navigationlayout_content);
            if (this._pages is null)
                return;

            this._pages.LayoutChange += (_, _) => this.HideBar();
        }
        if (this._pages.LayoutParameters is not Android.Views.ViewGroup.MarginLayoutParams margins || margins.BottomMargin == 0)
            return;

        margins.BottomMargin = 0;
        this._pages.RequestLayout();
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
