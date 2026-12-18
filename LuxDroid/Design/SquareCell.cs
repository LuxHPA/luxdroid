// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Maui.Layouts;

namespace LuxDroid.Design;

/// <summary>
/// A room that lays its only child out as the largest square that fits in it, centered, in the same pass as the rest
/// of the page
/// </summary>
public sealed class SquareCell : Layout
{
    #region Properties

    /// <summary>
    /// The child laid out as a square
    /// </summary>
    public View Content
    {
        set
        {
            this.Clear();
            this.Add(value);
        }
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override ILayoutManager CreateLayoutManager()
    {
        return new SquareManager(this);
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// Measures and arranges the child of a <see cref="SquareCell"/>
    /// </summary>
    private sealed class SquareManager : ILayoutManager
    {
        #region Class fields

        /// <summary>
        /// The room
        /// </summary>
        private readonly SquareCell _cell;

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the manager of <paramref name="cell"/>
        /// </summary>
        /// <param name="cell">The room</param>
        public SquareManager(SquareCell cell)
        {
            this._cell = cell;
        }

        #endregion

        #region Public methods

        /// <inheritdoc />
        public Size Measure(double widthConstraint, double heightConstraint)
        {
            double side = Side(widthConstraint, heightConstraint);

            foreach (IView child in this._cell)
                child.Measure(side, side);
            return new Size(double.IsInfinity(widthConstraint) ? side : widthConstraint, double.IsInfinity(heightConstraint) ? side : heightConstraint);
        }

        /// <inheritdoc />
        public Size ArrangeChildren(Rect bounds)
        {
            double side = Side(bounds.Width, bounds.Height);
            Rect square = new Rect(bounds.X + (bounds.Width - side) / 2, bounds.Y + (bounds.Height - side) / 2, side, side);

            foreach (IView child in this._cell)
                child.Arrange(square);
            return bounds.Size;
        }

        #endregion

        #region Private methods

        /// <summary>
        /// The side of the square in a room of <paramref name="width"/> by <paramref name="height"/>; a side without
        /// a limit takes the other one
        /// </summary>
        /// <param name="width">The width of the room</param>
        /// <param name="height">The height of the room</param>
        /// <returns>The side</returns>
        private static double Side(double width, double height)
        {
            if (double.IsInfinity(width) && double.IsInfinity(height))
                return 0;
            if (double.IsInfinity(width))
                return height;
            if (double.IsInfinity(height))
                return width;
            return Math.Max(0, Math.Min(width, height));
        }

        #endregion
    }

    #endregion
}
