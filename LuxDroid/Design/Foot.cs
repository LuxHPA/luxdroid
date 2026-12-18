using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Geometry;
using LuxHPA.Design.Tokens;
using Paint = Android.Graphics.Paint;
using Path = Android.Graphics.Path;
using Region = Android.Graphics.Region;

namespace LuxDroid.Design;

/// <summary>
/// The foot of the L frame, the mini player: where the stem thins into the thread, the thread runs to the chip with
/// the progress of the track (played in <c>text.1</c>, to play in <c>line</c>), or the waveform of the track once it
/// has one; above it the title and the artist; at its end the chip, with play or pause, and after a playing chip the
/// light up to the right edge of the screen. Without a track the thread is a thin line to an empty chip in
/// <c>line</c>; with LuxDSP out of reach the chip is dashed in <c>error</c> and the thread shows no progress. A tap or
/// a drag up on the track opens the player, a tap on the chip plays or pauses. It lies over the bottom of the window,
/// from above the title down to the bottom edge.
/// </summary>
internal sealed class FootView : ViewGroup
{
    #region Constants

    /// <summary>
    /// How far above the axis the foot starts
    /// </summary>
    internal const double ABOVE_AXIS = 56;

    /// <summary>
    /// How far above the axis the baseline of the title lies
    /// </summary>
    private const double BASELINE_ABOVE_AXIS = 30;

    /// <summary>
    /// The distance of the waveform from where the ribbon becomes the thread
    /// </summary>
    private const double TEXT_INSET = 6;

    /// <summary>
    /// The distance of the end of the thread from the chip
    /// </summary>
    private const double THREAD_GAP = 6;

    /// <summary>
    /// The distance of the end of the title and of the waveform from the chip
    /// </summary>
    private const double TEXT_GAP = 12;

    /// <summary>
    /// How far inside the end of the content the chip ends
    /// </summary>
    private const double CHIP_INSET = LuxSpace.Space36;

    /// <summary>
    /// The size of the title and of the artist
    /// </summary>
    private const float TEXT_SIZE = 13;

    /// <summary>
    /// The distance of the artist from the title
    /// </summary>
    private const double ARTIST_GAP = 8;

    /// <summary>
    /// The share of the row the artist keeps when the title and the artist do not both fit
    /// </summary>
    private const double ARTIST_SHARE = 1.0 / 3;

    /// <summary>
    /// How far under the axis the track takes a touch
    /// </summary>
    private const double TOUCH_BELOW_AXIS = 16;

    /// <summary>
    /// The drag up on the track that opens the player, as a swipe of MAUI
    /// </summary>
    private const double SWIPE = 100;

    /// <summary>
    /// The tallest half of a bar of the waveform, as a share of the side of the chip
    /// </summary>
    private const double BAR_RATIO = 0.22;

    #endregion

    #region Class fields

    /// <summary>
    /// What the frame shows
    /// </summary>
    private readonly LFrame _frame;

    /// <summary>
    /// The title and the artist, on one line
    /// </summary>
    private readonly LinearLayout _row;

    /// <summary>
    /// The title
    /// </summary>
    private readonly TextView _title;

    /// <summary>
    /// The artist
    /// </summary>
    private readonly TextView _artist;

    /// <summary>
    /// The track, which opens the player
    /// </summary>
    private readonly Android.Views.View _track;

    /// <summary>
    /// The chip
    /// </summary>
    private readonly ChipView _chip;

    /// <summary>
    /// The paint of the thread and of the waveform
    /// </summary>
    private readonly Paint _paint = new Paint(PaintFlags.AntiAlias);

    /// <summary>
    /// The paint of the light
    /// </summary>
    private readonly Paint _light;

    /// <summary>
    /// What the foot shows
    /// </summary>
    private FootTrack _shown = new FootTrack(FootState.NoTrack);

    /// <summary>
    /// The measures of the frame
    /// </summary>
    private LuxFrame _measures = LuxFrame.Phone;

    /// <summary>
    /// The outline of the stem, in the pixels of the frame
    /// </summary>
    private Path _stem = new Path();

    /// <summary>
    /// The room of the bars of the system at the left, in dp
    /// </summary>
    private double _left;

    /// <summary>
    /// Where the ribbon becomes the thread, in dp from the left edge
    /// </summary>
    private double _start;

    /// <summary>
    /// The room of the bars of the system at the right, in dp
    /// </summary>
    private double _right;

    /// <summary>
    /// Where a touch on the track went down, in pixels; null without a touch
    /// </summary>
    private float? _down;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the foot
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="frame">What the frame shows</param>
    public FootView(Context context, LFrame frame)
        : base(context)
    {
        this._frame = frame;
        this.SetWillNotDraw(false);
        this.SetClipChildren(false);
        LuxPaint.Glowing(this);
        this._light = LuxPaint.Thread(context, Palette.Accent);

        this._title = context.Text(LuxType.BodyStrong);
        this._title.SetTextSize(Android.Util.ComplexUnitType.Sp, TEXT_SIZE);
        this._title.SetTextColor(Natives.Native(Palette.Text1));
        this._artist = context.Text(LuxType.Secondary);
        this._artist.SetTextSize(Android.Util.ComplexUnitType.Sp, TEXT_SIZE);
        this._artist.SetTextColor(Natives.Native(Palette.Text2));
        this._row = new LinearLayout(context) { Orientation = Android.Widget.Orientation.Horizontal, BaselineAligned = true };
        this._row.AddView(this._title, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        this._row.AddView(this._artist, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1) { MarginStart = context.Px(ARTIST_GAP) });
        // The row stands on the baseline of the title
        this._row.BaselineAlignedChildIndex = 0;
        this._row.ImportantForAccessibility = ImportantForAccessibility.NoHideDescendants;
        this.AddView(this._row);

        this._track = new Android.Views.View(context) { Clickable = true, Focusable = true };
        LuxStates.Control(this._track);
        this._track.Click += (_, _) => this._frame.OpenFoot();
        this._track.Touch += this.FollowTouch;
        this.AddView(this._track);

        this._chip = new ChipView(context, this._measures.FootChip, ChipState.Idle) { Clickable = true, Focusable = true };
        this._chip.Click += (_, _) => this._frame.ToggleFoot();
        this.AddView(this._chip);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Takes the measures of the frame, the outline of the stem and where the ribbon becomes the thread
    /// </summary>
    /// <param name="measures">The measures of the frame</param>
    /// <param name="stem">The outline of the stem, in the pixels of the frame</param>
    /// <param name="left">The room of the bars of the system at the left, in dp</param>
    /// <param name="start">Where the ribbon becomes the thread, in dp from the left edge</param>
    /// <param name="right">The room of the bars of the system at the right, in dp</param>
    public void Fit(LuxFrame measures, Path stem, double left, double start, double right)
    {
        this._measures = measures;
        this._stem = stem;
        this._left = left;
        this._start = start;
        this._right = right;
        this._chip.Side = measures.FootChip;
    }

    /// <summary>
    /// Shows what the foot plays: in the first run always no track
    /// </summary>
    public void Update()
    {
        FootTrack shown = this._frame.Mode == FrameMode.FirstRun ? new FootTrack(FootState.NoTrack) : this._frame.Foot;
        bool track = shown.Title is not null && shown.State != FootState.NoTrack;
        bool playable = track && shown.State != FootState.Loading;

        this._shown = shown;
        this._row.Visibility = track ? ViewStates.Visible : ViewStates.Invisible;
        this._title.Text = shown.Title;
        this._artist.Text = shown.Artist;
        this._track.Visibility = track ? ViewStates.Visible : ViewStates.Gone;
        this._track.ContentDescription = track ? $"{shown.Title}, {shown.Artist}" : null;

        this._chip.Play(shown.State, shown.Reconnecting, playable);
        this.Invalidate();
    }

    /// <summary>
    /// Fades the foot out while the player opens from it, over <c>motion.confluence</c>, and back in as the player
    /// closes
    /// </summary>
    public void Fade()
    {
        this.Animate()!
            .Alpha(this._frame.PlayerOpen ? 0 : 1)
            .SetDuration((long)LuxMotion.Confluence.Duration.TotalMilliseconds)
            .SetInterpolator(Natives.Interpolator(LuxMotion.Confluence.Curve))
            .Start();
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        this.SetMeasuredDimension(MeasureSpec.GetSize(widthMeasureSpec), MeasureSpec.GetSize(heightMeasureSpec));
    }

    /// <inheritdoc />
    protected override void OnLayout(bool changed, int left, int top, int right, int bottom)
    {
        Context context = this.Context!;
        int width = right - left;
        int axis = context.Px(ABOVE_AXIS);
        int chipLeft = this.ChipLeft(width);
        int chipBox = context.Px(this._measures.FootChip + 2 * ChipView.Reach(this._measures.FootChip));
        int chipCentre = chipLeft + context.Px(this._measures.FootChip) / 2;
        int rowRight = chipLeft - context.Px(TEXT_GAP);
        int rowLeft = context.Px(this._left + this._measures.ContentLeft);
        int rowTop;
        int rowWidth;
        int artistMin;
        int titleMax;

        this._chip.Measure(MeasureSpec.MakeMeasureSpec(chipBox, MeasureSpecMode.Exactly), MeasureSpec.MakeMeasureSpec(chipBox, MeasureSpecMode.Exactly));
        this._chip.Layout(chipCentre - chipBox / 2, axis - chipBox / 2, chipCentre + chipBox / 2, axis + chipBox / 2);

        // The row starts at the content, or past the curve of the stem where the curve reaches its height, as far from
        // the curve as the content is from the stem
        this._row.Measure(MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified), MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified));
        rowTop = axis - context.Px(BASELINE_ABOVE_AXIS) - this._row.Baseline;
        rowLeft = Math.Max(rowLeft, this.StemRight(rowTop, rowTop + this._row.MeasuredHeight)
            + context.Px(this._measures.ContentLeft - this._measures.StemInset - this._measures.StemWidth));
        rowWidth = Math.Max(0, rowRight - rowLeft);

        // The title keeps its width, the artist takes the rest; where both do not fit, the artist keeps its share
        artistMin = (int)Math.Min(Android.Text.Layout.GetDesiredWidth(this._artist.Text ?? string.Empty, this._artist.Paint) + this._artist.TotalPaddingLeft + this._artist.TotalPaddingRight,
            rowWidth * ARTIST_SHARE);
        titleMax = Math.Max(0, rowWidth - context.Px(ARTIST_GAP) - artistMin);
        // A new most width lays the foot out again
        if (this._title.MaxWidth != titleMax)
            this._title.SetMaxWidth(titleMax);
        this._row.Measure(MeasureSpec.MakeMeasureSpec(rowWidth, MeasureSpecMode.Exactly), MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified));
        this._row.Layout(rowLeft, rowTop, rowLeft + this._row.MeasuredWidth, rowTop + this._row.MeasuredHeight);

        this._track.Measure(MeasureSpec.MakeMeasureSpec(Math.Max(0, chipLeft - context.Px(THREAD_GAP) - rowLeft), MeasureSpecMode.Exactly),
            MeasureSpec.MakeMeasureSpec(axis + context.Px(TOUCH_BELOW_AXIS), MeasureSpecMode.Exactly));
        this._track.Layout(rowLeft, 0, rowLeft + this._track.MeasuredWidth, this._track.MeasuredHeight);
    }

    /// <inheritdoc />
    protected override void OnDraw(Canvas canvas)
    {
        Context context = this.Context!;
        float axis = context.Px(ABOVE_AXIS);
        float start = context.Px(this._start);
        int chipLeft = this.ChipLeft(this.Width);
        float end = chipLeft - context.Px(THREAD_GAP);
        bool track = this._row.Visibility == ViewStates.Visible && this._shown.State != FootState.Unreachable;
        double progress = Math.Clamp(this._shown.Progress, 0, 1);

        // The thread to play, then what played over it
        this._paint.SetStyle(Paint.Style.Stroke);
        this._paint.StrokeWidth = context.Px(LuxShape.StrokeHair);
        this._paint.Color = Natives.Native(Palette.Line);
        canvas.DrawLine(start, axis, end, axis, this._paint);
        if (track && this._shown.Envelope is { } envelope)
        {
            LuxPaint.DrawBars(canvas, context, this._paint, [envelope.Left, envelope.Right], envelope.Step, start + context.Px(TEXT_INSET),
                chipLeft - context.Px(TEXT_GAP), axis, 0, context.Px(this._measures.FootChip * BAR_RATIO), progress, true, true);
        }
        else if (track)
        {
            this._paint.StrokeWidth = context.Px(LuxShape.StrokeControl);
            this._paint.Color = Natives.Native(Palette.Text1);
            canvas.DrawLine(start, axis, start + (float)((end - start) * progress), axis, this._paint);
        }

        if (this._shown.State == FootState.Playing && !this._shown.Reconnecting)
            LuxPaint.DrawLight(canvas, context, this._light, chipLeft + context.Px(this._measures.FootChip + WingsGeometry.LightGap), this.Width, axis);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The left of the body of the chip: it ends <see cref="CHIP_INSET"/> inside the end of the content
    /// </summary>
    /// <param name="width">The width of the foot, in pixels</param>
    /// <returns>The left of the chip, in pixels</returns>
    private int ChipLeft(int width)
    {
        return width - this.Context!.Px(this._right + this._measures.ContentRight + CHIP_INSET + this._measures.FootChip);
    }

    /// <summary>
    /// The rightmost pixel of the stem between two heights of the foot
    /// </summary>
    /// <param name="top">The top, in the pixels of the foot</param>
    /// <param name="bottom">The bottom, in the pixels of the foot</param>
    /// <returns>The right of the stem, in the pixels of the foot; 0 where the stem does not reach</returns>
    private int StemRight(int top, int bottom)
    {
        using Region band = new Region(0, this.Top + top, this.Width, this.Top + bottom);
        using Region stem = new Region();

        stem.SetPath(this._stem, band);
        return stem.IsEmpty ? 0 : stem.Bounds.Right;
    }

    /// <summary>
    /// Opens the player when a touch on the track drags up as far as a swipe
    /// </summary>
    /// <param name="sender">The track</param>
    /// <param name="args">The touch</param>
    private void FollowTouch(object? sender, TouchEventArgs args)
    {
        MotionEvent touch = args.Event!;

        args.Handled = false;
        switch (touch.ActionMasked)
        {
            case MotionEventActions.Down:
                this._down = touch.RawY;
                break;
            case MotionEventActions.Move when this._down is float down && down - touch.RawY >= this.Context!.Px(SWIPE):
                this._down = null;
                this._track.Pressed = false;
                this._track.CancelLongPress();
                this._frame.OpenFoot();
                // The rest of the drag is not a tap
                args.Handled = true;
                break;
            case MotionEventActions.Move when this._down is null:
            case MotionEventActions.Up when this._down is null:
                args.Handled = true;
                break;
            case MotionEventActions.Up:
            case MotionEventActions.Cancel:
                this._down = null;
                break;
        }
    }

    #endregion
}
