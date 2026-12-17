using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Geometry;
using LuxHPA.Design.Tokens;
using LuxDroid.Localization;
using Microsoft.Extensions.Localization;
using Paint = Android.Graphics.Paint;
using Path = Android.Graphics.Path;

namespace LuxDroid.Design;

/// <summary>
/// What the wings of the player show: the state of the track with its chip, where it is and how long it lasts, whether
/// it moves to another position, and its waveform once it has one
/// </summary>
/// <param name="State">The state of the track</param>
/// <param name="Reconnecting">LuxDSP is coming back</param>
/// <param name="Toggles">The player takes play or pause now</param>
/// <param name="Position">Where the track is, in seconds</param>
/// <param name="Length">How long the track lasts, in seconds; 0 for a track without a duration, as a radio</param>
/// <param name="Seekable">The player moves the track to another position</param>
/// <param name="Envelope">The envelope of the track; null for the plain thread</param>
public sealed record WingsTrack(
    FootState State,
    bool Reconnecting = false,
    bool Toggles = false,
    double Position = 0,
    double Length = 0,
    bool Seekable = false,
    TrackEnvelope? Envelope = null);

/// <summary>
/// The wings of the player, the scrubber with the hero chip: two mirrored veils carried by ribbons that thin into the
/// chip, with the waveform of the track inside, or the thread of the track with what played in <c>text.1</c> until a
/// waveform exists; the cursor of the position is a line of <c>accent</c>. A tap or a horizontal drag on the veils moves
/// the position. A track without a duration fills the veils, without cursor and without drag. While the track plays,
/// the light leaves the chip up to the edge of the screen. Without a track the wings are at their lowest, faded, with an
/// empty chip; with LuxDSP out of reach the chip is dashed. The view reaches the edge of the screen at its right, past
/// the chip; it opens from the thread of the foot as the player opens.
/// </summary>
internal sealed class WingsView : ViewGroup
{
    #region Constants

    /// <summary>
    /// How far inside the end of the content the chip ends
    /// </summary>
    private const double TAIL = 46;

    #endregion

    #region Class fields

    /// <summary>
    /// The chip, which plays and pauses
    /// </summary>
    private readonly ChipView _chip;

    /// <summary>
    /// The seek bar of Android under the veils, which takes the taps, the drags, the keys and the accessibility of the
    /// position; the wings draw it
    /// </summary>
    private readonly SeekBar _scrubber;

    /// <summary>
    /// The thread along the axis while the track loads
    /// </summary>
    private readonly LoadingThreadView _loading;

    /// <summary>
    /// The paint of the ribbons, of the veils and of the waveform
    /// </summary>
    private readonly Paint _paint = new Paint(PaintFlags.AntiAlias);

    /// <summary>
    /// The paint of the thread, of the cursor and of the light
    /// </summary>
    private readonly Paint _line;

    /// <summary>
    /// The paint of the ribbons, across the width of the wings
    /// </summary>
    private Paint _ribbonPaint = new Paint();

    /// <summary>
    /// The shader of the veils, from the left to the chip
    /// </summary>
    private Shader? _veilShader;

    /// <summary>
    /// The upper ribbon
    /// </summary>
    private readonly Path _ribbon = new Path();

    /// <summary>
    /// The upper veil
    /// </summary>
    private readonly Path _veil = new Path();

    /// <summary>
    /// What the wings show
    /// </summary>
    private WingsTrack _track = new WingsTrack(FootState.NoTrack);

    /// <summary>
    /// The width of the content, from the left of the view, in dp; the view goes on to the edge of the screen
    /// </summary>
    private double _content;

    /// <summary>
    /// How open the wings are, from 0, the thread of the foot, to 1
    /// </summary>
    private float _opening = 1;

    /// <summary>
    /// The position is being dragged
    /// </summary>
    private bool _dragging;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the wings
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="toggle">Plays or pauses the track, at a tap on the chip</param>
    /// <param name="seeked">Moves the track to a position in seconds, where a tap or a drag ends</param>
    public WingsView(Context context, Action toggle, Action<double> seeked)
        : base(context)
    {
        Android.Graphics.Drawables.GradientDrawable thumb = new Android.Graphics.Drawables.GradientDrawable();

        this.SetWillNotDraw(false);
        this.SetClipChildren(false);
        LuxPaint.Glowing(this);
        this._line = LuxPaint.Thread(context, Palette.Text1);

        this._loading = new LoadingThreadView(context, Palette.Accent, Palette.Rule, glow: true) { Visibility = ViewStates.Gone };
        this.AddView(this._loading);

        thumb.SetSize(0, 0);
        this._scrubber = new SeekBar(context)
        {
            Background = null,
            ProgressDrawable = null,
            SplitTrack = false,
            ThumbOffset = 0,
            ContentDescription = IPlatformApplication.Current!.Services.GetRequiredService<IStringLocalizer<AppTexts>>()["player.position"],
        };
        this._scrubber.SetThumb(thumb);
        this._scrubber.ProgressChanged += (_, change) =>
        {
            if (change.FromUser)
                this.Invalidate();
        };
        this._scrubber.StartTrackingTouch += (_, _) => this._dragging = true;
        this._scrubber.StopTrackingTouch += (_, _) =>
        {
            this._dragging = false;
            seeked(this._scrubber.Progress);
        };
        this.AddView(this._scrubber);

        this._chip = new ChipView(context, LuxChips.Hero, ChipState.Idle);
        this._chip.Click += (_, _) => toggle();
        this.AddView(this._chip);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Shows the track; the position follows the finger while it drags it
    /// </summary>
    /// <param name="track">What the wings show</param>
    public void Show(WingsTrack track)
    {
        bool timed = track.Length > 0 && track.State is FootState.Playing or FootState.Paused;
        bool toggles = track.State is FootState.Playing or FootState.Paused;

        this._track = track;
        this._chip.Play(track.State, track.Reconnecting, toggles);
        this._chip.Clickable = toggles && track.Toggles;
        this._chip.Alpha = toggles && !track.Toggles ? (float)DisabledFade.OPACITY : 1;
        this._loading.Visibility = track.State == FootState.Loading ? ViewStates.Visible : ViewStates.Gone;
        this._scrubber.Enabled = timed && track.Seekable;
        this._scrubber.Visibility = timed ? ViewStates.Visible : ViewStates.Invisible;
        this._scrubber.Max = (int)Math.Ceiling(Math.Max(track.Length, 1));
        if (!this._dragging)
            this._scrubber.Progress = (int)Math.Round(Math.Clamp(track.Position, 0, track.Length));
        this.Invalidate();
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
        int height = bottom - top;
        int axis = height / 2;
        int mouth = context.Px(this.Mouth);
        int chipBox = context.Px(LuxChips.Hero + 2 * ChipView.Reach(LuxChips.Hero));
        int chipCentre = mouth + context.Px(LuxChips.Hero) / 2;
        int loadingHeight;

        this._chip.Measure(MeasureSpec.MakeMeasureSpec(chipBox, MeasureSpecMode.Exactly), MeasureSpec.MakeMeasureSpec(chipBox, MeasureSpecMode.Exactly));
        this._chip.Layout(chipCentre - chipBox / 2, axis - chipBox / 2, chipCentre + chipBox / 2, axis + chipBox / 2);

        this._scrubber.SetPadding(context.Px(WingsGeometry.TrackStart), 0, context.Px(WingsGeometry.TrackEnd), 0);
        this._scrubber.Measure(MeasureSpec.MakeMeasureSpec(mouth, MeasureSpecMode.Exactly), MeasureSpec.MakeMeasureSpec(height, MeasureSpecMode.Exactly));
        this._scrubber.Layout(0, 0, mouth, height);

        this._loading.Measure(MeasureSpec.MakeMeasureSpec(Math.Max(0, mouth - context.Px(WingsGeometry.TrackStart + WingsGeometry.TrackEnd)), MeasureSpecMode.Exactly),
            MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified));
        loadingHeight = this._loading.MeasuredHeight;
        this._loading.Layout(context.Px(WingsGeometry.TrackStart), axis - loadingHeight / 2, context.Px(WingsGeometry.TrackStart) + this._loading.MeasuredWidth, axis + loadingHeight / 2 + loadingHeight % 2);

        this.Outline(context, height / context.Resources!.DisplayMetrics!.Density);
    }

    /// <inheritdoc />
    protected override void OnDraw(Canvas canvas)
    {
        Context context = this.Context!;
        float density = context.Resources!.DisplayMetrics!.Density;
        float axis = this.Height / 2f;
        float mouth = (float)(this.Mouth * density);
        float start = (float)(WingsGeometry.TrackStart * density);
        float end = mouth - (float)(WingsGeometry.TrackEnd * density);
        bool live = this._track.State is FootState.Playing or FootState.Paused;
        bool timed = live && this._track.Length > 0;
        double played = !live ? 0 : timed ? this._scrubber.Progress / (double)this._scrubber.Max : 1;
        float cursor = start + (float)((end - start) * played);

        this._ribbonPaint.Alpha = (int)(255 * this._track.State switch { FootState.NoTrack => WingsGeometry.IdleRibbon, FootState.Unreachable => WingsGeometry.DeadRibbon, _ => 1f });
        this._paint.SetStyle(Paint.Style.Fill);
        this._paint.SetShader(this._veilShader);
        this._line.SetShader(null);

        // The wings open from the thread on the axis
        canvas.Save();
        canvas.Scale(1, this._opening, 0, axis);
        for (int side = 0; side < 2; side++)
        {
            canvas.Save();
            if (side == 1)
                canvas.Scale(1, -1, 0, axis);
            canvas.DrawPath(this._veil, this._paint);
            canvas.DrawPath(this._ribbon, this._ribbonPaint);
            canvas.Restore();
        }
        this._paint.SetShader(null);

        if (live)
        {
            this._line.StrokeWidth = context.Px(LuxShape.StrokeHair);
            this._line.Color = Natives.Native(Palette.Line);
            canvas.DrawLine(cursor, axis, mouth, axis, this._line);
        }
        if (live && this._track.Envelope is { } envelope)
        {
            WingsGeometry wings = new WingsGeometry(this._content, this.Height / density, LuxChips.Hero, TAIL);
            float tallest = (float)(wings.TallestHalf * density);
            float gap = (float)(WingsGeometry.BarGap * density);
            Func<float, float> room = x => (float)(wings.TallestHalfAt(x / density) * density);

            // The left channel above, the right one below; the waveform falls into the funnel with the ribbons
            LuxPaint.DrawBars(canvas, context, this._paint, [envelope.Left], envelope.Step, start, end, axis, gap, tallest, played, true, false, room);
            LuxPaint.DrawBars(canvas, context, this._paint, [envelope.Right], envelope.Step, start, end, axis, gap, tallest, played, false, true, room);
        }
        else if (live)
        {
            this._line.StrokeWidth = context.Px(LuxShape.StrokeControl);
            this._line.Color = Natives.Native(Palette.Text1);
            canvas.DrawLine(start, axis, cursor, axis, this._line);
        }
        if (timed)
        {
            float inset = (float)(WingsGeometry.CursorInset * density);

            this._line.StrokeWidth = context.Px(LuxShape.StrokeControl);
            this._line.Color = Natives.Native(Palette.Accent);
            canvas.DrawLine(cursor, inset, cursor, this.Height - inset, this._line);
        }
        canvas.Restore();

        if (this._track.State == FootState.Playing && !this._track.Reconnecting)
        {
            this._line.StrokeWidth = context.Px(LuxShape.StrokeLight);
            LuxPaint.DrawLight(canvas, context, this._line, mouth + (float)((LuxChips.Hero + WingsGeometry.LightGap) * density), this.Width, axis);
        }
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Builds the upper ribbon and the upper veil for the height of the wings, with their paints; the lower ones are
    /// their mirror
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="height">The height of the wings, in dp</param>
    private void Outline(Context context, double height)
    {
        float density = context.Resources!.DisplayMetrics!.Density;
        WingsGeometry wings = new WingsGeometry(this._content, height, LuxChips.Hero, TAIL);
        double axis = wings.Axis;
        double mouth = wings.Mouth;
        double funnel = wings.FunnelStart;
        double side = wings.SideEnd;
        double run = WingsGeometry.Edge + WingsGeometry.RunThickness;

        float P(double dp) => (float)(dp * density);
        Android.Graphics.Color veil = Natives.Native(Palette.Text1);

        this._ribbon.Reset();
        this._ribbon.MoveTo(0, P(side));
        this._ribbon.CubicTo(0, P(WingsGeometry.Edge + WingsGeometry.OuterCornerDrop), P(WingsGeometry.OuterCornerPull), P(WingsGeometry.Edge), P(WingsGeometry.OuterCornerEnd), P(WingsGeometry.Edge));
        this._ribbon.LineTo(P(funnel), P(WingsGeometry.Edge));
        this._ribbon.CubicTo(P(funnel + WingsGeometry.OuterFunnelPull), P(WingsGeometry.Edge), P(mouth - WingsGeometry.OuterMouthPull), P(axis - WingsGeometry.MouthOuter), P(mouth), P(axis - WingsGeometry.MouthOuter));
        this._ribbon.LineTo(P(mouth), P(axis - WingsGeometry.MouthInner));
        this._ribbon.CubicTo(P(mouth - WingsGeometry.InnerMouthPull), P(axis - WingsGeometry.MouthInner), P(funnel + WingsGeometry.InnerFunnelPull), P(run), P(funnel - WingsGeometry.InnerFunnelStart), P(run));
        this._ribbon.LineTo(P(WingsGeometry.InnerCornerEnd), P(run));
        this._ribbon.CubicTo(P(WingsGeometry.InnerCornerPull), P(run), P(WingsGeometry.SideThickness), P(run + WingsGeometry.RunThickness), P(WingsGeometry.SideThickness), P(side));
        this._ribbon.Close();

        this._veil.Reset();
        this._veil.MoveTo(P(WingsGeometry.SideThickness), P(side));
        this._veil.CubicTo(P(WingsGeometry.SideThickness), P(run + WingsGeometry.RunThickness), P(WingsGeometry.InnerCornerPull), P(run), P(WingsGeometry.InnerCornerEnd), P(run));
        this._veil.LineTo(P(funnel - WingsGeometry.InnerFunnelStart), P(run));
        this._veil.CubicTo(P(funnel + WingsGeometry.InnerFunnelPull), P(run), P(mouth - WingsGeometry.InnerMouthPull), P(axis - WingsGeometry.MouthInner), P(mouth), P(axis - WingsGeometry.MouthInner));
        this._veil.LineTo(P(mouth), P(axis - WingsGeometry.VeilGap));
        this._veil.LineTo(P(WingsGeometry.SideThickness), P(axis - WingsGeometry.VeilGap));
        this._veil.Close();

        this._ribbonPaint = LuxPaint.Ribbon(0, P(mouth), across: true);
        this._veilShader = new LinearGradient(P(WingsGeometry.SideThickness), 0, P(mouth), 0,
            Android.Graphics.Color.Argb((int)(WingsGeometry.VeilStart * 255), veil.R, veil.G, veil.B), Android.Graphics.Color.Argb((int)(WingsGeometry.VeilEnd * 255), veil.R, veil.G, veil.B), Shader.TileMode.Clamp!);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The width of the content from the left of the view, in dp: the chip ends 46 dp inside its end
    /// </summary>
    public double Content
    {
        set
        {
            if (value == this._content)
                return;
            this._content = value;
            this.RequestLayout();
        }
    }

    /// <summary>
    /// How open the wings are, from 0, the thread of the foot, to 1
    /// </summary>
    public float Opening
    {
        set
        {
            this._opening = value;
            this.Invalidate();
        }
    }

    /// <summary>
    /// The chip, which grows with the wings as they open
    /// </summary>
    public Android.Views.View Chip => this._chip;

    /// <summary>
    /// Where the ribbons meet the chip, in dp from the left of the view
    /// </summary>
    private double Mouth => this._content - TAIL - LuxChips.Hero;

    #endregion
}

/// <summary>
/// The wings of the player in a page of MAUI: see <see cref="WingsView"/>. They are 90 dp tall under the cover, 84 dp
/// beside it and without a track, and reach past their right to the edge of the screen.
/// </summary>
public sealed class Wings : NativeView
{
    #region Constants

    /// <summary>
    /// The height of the wings under the cover
    /// </summary>
    private const double HEIGHT = 90;

    /// <summary>
    /// The height of the wings beside the cover and without a track
    /// </summary>
    private const double LOWEST_HEIGHT = 84;

    #endregion

    #region Class fields

    /// <summary>
    /// Plays or pauses the track
    /// </summary>
    private readonly Action _toggle;

    /// <summary>
    /// What the wings show
    /// </summary>
    private WingsTrack _track = new WingsTrack(FootState.NoTrack);

    /// <summary>
    /// The wings are beside the cover
    /// </summary>
    private bool _compact;

    /// <summary>
    /// The room past the right of the wings up to the edge of the screen, in dp
    /// </summary>
    private double _reach;

    /// <summary>
    /// The wings of Android, once built
    /// </summary>
    private WingsView? _view;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the wings
    /// </summary>
    /// <param name="toggle">Plays or pauses the track, at a tap on the chip</param>
    public Wings(Action toggle)
    {
        this._toggle = toggle;
        this.HeightRequest = LOWEST_HEIGHT;
        this.SizeChanged += (_, _) => this._view?.Content = Math.Max(0, this.Width - this._reach);
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised where a tap or a drag of the position ends, with the position in seconds
    /// </summary>
    public event Action<double>? Seeked;

    #endregion

    #region Public methods

    /// <summary>
    /// Shows the track
    /// </summary>
    /// <param name="track">What the wings show</param>
    public void Show(WingsTrack track)
    {
        this._track = track;
        this.Fit();
        this._view?.Show(track);
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        this._view = new WingsView(context.Context!, this._toggle, position => this.Seeked?.Invoke(position));
        this._view.Show(this._track);
        this._view.Content = Math.Max(0, this.Width - this._reach);
        return this._view;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Takes the height of the state and of the place of the wings
    /// </summary>
    private void Fit()
    {
        this.HeightRequest = this._track.State == FootState.NoTrack || this._compact ? LOWEST_HEIGHT : HEIGHT;
    }

    #endregion

    #region Properties

    /// <summary>
    /// Whether the wings are beside the cover, lower
    /// </summary>
    public bool Compact
    {
        set
        {
            this._compact = value;
            this.Fit();
        }
    }

    /// <summary>
    /// The room past the end of the content up to the edge of the screen, in dp, which the wings take for the light
    /// </summary>
    public double Reach
    {
        set
        {
            this._reach = value;
            this.Margin = this.Margin with { Right = -value };
            if (this._view is not null && this.Width > 0)
                this._view.Content = Math.Max(0, this.Width - value);
        }
    }

    /// <summary>
    /// The wings of Android, once built, for the opening of the player
    /// </summary>
    internal WingsView? View => this._view;

    #endregion
}
