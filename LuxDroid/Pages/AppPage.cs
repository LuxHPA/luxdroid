using Microsoft.Extensions.Localization;
using LuxDroid.Design;
using LuxDroid.Localization;

namespace LuxDroid.Pages;

/// <summary>
/// A page of the app: a shell around its <see cref="PageContent"/>, the header and the body inside the margins of the
/// frame, so a push or a pop draws and animates the whole page at once. The bar of NavigationPage stays hidden: it
/// lives outside the pages, changes as soon as a page appears and does not take part in the animation. An inner page,
/// in front, puts its way back at the top of the stem. A page without the header gives its body the whole room between
/// the bars of the system, for the pages that draw their own frame.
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
    /// The way back of the page, at the top of the stem; null for the first page of its stack
    /// </summary>
    private readonly FrameBack? _back;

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
    protected AppPage(string? title, bool inner = true, bool titleInBody = false)
        : this(new PageHeader(title, titleInBody))
    {
        IStringLocalizer<AppTexts> texts = IPlatformApplication.Current!.Services.GetRequiredService<IStringLocalizer<AppTexts>>();

        this.Title = title ?? string.Empty;
        this._back = inner ? new FrameBack(texts["common.back"], this.GoBackAsync) : null;
    }

    /// <summary>
    /// Creates a page in the whole room between the bars of the system, without the margins of the frame and without
    /// the way back on the stem, which only Back of Android leaves
    /// </summary>
    protected AppPage()
        : this((PageHeader?)null)
    {
    }

    /// <summary>
    /// Creates the page around its content
    /// </summary>
    /// <param name="header">The header; null for a page in the whole room between the bars</param>
    private AppPage(PageHeader? header)
    {
        IServiceProvider services = IPlatformApplication.Current!.Services;

        NavigationPage.SetHasNavigationBar(this, false);
        this.Themed(BackgroundColorProperty, Palette.SurfaceBg);
        this._frame = services.GetRequiredService<LFrame>();
        this._content = new PageContent(header);
        base.Content = this._content;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    /// <remarks>
    /// The page in front gives the frame its way back
    /// </remarks>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        this._frame.Back = this._back;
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

    #endregion
}
