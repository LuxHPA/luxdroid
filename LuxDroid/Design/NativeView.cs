// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

namespace LuxDroid.Design;

/// <summary>
/// A view of MAUI drawn by a view of Android it builds itself: a page creates it in a fraction of the time of the same
/// view made of views of MAUI, each of which takes a handler of its own
/// </summary>
public abstract class NativeView : View
{
    #region Internal methods

    /// <summary>
    /// Builds the view of Android, with the state the view has now; a view built again replaces the one before
    /// </summary>
    /// <param name="context">The context of MAUI, for the views of MAUI the view of Android holds</param>
    /// <returns>The view of Android</returns>
    protected internal abstract Android.Views.View Build(IMauiContext context);

    #endregion
}

/// <summary>
/// The handler of every <see cref="NativeView"/>
/// </summary>
public sealed class NativeViewHandler : Microsoft.Maui.Handlers.ViewHandler<NativeView, Android.Views.View>
{
    #region Constructor

    /// <summary>
    /// Creates the handler
    /// </summary>
    public NativeViewHandler()
        : base(ViewMapper)
    {
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override Android.Views.View CreatePlatformView()
    {
        return this.VirtualView.Build(this.MauiContext!);
    }

    #endregion
}

/// <summary>
/// A row or a column of views of Android that takes the whole width it is offered, so that what follows the stretched
/// child of a row stands at the end; enabled or disabled anew, its children are as well
/// </summary>
public class WideLayout : Android.Widget.LinearLayout
{
    #region Constructor

    /// <summary>
    /// Creates the layout; the children of a row are centred in its height
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="orientation">A row or a column</param>
    public WideLayout(Android.Content.Context context, Android.Widget.Orientation orientation = Android.Widget.Orientation.Horizontal)
        : base(context)
    {
        this.Orientation = orientation;
        if (orientation == Android.Widget.Orientation.Horizontal)
            this.SetGravity(Android.Views.GravityFlags.CenterVertical);
    }

    #endregion

    #region Public methods

    /// <inheritdoc />
    public override bool Enabled
    {
        get { return base.Enabled; }
        set
        {
            if (value == base.Enabled)
                return;
            base.Enabled = value;
            for (int index = 0; index < this.ChildCount; index++)
                this.GetChildAt(index)!.Enabled = value;
        }
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        if (MeasureSpec.GetMode(widthMeasureSpec) == Android.Views.MeasureSpecMode.AtMost)
            widthMeasureSpec = MeasureSpec.MakeMeasureSpec(MeasureSpec.GetSize(widthMeasureSpec), Android.Views.MeasureSpecMode.Exactly);
        base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
    }

    #endregion
}
