// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Google.Android.Material.BottomNavigation;
using Microsoft.Extensions.Localization;
using Microsoft.Maui.Controls.PlatformConfiguration.AndroidSpecific;
using LuxDroid.Localization;
using LuxDroid.Pages.Music;
using LuxDroid.Pages.Settings;
using LuxDroid.Design;
using LuxHPA.Design.Geometry;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages;

/// <summary>
/// The app after the first run: Home, Library, Search, DSP and Settings, each tab with its own pages, as the
/// destinations on the stem of the frame, each with its name for accessibility. The frame hides on DSP, which takes the
/// whole screen. The bar of the tabs of Android stays hidden, and the pages take the whole window. Back goes back in the
/// tab in front; from DSP it goes to the tab shown before, from the first page of another tab to Home, and from Home it
/// puts the app in the background. On a landscape tablet the master page of a tab shows the pages opened from it in its
/// detail pane; as the window turns to or from that class the pages move between the stack and the detail, the same
/// pages in the same order.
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
    /// The measures of the window, for its class
    /// </summary>
    private readonly WindowMetrics _metrics;

    /// <summary>
    /// The pages of a tab are moving between its stack and the detail of its master
    /// </summary>
    private bool _splitting;

    /// <summary>
    /// The window changed while the pages were moving: they move again once done
    /// </summary>
    private bool _splitAgain;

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
        this._metrics = services.GetRequiredService<WindowMetrics>();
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
            this.Dispatcher.Dispatch(() => _ = this.SplitAsync());
        };
        // A turn of the screen may change the class of the window, and the panes with it
        this.SizeChanged += (_, _) => this.Dispatcher.Dispatch(() => _ = this.SplitAsync());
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
    /// Opens <paramref name="page"/> in the tab in front: in the detail of a master on a landscape tablet, otherwise over
    /// the page in front
    /// </summary>
    /// <param name="page">The page</param>
    /// <returns>A task that completes once the page opened</returns>
    public Task OpenAsync(AppPage page)
    {
        IReadOnlyList<Page> stack = this.TabNavigation.NavigationStack;

        return stack[stack.Count - 1] is AppPage front ? front.OpenAsync(page) : this.TabNavigation.PushAsync(page);
    }

    /// <summary>
    /// Goes back one page in the tab in front, as Back does inside it: up the detail of a master first
    /// </summary>
    /// <returns>A task that completes once the page went back</returns>
    public async Task GoBackAsync()
    {
        IReadOnlyList<Page> stack = this.TabNavigation.NavigationStack;

        if (!stack[stack.Count - 1].SendBackButtonPressed())
            await this.TabNavigation.PopAsync();
    }

    /// <summary>
    /// Reads again the page in front after an edit, and the page shown in its detail
    /// </summary>
    public void ReloadFront()
    {
        foreach (Page page in (this.FrontPage as AppPage)?.InFront ?? [this.FrontPage])
            (page as IReloadable)?.Reload();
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
    /// Moves the pages of the tab in front between its stack and the detail of its master, one move at a time: a change
    /// while the pages move moves them again once done
    /// </summary>
    /// <returns>A task that completes once the pages moved</returns>
    private async Task SplitAsync()
    {
        if (this._splitting)
        {
            this._splitAgain = true;
            return;
        }

        this._splitting = true;
        try
        {
            do
            {
                this._splitAgain = false;
                await this.SplitAsync((NavigationPage)this.CurrentPage);
            }
            while (this._splitAgain);
        }
        finally
        {
            this._splitting = false;
        }
    }

    /// <summary>
    /// Moves the pages of <paramref name="tab"/> between its stack and the detail of its master as the class of the
    /// window asks: on a landscape tablet the first master of the stack takes the pages above it into its detail, on
    /// another window each master gives them back to the stack, over itself
    /// </summary>
    /// <param name="tab">The tab</param>
    /// <returns>A task that completes once the pages moved</returns>
    private async Task SplitAsync(NavigationPage tab)
    {
        List<Page> stack = tab.Navigation.NavigationStack.ToList();
        int master;

        this._metrics.Refresh();
        foreach (AppPage page in stack.OfType<AppPage>())
            page.FitPanes();
        if (this._metrics.Class == WindowClass.TabletLandscape)
        {
            master = stack.FindIndex(page => page is AppPage { Master: true });
            if (master < 0 || master == stack.Count - 1)
                return;

            ((AppPage)stack[master]).TakeDetail(stack.Skip(master + 1).Cast<AppPage>().ToList());
            for (int index = master + 1; index < stack.Count - 1; index++)
                tab.Navigation.RemovePage(stack[index]);
            await tab.PopAsync(false);
            return;
        }

        for (int index = 0; index < stack.Count; index++)
        {
            IReadOnlyList<AppPage> details = stack[index] is AppPage page ? page.GiveDetail() : [];
            if (details.Count == 0)
                continue;

            if (index == stack.Count - 1)
            {
                await tab.PushAsync(details[^1], false);
                foreach (AppPage detail in details.Take(details.Count - 1))
                    tab.Navigation.InsertPageBefore(detail, details[^1]);
            }
            else
            {
                foreach (AppPage detail in details)
                    tab.Navigation.InsertPageBefore(detail, stack[index + 1]);
            }
        }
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
    /// takes it away again each time it changes. The pager of the pages, there once they are laid out, loses the
    /// highlight of its focus.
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
        // A key with nothing in focus gives the focus to the pager of the pages, which Android would cover with its grey
        // highlight: the focus ring belongs to the controls
        if ((this._pages as Android.Views.ViewGroup)?.GetChildAt(0) is AndroidX.ViewPager2.Widget.ViewPager2 pager && pager.GetChildAt(0) is Android.Views.View rows)
            rows.DefaultFocusHighlightEnabled = false;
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
