// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Animation;
using Android.Content;
using Android.Graphics;
using Android.Widget;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;
using Paint = Android.Graphics.Paint;

namespace LuxDroid.Design;

/// <summary>
/// A control that is on or off, drawn by a compound button of Android, which keeps its role, its keys and its
/// accessibility; a disabled one fades
/// </summary>
public abstract class Toggle : NativeView
{
    #region Class fields

    /// <summary>
    /// Whether it is on
    /// </summary>
    private bool _on;

    /// <summary>
    /// The view of Android, once built
    /// </summary>
    private CompoundButton? _view;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the control, off
    /// </summary>
    protected Toggle()
    {
        DisabledFade.Apply(this);
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised when the control turns on or off, by the user or by <see cref="IsToggled"/>
    /// </summary>
    public event EventHandler<ToggledEventArgs>? Toggled;

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        this._view = this.Create(context.Context!);
        this._view.Checked = this._on;
        // Clickable and focusable, so that a tap on the button toggles it
        this._view.Clickable = true;
        this._view.Focusable = true;
        this._view.CheckedChange += (_, change) =>
        {
            if (change.IsChecked != this._on)
                this.IsToggled = change.IsChecked;
        };
        return this._view;
    }

    #endregion

    #region Protected methods

    /// <summary>
    /// Creates the compound button that draws the control
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <returns>The button</returns>
    protected abstract CompoundButton Create(Context context);

    #endregion

    #region Properties

    /// <summary>
    /// Whether it is on
    /// </summary>
    public bool IsToggled
    {
        get { return this._on; }
        set
        {
            if (value == this._on)
                return;
            this._on = value;
            if (this._view is not null)
                this._view.Checked = value;
            this.Toggled?.Invoke(this, new ToggledEventArgs(value));
        }
    }

    #endregion
}

/// <summary>
/// The switch: a track of 40 by 20, off a hairline of <c>line</c> with a squircle thumb of 16 outlined at its left; on a
/// thread of light with the thumb in <c>accent</c> and its glow at its right. The thumb moves in <c>motion.yard</c>.
/// </summary>
public sealed class Switch : Toggle
{
    #region Protected methods

    /// <inheritdoc />
    protected override CompoundButton Create(Context context)
    {
        return new SwitchView(context);
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The compound button of Android that draws the switch
    /// </summary>
    private sealed class SwitchView : CompoundButton
    {
        #region Constants

        /// <summary>
        /// The width of the track
        /// </summary>
        private const double TRACK_WIDTH = 40;

        /// <summary>
        /// The side of the thumb
        /// </summary>
        private const double THUMB = 16;

        /// <summary>
        /// The room of the glow at each side of the track
        /// </summary>
        private const double GLOW_ROOM = 8;

        #endregion

        #region Class fields

        /// <summary>
        /// The paint of the track and of the thumb
        /// </summary>
        private readonly Paint _paint = new Paint(PaintFlags.AntiAlias);

        /// <summary>
        /// Where the thumb is, from 0 at the left to 1 at the right
        /// </summary>
        private float _position;

        /// <summary>
        /// The move of the thumb under way; null for none
        /// </summary>
        private ValueAnimator? _move;

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the switch
        /// </summary>
        /// <param name="context">The context of Android</param>
        public SwitchView(Context context)
            : base(context)
        {
            this.SetButtonDrawable(null);
            this.Background = null;
            LuxPaint.Glowing(this);
        }

        #endregion

        #region Public methods

        /// <inheritdoc />
        public override bool Checked
        {
            get { return base.Checked; }
            set
            {
                bool changed = value != base.Checked;

                base.Checked = value;
                if (changed)
                    this.Move(value ? 1f : 0f);
            }
        }

        #endregion

        #region Protected methods

        /// <inheritdoc />
        public override Java.Lang.ICharSequence? AccessibilityClassNameFormatted => new Java.Lang.String("android.widget.Switch");

        /// <inheritdoc />
        protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
        {
            Context context = this.Context!;

            this.SetMeasuredDimension(
                ResolveSize(context.Px(TRACK_WIDTH + 2 * GLOW_ROOM), widthMeasureSpec), ResolveSize(context.Px(LuxSizes.TouchMin), heightMeasureSpec));
        }

        /// <inheritdoc />
        protected override void OnDraw(Canvas canvas)
        {
            Context context = this.Context!;
            float left = context.Px(GLOW_ROOM);
            float width = context.Px(TRACK_WIDTH);
            float thumb = context.Px(THUMB);
            float middle = this.Height / 2f;
            float x = left + this._position * (width - thumb);
            float radius = context.Px(LuxShape.RadiusThumb);
            float hair = context.Px(LuxShape.StrokeHair);
            float light = context.Px(LuxShape.StrokeLight);
            Android.Graphics.Color accent = Natives.Native(Palette.Accent);

            this._paint.SetShader(null);
            this._paint.SetStyle(Android.Graphics.Paint.Style.Fill);
            this._paint.Color = Natives.Native(Palette.Line);
            this._paint.Alpha = (int)(255 * (1 - this._position));
            canvas.DrawRect(left, middle - hair / 2f, left + width, middle + hair / 2f, this._paint);
            this._paint.Alpha = (int)(255 * this._position);
            this._paint.SetShader(new LinearGradient(left, 0, left + width, 0, new Android.Graphics.Color(accent.R, accent.G, accent.B, (byte)0), accent, Shader.TileMode.Clamp!));
            canvas.DrawRect(left, middle - light / 2f, left + width, middle + light / 2f, this._paint);
            this._paint.SetShader(null);
            this._paint.Alpha = 255;

            if (this._position > 0)
            {
                this._paint.Color = accent;
                this._paint.Alpha = (int)(255 * this._position);
                LuxPaint.DrawGlowing(context, this._paint, paint => canvas.DrawRoundRect(x, middle - thumb / 2f, x + thumb, middle + thumb / 2f, radius, radius, paint));
            }
            if (this._position < 1)
            {
                float half = context.Px(LuxShape.StrokeControl) / 2f;
                int alpha = (int)(255 * (1 - this._position));

                this._paint.Color = Natives.Native(Palette.SurfaceBg);
                this._paint.Alpha = alpha;
                canvas.DrawRoundRect(x, middle - thumb / 2f, x + thumb, middle + thumb / 2f, radius, radius, this._paint);
                this._paint.SetStyle(Android.Graphics.Paint.Style.Stroke);
                this._paint.StrokeWidth = half * 2;
                this._paint.Color = Natives.Native(Palette.Text2);
                this._paint.Alpha = alpha;
                canvas.DrawRoundRect(x + half, middle - thumb / 2f + half, x + thumb - half, middle + thumb / 2f - half, radius, radius, this._paint);
            }
        }

        /// <inheritdoc />
        protected override void OnAttachedToWindow()
        {
            base.OnAttachedToWindow();
            this._move?.Cancel();
            this._position = this.Checked ? 1f : 0f;
        }

        #endregion

        #region Private methods

        /// <summary>
        /// Moves the thumb to <paramref name="target"/> in <c>motion.yard</c>; at once while the view is not shown
        /// </summary>
        /// <param name="target">Where the thumb goes, from 0 at the left to 1 at the right</param>
        private void Move(float target)
        {
            this._move?.Cancel();
            if (!this.IsShown)
            {
                this._position = target;
                this.Invalidate();
                return;
            }

            this._move = ValueAnimator.OfFloat(this._position, target)!;
            this._move.SetDuration((long)LuxMotion.Yard.Duration.TotalMilliseconds);
            this._move.SetInterpolator(new Android.Views.Animations.PathInterpolator(
                (float)LuxMotion.Yard.Curve.X1, (float)LuxMotion.Yard.Curve.Y1, (float)LuxMotion.Yard.Curve.X2, (float)LuxMotion.Yard.Curve.Y2));
            this._move.Update += (_, update) =>
            {
                this._position = (float)update.Animation.AnimatedValue!;
                this.Invalidate();
            };
            this._move.Start();
        }

        #endregion
    }

    #endregion
}

/// <summary>
/// The checkbox: a squircle of 18, off outlined in <c>line</c>, on filled with <c>accent</c> with the check in
/// <c>on-accent</c>
/// </summary>
public sealed class Checkbox : Toggle
{
    #region Protected methods

    /// <inheritdoc />
    protected override CompoundButton Create(Context context)
    {
        return new CheckboxView(context);
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The compound button of Android that draws the checkbox
    /// </summary>
    internal sealed class CheckboxView : CompoundButton
    {
        #region Constants

        /// <summary>
        /// The side of the box
        /// </summary>
        private const double BOX = 18;

        /// <summary>
        /// The side of the check
        /// </summary>
        private const double CHECK = 13;

        #endregion

        #region Class fields

        /// <summary>
        /// The paint of the box
        /// </summary>
        private readonly Paint _paint = new Paint(PaintFlags.AntiAlias);

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the checkbox
        /// </summary>
        /// <param name="context">The context of Android</param>
        public CheckboxView(Context context)
            : base(context)
        {
            this.SetButtonDrawable(null);
            this.Background = null;
        }

        #endregion

        #region Protected methods

        /// <inheritdoc />
        public override Java.Lang.ICharSequence? AccessibilityClassNameFormatted => new Java.Lang.String("android.widget.CheckBox");

        /// <inheritdoc />
        protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
        {
            int side = this.Context!.Px(LuxSizes.TouchMin);

            this.SetMeasuredDimension(ResolveSize(side, widthMeasureSpec), ResolveSize(side, heightMeasureSpec));
        }

        /// <inheritdoc />
        protected override void OnDraw(Canvas canvas)
        {
            Context context = this.Context!;
            float box = context.Px(BOX);
            float left = (this.Width - box) / 2f;
            float top = (this.Height - box) / 2f;
            float radius = context.Px(LuxShape.Checkbox.Radius);

            if (this.Checked)
            {
                Android.Graphics.Drawables.Drawable check = context.GetDrawable(Icons.Drawable(LuxIcons.Confirm))!.Mutate()!;
                int half = context.Px(CHECK) / 2;
                int x = this.Width / 2;
                int y = this.Height / 2;

                this._paint.SetStyle(Android.Graphics.Paint.Style.Fill);
                this._paint.Color = Natives.Native(Palette.Accent);
                canvas.DrawRoundRect(left, top, left + box, top + box, radius, radius, this._paint);
                check.SetTint(Natives.Native(Palette.OnAccent));
                check.SetBounds(x - half, y - half, x + half, y + half);
                check.Draw(canvas);
            }
            else
            {
                float half = context.Px(LuxShape.StrokeControl) / 2f;

                this._paint.SetStyle(Android.Graphics.Paint.Style.Stroke);
                this._paint.StrokeWidth = half * 2;
                this._paint.Color = Natives.Native(Palette.Line);
                canvas.DrawRoundRect(left + half, top + half, left + box - half, top + box - half, radius, radius, this._paint);
            }
        }

        #endregion
    }

    #endregion
}
