using Android.Content;
using Android.Graphics;
using LuxHPA.Design.Tokens;
using Paint = Android.Graphics.Paint;

namespace LuxDroid.Design;

/// <summary>
/// Something that loads: a rule 2 dp high with a stroke of light that runs along it from left to right, a cycle every
/// <c>motion.loading</c>. With reduced motion the stroke stands still and pulses in opacity. The view keeps above and
/// below the rule the room of the glow.
/// </summary>
public sealed class LoadingThreadView : Android.Views.View
{
    #region Constants

    /// <summary>
    /// The length of the stroke, as a share of the rule
    /// </summary>
    private const float STROKE_SHARE = 0.3f;

    /// <summary>
    /// Where the still stroke starts with reduced motion, as a share of the rule
    /// </summary>
    private const float STILL_START = 0.22f;

    /// <summary>
    /// The room of the glow above and below the rule
    /// </summary>
    private const double GLOW_REACH = 14;

    #endregion

    #region Class fields

    /// <summary>
    /// The colour of the stroke
    /// </summary>
    private readonly ThemeColor _light;

    /// <summary>
    /// The colour of the rule
    /// </summary>
    private readonly ThemeColor _rule;

    /// <summary>
    /// The paint of the rule
    /// </summary>
    private readonly Paint _rulePaint = new Paint(PaintFlags.AntiAlias);

    /// <summary>
    /// The paint of the stroke
    /// </summary>
    private readonly Paint _strokePaint = new Paint(PaintFlags.AntiAlias);

    /// <summary>
    /// Whether the stroke has the glow
    /// </summary>
    private readonly bool _glow;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the thread
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="light">The colour of the stroke: <c>accent</c>, or <c>on-accent</c> inside a button</param>
    /// <param name="rule">The colour of the rule</param>
    /// <param name="glow">Whether the stroke has the glow; a stroke on a filled button has none</param>
    public LoadingThreadView(Context context, ThemeColor light, ThemeColor rule, bool glow)
        : base(context)
    {
        this._light = light;
        this._rule = rule;
        this._glow = glow;
        if (glow)
            LuxPaint.Glowing(this);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        int height = this.Context!.Px(LuxShape.StrokeLight + (this._glow ? 2 * GLOW_REACH : 0));

        this.SetMeasuredDimension(GetDefaultSize(this.SuggestedMinimumWidth, widthMeasureSpec), ResolveSize(height, heightMeasureSpec));
    }

    /// <inheritdoc />
    protected override void OnDraw(Canvas canvas)
    {
        Context context = this.Context!;
        float thick = context.Px(LuxShape.StrokeLight);
        float top = (this.Height - thick) / 2f;
        float width = this.Width;
        float length = width * STROKE_SHARE;
        long cycle = (long)LuxMotion.Loading.Duration.TotalMilliseconds;
        float phase = Android.OS.SystemClock.UptimeMillis() % cycle / (float)cycle;
        bool still = !Android.Animation.ValueAnimator.AreAnimatorsEnabled();
        float start = still ? width * STILL_START : -length + phase * (width + length);
        Android.Graphics.Color light = Natives.Native(this._light);

        this._rulePaint.Color = Natives.Native(this._rule);
        canvas.DrawRoundRect(0, top, width, top + thick, thick / 2f, thick / 2f, this._rulePaint);

        this._strokePaint.SetShader(new LinearGradient(start, 0, start + length, 0,
            new Android.Graphics.Color(light.R, light.G, light.B, (byte)0), light, Shader.TileMode.Clamp!));
        // The still stroke pulses from 1 down to the opacity of the pulse and back, once a cycle
        this._strokePaint.Alpha = still
            ? (int)(255 * (1 - (1 - LuxMotion.LoadingPulseOpacity) * (1 - Math.Abs(1 - 2 * phase))))
            : 255;
        canvas.Save();
        canvas.ClipRect(0, 0, width, this.Height);
        if (this._glow)
            LuxPaint.DrawGlowing(context, this._strokePaint, paint => canvas.DrawRoundRect(start, top, start + length, top + thick, thick / 2f, thick / 2f, paint));
        else
            canvas.DrawRoundRect(start, top, start + length, top + thick, thick / 2f, thick / 2f, this._strokePaint);
        canvas.Restore();

        if (this.IsShown)
            this.PostInvalidateOnAnimation();
    }

    /// <inheritdoc />
    protected override void OnVisibilityChanged(Android.Views.View changedView, Android.Views.ViewStates visibility)
    {
        base.OnVisibilityChanged(changedView, visibility);
        if (visibility == Android.Views.ViewStates.Visible)
            this.Invalidate();
    }

    #endregion
}

/// <summary>
/// The loading thread in a page: across the whole width it is given, or 120 dp wide in the middle of the page before the
/// first page of the web is drawn
/// </summary>
public sealed class LoadingThread : NativeView
{
    #region Constants

    /// <summary>
    /// The width of a centred thread
    /// </summary>
    private const double CENTRED_WIDTH = 120;

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        return new LoadingThreadView(context.Context!, Palette.Accent, Palette.Rule, glow: true);
    }

    #endregion

    #region Properties

    /// <summary>
    /// Whether the thread is 120 dp wide in the middle of the room it is given
    /// </summary>
    public bool Centred
    {
        init
        {
            if (!value)
                return;
            this.WidthRequest = CENTRED_WIDTH;
            this.HorizontalOptions = LayoutOptions.Center;
            this.VerticalOptions = LayoutOptions.Center;
        }
    }

    #endregion
}
