// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Design.Geometry;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// The header of a page: a row <c>header.min</c> high with the tapered title at the left, on the bottom of the row, and
/// up to three icon buttons at the right, such as sort and add. Scrolled, the title steps down to
/// <c>type.display-sm</c> and the row to 48. It has no background of its own. A search page has the search field in
/// the place of the title; a page with neither a title nor buttons has no header. The header of a detail, whose title
/// stands in the body, lies over the top of the body on <c>surface.bg</c>, scrolled from the start, and shows once the
/// title of the body scrolled under it.
/// </summary>
public sealed class PageHeader : Grid
{
    #region Constants

    /// <summary>
    /// The height of the row of a page scrolled
    /// </summary>
    internal const double SCROLLED_ROW = 48;

    /// <summary>
    /// How far the header reaches past the end of the content: the touch area of the last button ends there, so that
    /// its icon lines up with the end of the content
    /// </summary>
    internal const double REACH = (LuxSizes.TouchMin - LuxSizes.Icon) / 2;

    #endregion

    #region Class fields

    /// <summary>
    /// The title; null for a header without it
    /// </summary>
    private readonly TaperTitle? _title;

    /// <summary>
    /// The field in the place of the title; null for a header without it
    /// </summary>
    private View? _field;

    /// <summary>
    /// The header lies over the top of the body and shows only once the title of the body scrolled under it
    /// </summary>
    private readonly bool _overBody;

    /// <summary>
    /// The buttons at the right
    /// </summary>
    private readonly HorizontalStackLayout _actions = new HorizontalStackLayout { VerticalOptions = LayoutOptions.End };

    /// <summary>
    /// The largest step of the title for the window: <c>type.display-md</c> on a landscape phone
    /// </summary>
    private LuxTypeStyle _largest = LuxType.Display;

    /// <summary>
    /// The height of the row of the page at the top, <c>header.min</c> of the frame
    /// </summary>
    private double _row = LuxFrame.Phone.HeaderMin;

    /// <summary>
    /// The page under the header is scrolled
    /// </summary>
    private bool _scrolled;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the header
    /// </summary>
    /// <param name="title">The title; null for a header without it</param>
    /// <param name="overBody">The header lies over the top of the body and shows only once the title of the body
    /// scrolled under it, as the header of a detail</param>
    public PageHeader(string? title, bool overBody = false)
    {
        this.ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)];
        this.HeightRequest = this._row;
        if (title is not null)
        {
            this._title = new TaperTitle { Text = title, Largest = this._largest, VerticalOptions = LayoutOptions.End, Margin = new Thickness(0, 0, REACH, 0) };
            this.Add(this._title, 0, 0);
        }
        this.Add(this._actions, 1, 0);
        this._overBody = overBody;
        this._scrolled = overBody;
        this.IsVisible = title is not null && !overBody;
        if (overBody)
        {
            this.VerticalOptions = LayoutOptions.Start;
            // It covers the glow of a tile at the left edge of the body too
            this.Padding = new Thickness(TileView.Reach, 0, 0, 0);
            this.Themed(BackgroundColorProperty, Palette.SurfaceBg);
        }
        this.Show();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Adds a button at the right, after those already there
    /// </summary>
    /// <param name="action">The button</param>
    public void AddAction(View action)
    {
        this._actions.Add(action);
        this.IsVisible = true;
    }

    #endregion

    #region Internal methods

    /// <summary>
    /// Follows the scrolling of the page: the row steps down once the content scrolled past the room it gives, and
    /// back up with the content at the top, so that the content the row gives room to does not bring it back up
    /// </summary>
    /// <param name="offset">How far the content is scrolled</param>
    internal void Follow(double offset)
    {
        bool scrolled = this._title is not null && (this._scrolled ? offset > 0 : offset > this._row - SCROLLED_ROW);

        if (this._overBody || scrolled == this._scrolled)
            return;
        this._scrolled = scrolled;
        this.Show();
    }

    /// <summary>
    /// Takes the measures of the frame of <paramref name="window"/>
    /// </summary>
    /// <param name="window">The class of the window</param>
    internal void Fit(WindowClass window)
    {
        this._row = LuxFrame.For(window).HeaderMin;
        this._largest = window == WindowClass.PhoneLandscape ? LuxType.DisplayMd : LuxType.Display;
        this.Show();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the row and the title as tall as the scrolling of the page wants them
    /// </summary>
    private void Show()
    {
        this.HeightRequest = this._scrolled ? SCROLLED_ROW : this._row;
        if (this._title is not null)
            this._title.Largest = this._scrolled ? LuxType.DisplaySm : this._largest;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The header lies over the top of the body and shows only once the title of the body scrolled under it
    /// </summary>
    internal bool OverBody
    {
        get { return this._overBody; }
    }

    /// <summary>
    /// The title, once the page read it
    /// </summary>
    public string Title
    {
        set { this._title?.Text = value; }
    }

    /// <summary>
    /// The field in the place of the title, such as the search field of a search page
    /// </summary>
    public View Field
    {
        set
        {
            value.VerticalOptions = LayoutOptions.End;
            value.Margin = new Thickness(0, 0, REACH, 0);
            this._field = value;
            this.Add(value, 0, 0);
            this.IsVisible = true;
        }
    }

    /// <summary>
    /// Whether the actions show; a list that failed hides them
    /// </summary>
    public bool ActionsShown
    {
        set { this._actions.IsVisible = value; }
    }

    /// <summary>
    /// The field shows in the place of the title; false shows the title, with the field hidden
    /// </summary>
    public bool FieldShown
    {
        set
        {
            this._field?.IsVisible = value;
            this._title?.IsVisible = !value;
        }
    }

    #endregion
}
