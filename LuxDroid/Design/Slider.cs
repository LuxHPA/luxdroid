// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Graphics;
using Android.Widget;
using LuxHPA.Design.Tokens;
using Paint = Android.Graphics.Paint;

namespace LuxDroid.Design;

/// <summary>
/// The slider: a track of <c>line</c> 2 dp high, the part travelled in <c>accent</c> with its glow, a squircle thumb of
/// 16 in <c>accent</c>, in a touch area 48 dp high. It moves by whole steps from 0 to <see cref="Maximum"/>, drawn by a
/// seek bar of Android, which keeps its keys and its accessibility; a disabled one fades.
/// </summary>
public sealed class Slider : NativeView
{
    #region Class fields

    /// <summary>
    /// The last step
    /// </summary>
    private double _maximum = 1;

    /// <summary>
    /// The step the thumb is on
    /// </summary>
    private double _value;

    /// <summary>
    /// The seek bar of Android, once built
    /// </summary>
    private SliderView? _view;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the slider
    /// </summary>
    public Slider()
    {
        DisabledFade.Apply(this);
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised when the value changes, by the user or by <see cref="Value"/>
    /// </summary>
    public event EventHandler<ValueChangedEventArgs>? ValueChanged;

    /// <summary>
    /// Raised when the user starts to drag the thumb
    /// </summary>
    public event EventHandler? DragStarted;

    /// <summary>
    /// Raised when the user lifts the thumb
    /// </summary>
    public event EventHandler? DragCompleted;

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        this._view = new SliderView(context.Context!) { Max = (int)Math.Round(this._maximum), Progress = (int)Math.Round(this._value) };
        this._view.ProgressChanged += (_, change) =>
        {
            if (change.FromUser)
                this.Value = change.Progress;
        };
        this._view.StartTrackingTouch += (_, _) => this.DragStarted?.Invoke(this, EventArgs.Empty);
        this._view.StopTrackingTouch += (_, _) => this.DragCompleted?.Invoke(this, EventArgs.Empty);
        return this._view;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The last step, a whole number
    /// </summary>
    public double Maximum
    {
        get { return this._maximum; }
        set
        {
            this._maximum = value;
            if (this._view is not null)
                this._view.Max = (int)Math.Round(value);
        }
    }

    /// <summary>
    /// The step the thumb is on, a whole number
    /// </summary>
    public double Value
    {
        get { return this._value; }
        set
        {
            double old = this._value;

            if (value == old)
                return;
            this._value = value;
            if (this._view is not null && this._view.Progress != (int)Math.Round(value))
                this._view.Progress = (int)Math.Round(value);
            this.ValueChanged?.Invoke(this, new ValueChangedEventArgs(old, value));
        }
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The seek bar of Android that draws the slider: Android places and moves the thumb, the view draws it
    /// </summary>
    private sealed class SliderView : SeekBar
    {
        #region Constants

        /// <summary>
        /// The side of the thumb
        /// </summary>
        private const double THUMB = 16;

        #endregion

        #region Class fields

        /// <summary>
        /// The paint of the track, of the part travelled and of the thumb
        /// </summary>
        private readonly Paint _paint = new Paint(PaintFlags.AntiAlias);

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the seek bar, with an empty thumb of the size of the one drawn, which Android uses to place it, and the
        /// room of half the thumb at each end of the track
        /// </summary>
        /// <param name="context">The context of Android</param>
        public SliderView(Context context)
            : base(context)
        {
            Android.Graphics.Drawables.GradientDrawable thumb = new Android.Graphics.Drawables.GradientDrawable();
            int side = context.Px(THUMB);

            thumb.SetSize(side, side);
            thumb.SetColor(Android.Graphics.Color.Transparent);
            this.SetThumb(thumb);
            this.ProgressDrawable = null;
            this.Background = null;
            this.SplitTrack = false;
            this.SetPadding(side / 2, 0, side / 2, 0);
            LuxPaint.Glowing(this);
        }

        #endregion

        #region Protected methods

        /// <inheritdoc />
        protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
        {
            this.SetMeasuredDimension(GetDefaultSize(this.SuggestedMinimumWidth, widthMeasureSpec), ResolveSize(this.Context!.Px(LuxSizes.TouchMin), heightMeasureSpec));
        }

        /// <inheritdoc />
        protected override void OnDraw(Canvas canvas)
        {
            Context context = this.Context!;
            float left = this.PaddingLeft;
            float right = this.Width - this.PaddingRight;
            float thick = context.Px(LuxShape.StrokeLight);
            float middle = this.Height / 2f;
            float share = this.Max > 0 ? this.Progress / (float)this.Max : 0f;
            float thumb = context.Px(THUMB);
            float x = left + share * (right - left);
            float radius = context.Px(LuxShape.RadiusThumb);

            this._paint.Color = Natives.Native(Palette.Line);
            canvas.DrawRoundRect(left, middle - thick / 2f, right, middle + thick / 2f, thick / 2f, thick / 2f, this._paint);
            this._paint.Color = Natives.Native(Palette.Accent);
            LuxPaint.DrawGlowing(context, this._paint, paint => canvas.DrawRoundRect(left, middle - thick / 2f, x, middle + thick / 2f, thick / 2f, thick / 2f, paint));
            canvas.DrawRoundRect(x - thumb / 2f, middle - thumb / 2f, x + thumb / 2f, middle + thumb / 2f, radius, radius, this._paint);
        }

        #endregion
    }

    #endregion
}
