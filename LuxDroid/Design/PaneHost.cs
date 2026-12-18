// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Graphics.Drawables;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// The room a <see cref="PageContent"/> takes on the window: the whole content, or one of the two panes of a
/// <see cref="PaneHost"/>
/// </summary>
public enum PanePart
{
    /// <summary>
    /// The whole content, inside the margins of the frame
    /// </summary>
    Whole,

    /// <summary>
    /// The pane at the left, the master
    /// </summary>
    Master,

    /// <summary>
    /// The pane at the right, the detail
    /// </summary>
    Detail,
}

/// <summary>
/// The two panes of a landscape tablet, master and detail: two equal panes inside the margins of the frame, 72 apart,
/// with a vertical rule of <c>line</c> between them that fades downwards. Without a detail, the detail pane shows the
/// empty state without text. Each pane is a <see cref="PageContent"/> as a page shows it, with its own header, body and
/// fades, so a pane hosts what a page pushed on the stack shows.
/// </summary>
public sealed class PaneHost : Grid
{
    #region Constants

    /// <summary>
    /// The room between a pane and the rule
    /// </summary>
    internal const double HALF_GAP = LuxSpace.Space36;

    /// <summary>
    /// The distance of the top of the rule from the top of the content
    /// </summary>
    private const double RULE_TOP = LuxSpace.Space24;

    #endregion

    #region Class fields

    /// <summary>
    /// The measures of the window
    /// </summary>
    private readonly WindowMetrics _metrics;

    /// <summary>
    /// The master
    /// </summary>
    private readonly PageContent _master;

    /// <summary>
    /// The rule between the panes
    /// </summary>
    private readonly Rule _rule = new Rule { WidthRequest = LuxShape.StrokeHair, HorizontalOptions = LayoutOptions.Start, InputTransparent = true };

    /// <summary>
    /// The empty state of the detail pane, without text
    /// </summary>
    private readonly ListStatus _empty = new ListStatus();

    /// <summary>
    /// The detail; null while there is none
    /// </summary>
    private PageContent? _detail;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the panes, with the master and an empty detail
    /// </summary>
    /// <param name="master">The master</param>
    public PaneHost(PageContent master)
    {
        this._metrics = IPlatformApplication.Current!.Services.GetRequiredService<WindowMetrics>();
        this._master = master;
        this.SafeAreaEdges = SafeAreaEdges.None;
        this.ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)];
        master.Pane = PanePart.Master;
        this.Add(master, 0, 0);
        this.Add(this._empty, 1, 0);
        this.Add(this._rule, 1, 0);
        this.SizeChanged += (_, _) => this.Fit();
        WindowEdges.Follow(this, this.Fit);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Takes the master and the detail out of the panes, the master back to the whole content, so that a page can
    /// show each of them again
    /// </summary>
    public void Release()
    {
        this.Detail = null;
        this.Remove(this._master);
        this._master.Pane = PanePart.Whole;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Splits the content of the window into the two equal panes, as the window and its bars are now
    /// </summary>
    private void Fit()
    {
        WindowCover? edges = WindowEdges.Read();
        LuxFrame frame = this._metrics.Frame;
        double pane;
        double bottom;

        if (edges is null || this.Width <= 0)
            return;

        pane = (this.Width - edges.Bars.Left - edges.Bars.Right - frame.ContentLeft - frame.ContentRight - 2 * HALF_GAP) / 2;
        this.ColumnDefinitions[0].Width = new GridLength(edges.Bars.Left + frame.ContentLeft + pane + HALF_GAP);
        bottom = edges.Keyboard > 0 ? edges.Keyboard : LFrame.Reserved(edges, frame);
        this._rule.Margin = new Thickness(0, edges.Bars.Top + RULE_TOP, 0, bottom);
        this._empty.Margin = new Thickness(HALF_GAP, edges.Bars.Top, edges.Bars.Right + frame.ContentRight, bottom);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The detail, in the pane at the right; null shows the empty state. A new one takes the place of the one before,
    /// which leaves the panes.
    /// </summary>
    public PageContent? Detail
    {
        set
        {
            if (ReferenceEquals(value, this._detail))
                return;

            if (this._detail is not null)
            {
                this.Remove(this._detail);
                this._detail.Pane = PanePart.Whole;
            }
            this._detail = value;
            this._empty.IsVisible = value is null;
            if (value is null)
                return;

            value.Pane = PanePart.Detail;
            this.Add(value, 1, 0);
        }
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The rule between the panes: <c>line</c> at the top, fading to transparent at the bottom
    /// </summary>
    private sealed class Rule : NativeView
    {
        #region Internal methods

        /// <inheritdoc />
        protected internal override Android.Views.View Build(IMauiContext context)
        {
            Android.Graphics.Color line = Natives.Native(Palette.Line);

            return new Android.Views.View(context.Context!)
            {
                Background = new GradientDrawable(GradientDrawable.Orientation.TopBottom!, [line.ToArgb(), Android.Graphics.Color.Argb(0, line.R, line.G, line.B).ToArgb()]),
            };
        }

        #endregion
    }

    #endregion
}
