// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Design;
using LuxDroid.Localization;
using LuxHPA.Design.Geometry;

namespace LuxDroid.Pages;

/// <summary>
/// A page of the app: a shell around its <see cref="PageContent"/>, the header and the body inside the margins of the
/// frame, so a push or a pop draws and animates the whole page at once. The bar of NavigationPage stays hidden: it
/// lives outside the pages, changes as soon as a page appears and does not take part in the animation. An inner page,
/// in front, puts its way back at the top of the stem. A page without the header gives its body the whole room between
/// the bars of the system, for the pages that draw their own frame.
/// On a landscape tablet a master page (a list of Library, a search, the settings) shows two panes: its own content
/// and, at its right, the pages opened from it, the detail, one over the other as on the stack. The same page is the
/// detail in the pane or a page of the stack: a turn of the screen moves it, with its content and its state, from one
/// to the other. Back goes up the history of the detail first, then leaves the master.
/// </summary>
public abstract class AppPage : ContentPage
{
    #region Class fields

    /// <summary>
    /// What the page shows
    /// </summary>
    private readonly PageContent _content;

    /// <summary>
    /// The frame of the window, with the way back of the page in front
    /// </summary>
    private readonly LFrame _frame;

    /// <summary>
    /// The measures of the window, for its class
    /// </summary>
    private readonly WindowMetrics _metrics;

    /// <summary>
    /// The way back of the page, at the top of the stem; null for a page in the whole room between the bars
    /// </summary>
    private readonly FrameBack? _back;

    /// <summary>
    /// The page is inside its stack, with a way back: false for the first page of the stack
    /// </summary>
    private readonly bool _inner;

    /// <summary>
    /// The page is a master, with the detail at its right on a landscape tablet
    /// </summary>
    private readonly bool _master;

    /// <summary>
    /// The pages of the detail, the one shown last
    /// </summary>
    private readonly List<AppPage> _details = new List<AppPage>();

    /// <summary>
    /// The two panes, while the master shows them; null otherwise
    /// </summary>
    private PaneHost? _panes;

    /// <summary>
    /// The master whose detail the page is; null for a page of the stack
    /// </summary>
    private AppPage? _host;

    /// <summary>
    /// Marks the element of the master being chosen while it opens its page; null while none is
    /// </summary>
    private Action<bool>? _choosing;

    /// <summary>
    /// The page the chosen element opened, the first of the detail; null for none
    /// </summary>
    private AppPage? _chosenPage;

    /// <summary>
    /// Marks the element that opened <see cref="_chosenPage"/>; null for none
    /// </summary>
    private Action<bool>? _chosenMark;

    /// <summary>
    /// The page is shown, in front of its stack or in its pane
    /// </summary>
    private bool _shown;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page, inside the margins of the frame
    /// </summary>
    /// <param name="title">The title of the header; null for a page with a field in its place, as a search</param>
    /// <param name="inner">The page is inside its stack, with a way back: false only for the first page of the
    /// stack</param>
    /// <param name="titleInBody">The body carries the title, as a detail: the header lies over the body and shows
    /// once the title of the body scrolled under it</param>
    /// <param name="master">The page is a master: on a landscape tablet the pages opened from it show at its
    /// right</param>
    protected AppPage(string? title, bool inner = true, bool titleInBody = false, bool master = false)
        : this(new PageContent(new PageHeader(title, titleInBody)))
    {
        IStringLocalizer<AppTexts> texts = IPlatformApplication.Current!.Services.GetRequiredService<IStringLocalizer<AppTexts>>();

        this.Title = title ?? string.Empty;
        this._inner = inner;
        this._master = master;
        this._back = new FrameBack(texts["common.back"], this.GoBackAsync);
        this.FitPanes();
    }

    /// <summary>
    /// Creates a page in the whole room between the bars of the system, without the margins of the frame and without
    /// the way back on the stem, which only Back of Android leaves
    /// </summary>
    protected AppPage()
        : this(new PageContent(null))
    {
    }

    /// <summary>
    /// Creates the page around its content
    /// </summary>
    /// <param name="content">What the page shows</param>
    private AppPage(PageContent content)
    {
        IServiceProvider services = IPlatformApplication.Current!.Services;

        NavigationPage.SetHasNavigationBar(this, false);
        this.Themed(BackgroundColorProperty, Palette.SurfaceBg);
        this._frame = services.GetRequiredService<LFrame>();
        this._metrics = services.GetRequiredService<WindowMetrics>();
        this._content = content;
        base.Content = content;
    }

    #endregion

    #region Internal methods

    /// <summary>
    /// Opens <paramref name="page"/> from the page in front of its stack: a master on a landscape tablet shows it in
    /// its detail, over the pages there, or in their place when an element of the master opened it; otherwise the stack
    /// pushes it
    /// </summary>
    /// <param name="page">The page</param>
    /// <returns>A task that completes once the page opened</returns>
    internal Task OpenAsync(AppPage page)
    {
        if (this._choosing is not null)
        {
            this.Choose(page);
            if (this._panes is null)
                return this.Navigation.PushAsync(page);
        }
        else if (this._panes is null)
        {
            return this.Navigation.PushAsync(page);
        }

        this.Host(page);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Takes <paramref name="pages"/>, above the master on the stack, into its detail as the window turns to two
    /// panes: they leave the stack with their content here
    /// </summary>
    /// <param name="pages">The pages, the one in front last</param>
    internal void TakeDetail(IReadOnlyList<AppPage> pages)
    {
        foreach (AppPage page in pages)
        {
            page.Content = null;
            page._host = this;
            this._details.Add(page);
        }
        this.FitPanes();
        this.ShowDetail();
    }

    /// <summary>
    /// Gives back the pages of the detail as the window turns to one pane, each with its content, for the stack to
    /// push them over the master
    /// </summary>
    /// <returns>The pages, the one in front last</returns>
    internal IReadOnlyList<AppPage> GiveDetail()
    {
        List<AppPage> pages = new List<AppPage>(this._details);

        this._details.Clear();
        this.FitPanes();
        foreach (AppPage page in pages)
        {
            page._host = null;
            page.Content = page._content;
        }
        return pages;
    }

    /// <summary>
    /// Shows two panes on a landscape tablet for a master, one pane otherwise
    /// </summary>
    internal void FitPanes()
    {
        bool split = this._master && this._metrics.Class == WindowClass.TabletLandscape;

        if (split && this._panes is null)
        {
            base.Content = null;
            this._panes = new PaneHost(this._content);
            base.Content = this._panes;
            this.ShowDetail();
        }
        else if (!split && this._panes is not null)
        {
            base.Content = null;
            this._panes.Release();
            this._panes = null;
            base.Content = this._content;
            this._chosenMark?.Invoke(false);
        }
    }

    #endregion

    #region Protected methods

    /// <summary>
    /// Opens a page from an element of the page: on a landscape tablet a master marks the element as chosen while the
    /// page it opened stands first in its detail
    /// </summary>
    /// <param name="open">Opens the page</param>
    /// <param name="mark">Marks the element as chosen, or takes the mark away</param>
    /// <returns>A task that completes once the page opened</returns>
    protected async Task ChooseAsync(Func<Task> open, Action<bool> mark)
    {
        this._choosing = mark;
        try
        {
            await open();
        }
        finally
        {
            this._choosing = null;
        }
    }

    /// <summary>
    /// Closes the page: the detail goes up one page, the stack pops it
    /// </summary>
    /// <returns>A task that completes once the page closed</returns>
    protected Task CloseAsync()
    {
        if (this._host is not null)
        {
            this._host.CloseDetail();
            return Task.CompletedTask;
        }

        return this.Navigation.PopAsync();
    }

    /// <summary>
    /// The page is shown: in front of its stack, in its pane, or again after a tab, a page or the player covered it
    /// </summary>
    protected virtual void OnShown()
    {
    }

    /// <summary>
    /// The page is hidden: closed, or covered by another tab, another page or the player
    /// </summary>
    protected virtual void OnHidden()
    {
    }

    /// <inheritdoc />
    /// <remarks>
    /// The page in front gives the frame its way back, and its detail is shown with it
    /// </remarks>
    protected sealed override void OnAppearing()
    {
        base.OnAppearing();
        if (this._host is not null)
            return;

        this.FitPanes();
        this.ShowBack();
        this.Show();
    }

    /// <inheritdoc />
    protected sealed override void OnDisappearing()
    {
        base.OnDisappearing();
        if (this._host is null)
            this.Hide();
    }

    /// <inheritdoc />
    /// <remarks>
    /// A master goes up the history of its detail first
    /// </remarks>
    protected override bool OnBackButtonPressed()
    {
        if (this._details.Count == 0)
            return base.OnBackButtonPressed();

        if (!this._details[^1].SendBackButtonPressed())
            this.CloseDetail();
        return true;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Goes back one page, from the way back on the stem: Back of Android, which a page may take for itself, otherwise
    /// the page closes
    /// </summary>
    /// <returns>A task that completes once the page went back</returns>
    private async Task GoBackAsync()
    {
        if (!this.SendBackButtonPressed())
            await this.Navigation.PopAsync();
    }

    /// <summary>
    /// The element being chosen opens <paramref name="page"/>: the pages of the detail close, and the element stays
    /// marked while its page stands first in the detail
    /// </summary>
    /// <param name="page">The page the element opens</param>
    private void Choose(AppPage page)
    {
        foreach (AppPage closed in this._details)
            closed._host = null;
        if (this._details.Count > 0)
            this._details[^1].Hide();
        this._details.Clear();
        this._chosenMark?.Invoke(false);
        this._chosenPage = page;
        this._chosenMark = this._choosing;
    }

    /// <summary>
    /// Shows <paramref name="page"/> in the detail, over the pages there
    /// </summary>
    /// <param name="page">The page</param>
    private void Host(AppPage page)
    {
        if (this._details.Count > 0)
            this._details[^1].Hide();
        page.Content = null;
        page._host = this;
        this._details.Add(page);
        this.ShowDetail();
        if (this._shown)
            page.Show();
        this.ShowBack();
    }

    /// <summary>
    /// Closes the page in front of the detail; the one under it shows again
    /// </summary>
    private void CloseDetail()
    {
        AppPage closed = this._details[^1];

        this._details.RemoveAt(this._details.Count - 1);
        closed._host = null;
        closed.Hide();
        this.ShowDetail();
        if (this._shown && this._details.Count > 0)
            this._details[^1].Show();
        this.ShowBack();
    }

    /// <summary>
    /// Shows in the detail pane the page in front of the detail, or the empty state without one; the element that
    /// opened the first page stays marked while that page is there
    /// </summary>
    private void ShowDetail()
    {
        if (this._panes is null)
            return;

        this._panes.Detail = this._details.Count > 0 ? this._details[^1]._content : null;
        if (this._details.Count > 0 && ReferenceEquals(this._details[0], this._chosenPage))
            this._chosenMark?.Invoke(true);
        else
            this._chosenMark?.Invoke(false);
    }

    /// <summary>
    /// Gives the frame the way back of the page in front: an inner page, or a master with its detail, has it
    /// </summary>
    private void ShowBack()
    {
        if (this._host is null)
            this._frame.Back = this._back is not null && (this._inner || this._details.Count > 0) ? this._back : null;
    }

    /// <summary>
    /// The page shows, with the page in front of its detail
    /// </summary>
    private void Show()
    {
        if (this._shown)
            return;

        this._shown = true;
        this.OnShown();
        if (this._details.Count > 0)
            this._details[^1].Show();
    }

    /// <summary>
    /// The page hides, with the page in front of its detail
    /// </summary>
    private void Hide()
    {
        if (!this._shown)
            return;

        this._shown = false;
        this.OnHidden();
        if (this._details.Count > 0)
            this._details[^1].Hide();
    }

    #endregion

    #region Properties

    /// <summary>
    /// What the page shows: its header, its body, and the scrolling the header follows
    /// </summary>
    protected PageContent Contents
    {
        get { return this._content; }
    }

    /// <summary>
    /// The header of the page, for its buttons; only a page inside the margins of the frame has it
    /// </summary>
    protected PageHeader Header
    {
        get { return this._content.Header ?? throw new InvalidOperationException("The page has no header"); }
    }

    /// <summary>
    /// The body of the page, under the header; a new one replaces the one before
    /// </summary>
    protected View Body
    {
        set { this._content.Body = value; }
    }

    /// <summary>
    /// The page is still open: on its stack, also under another page, or in the detail of its master
    /// </summary>
    protected bool Open
    {
        get { return this._host is not null || this.Navigation.NavigationStack.Contains(this); }
    }

    /// <summary>
    /// The page and, for a master with two panes, the page in front of its detail: what shows of the page in front of
    /// its stack
    /// </summary>
    internal IEnumerable<Page> InFront
    {
        get
        {
            yield return this;
            if (this._panes is not null && this._details.Count > 0)
                yield return this._details[^1];
        }
    }

    /// <summary>
    /// The page is a master that shows the pages opened from it at its right on a landscape tablet
    /// </summary>
    internal bool Master
    {
        get { return this._master; }
    }

    #endregion
}
