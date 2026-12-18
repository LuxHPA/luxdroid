// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.ObjectModel;
using Android.Graphics.Drawables;
using AndroidX.RecyclerView.Widget;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// The rows of a list move by dragging them after a long press, up and down among the rows; the heading of the list
/// stays first. The dragged row is lifted, on <c>surface.1</c> with the ring in <c>rule</c>, and moves in the rows of
/// the list while the finger moves; once it is dropped the list tells the index it started from and the one it
/// arrived at.
/// </summary>
/// <typeparam name="T">The rows</typeparam>
public sealed class RowDrag<T> : ItemTouchHelper.Callback
{
    #region Class fields

    /// <summary>
    /// The list
    /// </summary>
    private readonly CollectionView _list;

    /// <summary>
    /// The rows of the list
    /// </summary>
    private readonly ObservableCollection<T> _rows;

    /// <summary>
    /// What a row dropped somewhere else does, from the index it started from to the one it arrived at
    /// </summary>
    private readonly Action<int, int> _moved;

    /// <summary>
    /// The index the dragged row started from; -1 without a drag
    /// </summary>
    private int _from = -1;

    /// <summary>
    /// The index the dragged row is at
    /// </summary>
    private int _to;

    /// <summary>
    /// The background of the dragged row before it was lifted
    /// </summary>
    private Drawable? _resting;

    #endregion

    #region Constructor

    /// <summary>
    /// Lets the rows of <paramref name="list"/> move by dragging, on each view of the list Android gives it
    /// </summary>
    /// <param name="list">The list</param>
    /// <param name="rows">The rows of the list, its source</param>
    /// <param name="moved">What a row dropped somewhere else does, from the index it started from to the one it
    /// arrived at</param>
    public RowDrag(CollectionView list, ObservableCollection<T> rows, Action<int, int> moved)
    {
        ItemTouchHelper helper = new ItemTouchHelper(this);

        this._list = list;
        this._rows = rows;
        this._moved = moved;
        list.HandlerChanged += (_, _) => helper.AttachToRecyclerView(list.Handler?.PlatformView as RecyclerView);
    }

    #endregion

    #region Public methods

    /// <inheritdoc />
    public override int GetMovementFlags(RecyclerView recyclerView, RecyclerView.ViewHolder viewHolder)
    {
        int index = this.IndexOf(viewHolder);

        return index >= 0 && index < this._rows.Count ? MakeMovementFlags(ItemTouchHelper.Up | ItemTouchHelper.Down, 0) : 0;
    }

    /// <inheritdoc />
    public override bool OnMove(RecyclerView recyclerView, RecyclerView.ViewHolder viewHolder, RecyclerView.ViewHolder target)
    {
        int from = this.IndexOf(viewHolder);
        int to = this.IndexOf(target);

        if (from < 0 || from >= this._rows.Count || to < 0 || to >= this._rows.Count)
            return false;

        this._rows.Move(from, to);
        this._to = to;
        return true;
    }

    /// <inheritdoc />
    public override void OnSelectedChanged(RecyclerView.ViewHolder? viewHolder, int actionState)
    {
        base.OnSelectedChanged(viewHolder, actionState);
        if (viewHolder is not null && actionState == ItemTouchHelper.ActionStateDrag)
        {
            Android.Content.Context context = viewHolder.ItemView.Context!;
            GradientDrawable lifted = new GradientDrawable();

            lifted.SetColor(Natives.Native(Palette.Surface1));
            lifted.SetCornerRadius(context.Px(LuxShape.RadiusCover));
            lifted.SetStroke(context.Px(LuxShape.StrokeHair), Natives.Native(Palette.Rule));
            this._resting = viewHolder.ItemView.Background;
            viewHolder.ItemView.Background = lifted;
            this._from = this.IndexOf(viewHolder);
            this._to = this._from;
        }
    }

    /// <inheritdoc />
    public override void ClearView(RecyclerView recyclerView, RecyclerView.ViewHolder viewHolder)
    {
        int from = this._from;

        base.ClearView(recyclerView, viewHolder);
        viewHolder.ItemView.Background = this._resting;
        this._resting = null;
        this._from = -1;
        if (from >= 0 && from != this._to)
            this._moved(from, this._to);
    }

    /// <inheritdoc />
    public override void OnSwiped(RecyclerView.ViewHolder viewHolder, int direction)
    {
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The index in the rows of the row of <paramref name="viewHolder"/>: the heading of the list comes before the rows
    /// </summary>
    /// <param name="viewHolder">The row on screen</param>
    /// <returns>The index; -1 for the heading</returns>
    private int IndexOf(RecyclerView.ViewHolder viewHolder)
    {
        return viewHolder.BindingAdapterPosition - (this._list.Header is null ? 0 : 1);
    }

    #endregion
}
