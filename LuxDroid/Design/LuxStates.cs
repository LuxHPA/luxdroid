// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Graphics.Drawables;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// The common states of an element without a background of its own: pressed, a veil of <c>text.1</c> at 9%
/// (<c>on-ribbon</c> on the ribbon) that fades in and out in <c>motion.press</c>; focused from the keyboard, a ring of <c>accent</c> 2 dp wide, 3 dp out from
/// the veil. Both stay within the bounds: a control keeps the room of the ring around its veil, and a row, whose veil
/// fills it, has its ring at its edge. The ripple of a background that Android or MAUI gives the element turns
/// transparent, its fill kept.
/// </summary>
public static class LuxStates
{
    #region Constants

    /// <summary>
    /// The opacity of the pressed veil
    /// </summary>
    private const float VEIL_ALPHA = 0.09f;

    /// <summary>
    /// The inset of the veil of a control from its bounds, the room of its focus ring
    /// </summary>
    private const double CONTROL_INSET = (LuxSizes.TouchMin - LuxSizes.IconButton) / 2;

    #endregion

    #region Public methods

    /// <summary>
    /// Gives a row its states: the veil over the whole row with the radius of a row
    /// </summary>
    /// <param name="view">The row</param>
    public static void Row(Android.Views.View view)
    {
        Give(view, LuxShape.Row.PressedRadius, 0, Palette.Text1);
    }

    /// <summary>
    /// Gives a control without a background, such as an icon button, its states: the veil inside the touch area, with
    /// the radius of a control
    /// </summary>
    /// <param name="view">The control</param>
    public static void Control(Android.Views.View view)
    {
        Give(view, LuxShape.RadiusControl, CONTROL_INSET, Palette.Text1);
    }

    /// <summary>
    /// Gives a control on the ribbon of the frame, such as a destination, its states: those of a control, with the veil
    /// in <c>on-ribbon</c>
    /// </summary>
    /// <param name="view">The control</param>
    public static void OnRibbon(Android.Views.View view)
    {
        Give(view, LuxShape.RadiusControl, CONTROL_INSET, Palette.OnRibbon);
    }

    /// <summary>
    /// Makes the row <paramref name="view"/> of MAUI tappable with the states of a row: the view of Android takes the
    /// click itself, so it shows as pressed
    /// </summary>
    /// <param name="view">The row</param>
    /// <param name="tapped">What a tap does</param>
    public static void OnTap(View view, Action tapped)
    {
        view.HandlerChanged += (_, _) =>
        {
            if (view.Handler?.PlatformView is not Android.Views.View native)
                return;

            Row(native);
            native.Clickable = true;
            native.Click += (_, _) => tapped();
        };
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Gives <paramref name="view"/> the drawable of the states in front, and a transparent ripple to its background
    /// </summary>
    /// <param name="view">The view</param>
    /// <param name="radius">The radius of the veil, in dp</param>
    /// <param name="inset">The inset of the veil from the edge, in dp</param>
    /// <param name="tint">The colour of the veil, at 9%</param>
    private static void Give(Android.Views.View view, double radius, double inset, ThemeColor tint)
    {
        Android.Content.Context context = view.Context!;
        GradientDrawable veil = new GradientDrawable();
        GradientDrawable ring = new GradientDrawable();
        StateListDrawable states = new StateListDrawable();
        int pixels = context.Px(inset);
        int duration = (int)LuxMotion.Press.Duration.TotalMilliseconds;

        veil.SetColor(Natives.Native(tint.Faded(VEIL_ALPHA)));
        veil.SetCornerRadius(context.Px(radius));
        ring.SetStroke(context.Px(LuxShape.StrokeLight), Natives.Native(Palette.Accent));
        ring.SetCornerRadius(context.Px(LuxShape.RadiusControl));
        states.AddState([Android.Resource.Attribute.StatePressed], new InsetDrawable(veil, pixels));
        states.AddState([Android.Resource.Attribute.StateFocused], new InsetDrawable(ring, context.Px(Math.Max(0, inset - LuxShape.FocusOffset))));
        states.SetEnterFadeDuration(duration);
        states.SetExitFadeDuration(duration);
        view.Foreground = states;
        (view.Background as RippleDrawable)?.SetColor(Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent));
    }

    #endregion
}

/// <summary>
/// The disabled state of a control: it fades to the opacity of the design system
/// </summary>
public static class DisabledFade
{
    /// <summary>
    /// The opacity of a disabled control
    /// </summary>
    public const double OPACITY = 0.38;

    /// <summary>
    /// Gives <paramref name="control"/> the opacity of a disabled control while it is disabled
    /// </summary>
    /// <param name="control">The control</param>
    public static void Apply(VisualElement control)
    {
        control.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(VisualElement.IsEnabled))
                control.Opacity = control.IsEnabled ? 1 : OPACITY;
        };
    }
}
