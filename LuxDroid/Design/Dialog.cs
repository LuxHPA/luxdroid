// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using Microsoft.Maui.Platform;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// A dialog over the window: centred on <c>surface.1</c> with the radius of a sheet and the ring of <c>rule</c>, 28 dp
/// from the sides and at most 400 dp wide, over the scrim. The title in <c>type.display-sm</c>, the body, then the
/// actions at the end: the ghost button that cancels and the button that accepts. Cancel, a tap on the scrim and Back
/// cancel it; it appears in <c>motion.ignite</c>, fading in from 0.96, and goes in <c>motion.off</c>.
/// </summary>
public abstract class Dialog : Android.App.Dialog
{
    #region Constants

    /// <summary>
    /// The distance of the dialog from the sides of the window
    /// </summary>
    private const double MARGIN = 28;

    /// <summary>
    /// The widest dialog
    /// </summary>
    private const double MAX_WIDTH = 400;

    #endregion

    #region Class fields

    /// <summary>
    /// The card of the dialog
    /// </summary>
    private readonly LinearLayout _card;

    /// <summary>
    /// The dialog was accepted
    /// </summary>
    private bool _accepted;

    /// <summary>
    /// The dialog is going away
    /// </summary>
    private bool _closing;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the dialog
    /// </summary>
    /// <param name="context">The context of Android, the activity</param>
    /// <param name="title">The title</param>
    /// <param name="body">What stands between the title and the actions</param>
    /// <param name="cancel">The text of the ghost button that cancels</param>
    /// <param name="accept">The button that accepts</param>
    protected Dialog(Context context, string title, Android.Views.View body, string cancel, Button accept)
        : base(context)
    {
        ScrimView scrim = new ScrimView(context);
        LinearLayout actions = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        GradientDrawable face = new GradientDrawable();
        Button dismiss = new Button(cancel) { Ghost = true };
        TaperTitleView heading = new TaperTitleView(context, LuxType.DisplaySm) { Title = title };
        int padding = context.Px(LuxSpace.Space24);
        int ring = context.Px(Button.RING_ROOM);
        Android.Graphics.Color scrimColor = Natives.Native(Palette.Scrim);

        face.SetColor(Natives.Native(Palette.Surface1));
        face.SetCornerRadius(context.Px(LuxShape.RadiusSheet));
        face.SetStroke(context.Px(LuxShape.StrokeHair), Natives.Native(Palette.Rule));
        this._card = new LinearLayout(context) { Orientation = Orientation.Vertical, Background = face, Clickable = true };
        this._card.Elevation = context.Px(LuxElevation.Dialog.Light[0].Y);
        this._card.SetPadding(padding, padding, padding, context.Px(LuxSpace.Space20));

        this._card.AddView(heading);
        this._card.AddView(body);

        // The faces of the buttons line up with the end of the card, the distance between them is the one of the actions
        dismiss.Clicked += (_, _) => this.Cancel();
        accept.Clicked += (_, _) => this.Accept();
        actions.SetGravity(GravityFlags.End);
        actions.AddView(dismiss.Native(context));
        actions.AddView(accept.Native(context), new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
        {
            MarginStart = context.Px(ActionRow.GAP) - 2 * ring,
        });
        this._card.AddView(actions, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            MarginEnd = -ring,
        });

        scrim.AddView(this._card, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, GravityFlags.Center));
        scrim.Click += (_, _) => this.Cancel();
        this.RequestWindowFeature((int)WindowFeatures.NoTitle);
        this.SetContentView(scrim);
        this.SetCanceledOnTouchOutside(true);
        this.Window!.SetBackgroundDrawable(new ColorDrawable(Android.Graphics.Color.Transparent));
        this.Window.SetLayout(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
        this.Window.SetWindowAnimations(0);
        this.Window.AddFlags(WindowManagerFlags.DimBehind);
        // The scrim of the design system is near black: the dim of the window gives it with its opacity
        this.Window.SetDimAmount(scrimColor.A / 255f);
        this.DismissEvent += (_, _) => this.Closed(this._accepted);
    }

    #endregion

    #region Public methods

    /// <inheritdoc />
    public override void Dismiss()
    {
        if (this._closing)
            return;
        this._closing = true;
        if (!this._card.IsAttachedToWindow)
        {
            base.Dismiss();
            return;
        }
        this._card.Animate()!
            .Alpha(0f)
            .SetDuration((long)LuxMotion.Off.Duration.TotalMilliseconds)
            .SetInterpolator(Natives.Interpolator(LuxMotion.Off.Curve))!
            .WithEndAction(new Java.Lang.Runnable(() => base.Dismiss()))!
            .Start();
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnStart()
    {
        base.OnStart();
        this._card.Alpha = 0f;
        this._card.ScaleX = (float)LuxMotion.PopupScale;
        this._card.ScaleY = (float)LuxMotion.PopupScale;
        this._card.Animate()!
            .Alpha(1f).ScaleX(1f).ScaleY(1f)
            .SetDuration((long)LuxMotion.Ignite.Duration.TotalMilliseconds)
            .SetInterpolator(Natives.Interpolator(LuxMotion.Ignite.Curve))!
            .Start();
    }

    /// <summary>
    /// Closes the dialog as accepted
    /// </summary>
    protected void Accept()
    {
        this._accepted = true;
        this.Dismiss();
    }

    /// <summary>
    /// The dialog went away
    /// </summary>
    /// <param name="accepted">Whether it was accepted; otherwise it was cancelled</param>
    protected abstract void Closed(bool accepted);

    #endregion

    #region Nested classes

    /// <summary>
    /// The window of the dialog, as wide as the screen: it holds the card 28 dp from its sides, at most 400 dp wide, and
    /// a tap beside the card cancels the dialog
    /// </summary>
    private sealed class ScrimView : FrameLayout
    {
        /// <summary>
        /// Creates the view
        /// </summary>
        /// <param name="context">The context of Android</param>
        public ScrimView(Context context)
            : base(context)
        {
        }

        /// <inheritdoc />
        protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
        {
            Context context = this.Context!;
            int width = MeasureSpec.GetSize(widthMeasureSpec);
            int card = Math.Min(width - 2 * context.Px(MARGIN), context.Px(MAX_WIDTH));
            int side = (width - card) / 2;

            this.SetPadding(side, 0, side, 0);
            base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
        }
    }

    #endregion
}

/// <summary>
/// The dialog that asks to confirm an action: the title, the text in 14 on 20 in <c>text.2</c>, and the action, in
/// <c>error</c> when it destroys something
/// </summary>
public sealed class ConfirmDialog : Dialog
{
    #region Constants

    /// <summary>
    /// The size of the text
    /// </summary>
    private const float TEXT_SIZE = 14;

    /// <summary>
    /// The height of a line of the text
    /// </summary>
    private const double LINE_HEIGHT = 20;

    /// <summary>
    /// The room above the text
    /// </summary>
    private const double TEXT_TOP = 10;

    /// <summary>
    /// The room below the text, above the actions
    /// </summary>
    private const double TEXT_BOTTOM = 22;

    #endregion

    #region Class fields

    /// <summary>
    /// Completes with whether the action was confirmed
    /// </summary>
    private readonly TaskCompletionSource<bool> _answer = new TaskCompletionSource<bool>();

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the dialog
    /// </summary>
    /// <param name="context">The context of Android, the activity</param>
    /// <param name="title">The title</param>
    /// <param name="body">The text</param>
    /// <param name="accept">The button of the action</param>
    /// <param name="cancel">The text of the ghost button that cancels</param>
    private ConfirmDialog(Context context, string title, TextView body, Button accept, string cancel)
        : base(context, title, body, cancel, accept)
    {
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Asks to confirm an action
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="text">The text</param>
    /// <param name="accept">The text of the action</param>
    /// <param name="cancel">The text of the ghost button that cancels</param>
    /// <param name="destructive">Whether the action destroys something</param>
    /// <returns>Whether the user confirmed; false when no activity is in front</returns>
    public static Task<bool> AskAsync(string title, string text, string accept, string cancel, bool destructive)
    {
        Android.App.Activity? activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity;
        TextView body;
        ConfirmDialog dialog;

        if (activity is null)
            return Task.FromResult(false);

        body = new TextView(activity) { Text = text };
        Typography.ApplyFamily(body, LuxType.Body.Weight);
        body.SetTextSize(Android.Util.ComplexUnitType.Sp, TEXT_SIZE);
        AndroidX.Core.Widget.TextViewCompat.SetLineHeight(body, (int)Math.Round(Android.Util.TypedValue.ApplyDimension(
            Android.Util.ComplexUnitType.Sp, (float)LINE_HEIGHT, activity.Resources!.DisplayMetrics)));
        body.SetTextColor(Natives.Native(Palette.Text2));
        body.SetPadding(0, activity.Px(TEXT_TOP), 0, activity.Px(TEXT_BOTTOM));
        dialog = new ConfirmDialog(activity, title, body, new Button(accept) { Destructive = destructive }, cancel);
        dialog.Show();
        return dialog._answer.Task;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void Closed(bool accepted)
    {
        this._answer.TrySetResult(accepted);
    }

    #endregion
}

/// <summary>
/// The dialog that asks for a text: the title and a text field with the focus and the keyboard open, the dialog above
/// the keyboard; the key of the keyboard accepts as the button does
/// </summary>
public sealed class PromptDialog : Dialog
{
    #region Constants

    /// <summary>
    /// The room above the field
    /// </summary>
    private const double FIELD_TOP = 16;

    /// <summary>
    /// The room below the field, above the actions
    /// </summary>
    private const double FIELD_BOTTOM = 22;

    #endregion

    #region Class fields

    /// <summary>
    /// The field
    /// </summary>
    private readonly TextField _field;

    /// <summary>
    /// Completes with the text; null when the dialog was cancelled
    /// </summary>
    private readonly TaskCompletionSource<string?> _answer = new TaskCompletionSource<string?>();

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the dialog
    /// </summary>
    /// <param name="context">The context of Android, the activity</param>
    /// <param name="title">The title</param>
    /// <param name="body">The room of the field</param>
    /// <param name="field">The field</param>
    /// <param name="accept">The button that accepts</param>
    /// <param name="cancel">The text of the ghost button that cancels</param>
    private PromptDialog(Context context, string title, Android.Views.View body, TextField field, Button accept, string cancel)
        : base(context, title, body, cancel, accept)
    {
        this._field = field;
        field.Submitted += this.Accept;
        this.Window!.SetSoftInputMode(SoftInput.StateAlwaysVisible | SoftInput.AdjustResize);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Asks for a text
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="label">The label of the field</param>
    /// <param name="accept">The text of the button that accepts</param>
    /// <param name="cancel">The text of the ghost button that cancels</param>
    /// <param name="text">The text the field starts with</param>
    /// <returns>The text as typed; null when the user cancelled, or no activity is in front</returns>
    public static Task<string?> AskAsync(string title, string label, string accept, string cancel, string? text = null)
    {
        Android.App.Activity? activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity;
        IMauiContext? context = Application.Current?.Windows[0].Handler?.MauiContext;
        TextField field;
        FrameLayout body;
        PromptDialog dialog;

        if (activity is null || context is null)
            return Task.FromResult<string?>(null);

        field = new TextField(label, text);
        body = new FrameLayout(activity);
        body.SetPadding(0, activity.Px(FIELD_TOP), 0, activity.Px(FIELD_BOTTOM));
        dialog = new PromptDialog(activity, title, body, field, new Button(accept), cancel);
        body.AddView(field.ToPlatform(context));
        dialog.Show();
        body.Post(field.StartTyping);
        return dialog._answer.Task;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void Closed(bool accepted)
    {
        this._answer.TrySetResult(accepted ? this._field.Value : null);
        this._field.DisconnectHandlers();
    }

    #endregion
}
