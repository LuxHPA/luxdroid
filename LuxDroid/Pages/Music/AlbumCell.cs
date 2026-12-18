// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Design;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages.Music;

/// <summary>
/// A cell of a grid of albums, for the <see cref="MediaItem"/> it is bound to: a tap does what a tap on its row does,
/// a long press opens the action sheet of the row
/// </summary>
public sealed class AlbumCell : NativeView
{
    #region Class fields

    /// <summary>
    /// The images of the music server
    /// </summary>
    private readonly MusicServerImages _images;

    /// <summary>
    /// The cell of Android, once built
    /// </summary>
    private AlbumCellView? _view;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the cell
    /// </summary>
    /// <param name="images">The images of the music server</param>
    public AlbumCell(MusicServerImages images)
    {
        this._images = images;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        this._view = new AlbumCellView(context.Context!, this._images, MusicServerImages.CARD_SIDE);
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
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the item bound, once the cell is built
    /// </summary>
    private void Bind()
    {
        if (this._view is null || this.BindingContext is not MediaItem item)
            return;

        this._view.Show(
            item.Title, item.Subtitle, item.Trailing, item.ImageKey, item.Icon ?? LuxIcons.Album, item.Current, item.Chosen, () => item.Open?.Invoke(),
            item.Actions.Count > 0 ? () => item.ShowActions(this._images) : null);
    }

    #endregion
}
