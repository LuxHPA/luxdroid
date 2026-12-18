// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Views;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace LuxDroid.Design;

/// <summary>
/// The handler of a <see cref="PageContent"/>: a layout of MAUI that hands the drag of the body to the view that scrolls
/// it as the finger stands where that view stood when the finger came down. The header steps down and up as the body
/// scrolls, which moves the view under the finger that drags it; a list or a scroll view of Android follows the finger in
/// its own coordinates and would read that move as a drag of the same length the other way, scrolling the body back
/// across the step of the header.
/// </summary>
public sealed class PageContentHandler : LayoutHandler
{
    #region Protected methods

    /// <inheritdoc />
    protected override LayoutViewGroup CreatePlatformView()
    {
        PageContent content = (PageContent)this.VirtualView;
        ScrollerTouches group = new ScrollerTouches(this.Context, content) { CrossPlatformLayout = content };

        // As every layout of MAUI, its children draw past its bounds
        group.SetClipChildren(false);
        return group;
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The layout of the content, which gives the drag of the view that scrolls the body the coordinates of that view as
    /// it stood when the gesture began
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="content">The content the layout shows</param>
    private sealed class ScrollerTouches(Context context, PageContent content) : LayoutViewGroup(context)
    {
        #region Class fields

        /// <summary>
        /// Where a view stands in the window, in pixels
        /// </summary>
        private readonly int[] _location = new int[2];

        /// <summary>
        /// The view that scrolls the body under the gesture under way; null between gestures
        /// </summary>
        private Android.Views.View? _scroller;

        /// <summary>
        /// Where the view that scrolls the body stood in the window when the gesture began, in pixels from the top
        /// </summary>
        private int _top;

        #endregion

        #region Public methods

        /// <inheritdoc />
        public override bool DispatchTouchEvent(MotionEvent? touch)
        {
            int moved = 0;
            bool handled;

            if (touch is null)
                return base.DispatchTouchEvent(touch);
            if (touch.ActionMasked == MotionEventActions.Down)
            {
                this._scroller = content.PlatformScroller;
                this._scroller?.GetLocationInWindow(this._location);
                this._top = this._location[1];
            }
            if (this._scroller is not null && content.ScrollerDragged)
            {
                this._scroller.GetLocationInWindow(this._location);
                moved = this._location[1] - this._top;
            }
            touch.OffsetLocation(0, moved);
            handled = base.DispatchTouchEvent(touch);
            touch.OffsetLocation(0, -moved);
            if (touch.ActionMasked is MotionEventActions.Up or MotionEventActions.Cancel)
                this._scroller = null;
            return handled;
        }

        #endregion
    }

    #endregion
}
