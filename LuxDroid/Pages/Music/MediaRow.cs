// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Design;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages.Music;

/// <summary>
/// A row of a list of the music tabs, for the <see cref="MediaItem"/> it is bound to: a track with its number is a
/// track row, a heading shows its title only, any other item is a media row
/// </summary>
public sealed class MediaRow : NativeView
{
    #region Class fields

    /// <summary>
    /// The images of the music server
    /// </summary>
    private readonly MusicServerImages _images;

    /// <summary>
    /// The row of Android, once built
    /// </summary>
    private MediaRowView? _view;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the row
    /// </summary>
    /// <param name="images">The images of the music server</param>
    public MediaRow(MusicServerImages images)
    {
        this._images = images;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        this._view = new MediaRowView(context.Context!, this._images, MusicServerImages.ROW_SIDE);
        this.Bind();
        return this._view;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();
        this.Bind();
        // A heading is not as tall as a row
        ((IView)this).InvalidateMeasure();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the item bound, once the row is built
    /// </summary>
    private void Bind()
    {
        if (this._view is null || this.BindingContext is not MediaItem item)
            return;

        if (item.Heading)
        {
            this._view.ShowHeading(item.Title);
            return;
        }

        this._view.Track = item.Number is not null;
        this._view.Number = item.Number;
        this._view.CoverShown = item.Icon is not null || item.ImageKey is not null;
        this._view.ShowCover(item.ImageKey, item.Icon ?? LuxIcons.TrackPlaceholder, item.Person);
        this._view.Tapped = () => item.Open?.Invoke();
        this._view.Removed = item.Remove is null ? null : () => _ = item.Remove();
        this._view.More = item.Actions.Count > 0 ? () => item.ShowActions(this._images) : null;
        this._view.ShowRow(item.Title, item.Subtitle, item.Trailing, item.Opens, item.Current, item.Played, item.Chosen, item.Elapsed);
    }

    #endregion
}
