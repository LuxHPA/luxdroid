using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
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
/// <param name="Envelope">The waveform of the track, values from 0 to 1 along it; null until one exists</param>
public sealed record WingsTrack(
    FootState State,
    bool Reconnecting = false,
    bool Toggles = false,
    double Position = 0,
    double Length = 0,
    bool Seekable = false,
    IReadOnlyList<double>? Envelope = null);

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
    /// The distance of the ribbons from the top and the bottom of the view
    /// </summary>
    private const double EDGE = 6;

    /// <summary>
    /// The length of the funnel, where the ribbons bend from their straight run into the chip
    /// </summary>
    private const double FUNNEL = 86;

    /// <summary>
    /// How far the ribbons of the left side reach towards the axis: they end this far above it, or at
    /// <see cref="SIDE_LOWEST"/> from the edge in low wings
    /// </summary>
    private const double SIDE_ABOVE_AXIS = 30;

    /// <summary>
    /// The shortest left side of a ribbon, from the edge
    /// </summary>
    private const double SIDE_LOWEST = 26;

    /// <summary>
    /// The thickness of a ribbon along the left side
    /// </summary>
    private const double SIDE_THICKNESS = 11;

    /// <summary>
    /// The thickness of a ribbon along its straight run
    /// </summary>
    private const double RUN_THICKNESS = 9;

    /// <summary>
    /// The pull of the outer corner of a ribbon, down from the edge, at the left
    /// </summary>
    private const double OUTER_CORNER_DROP = 14;

    /// <summary>
    /// The pull of the outer corner of a ribbon, along the edge
    /// </summary>
    private const double OUTER_CORNER_PULL = 12;

    /// <summary>
    /// Where the outer corner of a ribbon ends and its straight run starts
    /// </summary>
    private const double OUTER_CORNER_END = 34;

    /// <summary>
    /// The pull of the outer edge of a ribbon into the funnel, from where the funnel starts
    /// </summary>
    private const double OUTER_FUNNEL_PULL = 44;

    /// <summary>
    /// The pull of the outer edge of a ribbon at the chip, back from it
    /// </summary>
    private const double OUTER_MOUTH_PULL = 40;

    /// <summary>
    /// The pull of the inner edge of a ribbon at the chip, back from it
    /// </summary>
    private const double INNER_MOUTH_PULL = 44;

    /// <summary>
    /// The pull of the inner edge of a ribbon into the funnel, from where the funnel starts
    /// </summary>
    private const double INNER_FUNNEL_PULL = 36;

    /// <summary>
    /// Where the inner edge of a ribbon leaves its straight run, before the funnel
    /// </summary>
    private const double INNER_FUNNEL_START = 4;

    /// <summary>
    /// Where the inner corner of a ribbon ends and its straight run starts
    /// </summary>
    private const double INNER_CORNER_END = 38;

    /// <summary>
    /// The pull of the inner corner of a ribbon, along the run
    /// </summary>
    private const double INNER_CORNER_PULL = 20;

    /// <summary>
    /// Where the outer edge of a ribbon meets the chip, above the axis
    /// </summary>
    private const double MOUTH_OUTER = 5;

    /// <summary>
    /// Where the inner edge of a ribbon meets the chip, above the axis
    /// </summary>
    private const double MOUTH_INNER = 3.4;

    /// <summary>
    /// Where a veil ends above the axis
    /// </summary>
    private const double VEIL_GAP = 2;

    /// <summary>
    /// The opacity of the veil at the left, fading to <see cref="VEIL_END"/> at the chip
    /// </summary>
    private const float VEIL_START = 0.22f;

    /// <summary>
    /// The opacity of the veil at the chip
    /// </summary>
    private const float VEIL_END = 0.03f;

    /// <summary>
    /// The opacity of the ribbons without a track
    /// </summary>
    private const float IDLE_RIBBON = 0.32f;

    /// <summary>
    /// The opacity of the ribbons with LuxDSP out of reach
    /// </summary>
    private const float DEAD_RIBBON = 0.55f;

    /// <summary>
    /// Where the track starts inside the veils
    /// </summary>
    private const double TRACK_START = 18;

    /// <summary>
    /// How far before the chip the track ends
    /// </summary>
    private const double TRACK_END = 10;

    /// <summary>
    /// The distance of each half of the waveform from the axis
    /// </summary>
    private const double BAR_GAP = 3;

    /// <summary>
    /// The room the waveform leaves to the ribbons, from the edge
    /// </summary>
    private const double BAR_ROOM = 18;

    /// <summary>
    /// How fast the waveform falls into the funnel
    /// </summary>
    private const double FUNNEL_FALL = 1.6;

    /// <summary>
    /// How far before the chip the waveform has fallen to nothing
    /// </summary>
    private const double FUNNEL_TIP = 6;

    /// <summary>
    /// The distance of the ends of the cursor from the top and the bottom of the view
    /// </summary>
    private const double CURSOR_INSET = 18;

    /// <summary>
    /// How far inside the end of the content the chip ends
    /// </summary>
    private const double TAIL = 46;

    /// <summary>
    /// The distance of the light from the chip
    /// </summary>
    private const double LIGHT_GAP = 2;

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

        this._scrubber.SetPadding(context.Px(TRACK_START), 0, context.Px(TRACK_END), 0);
        this._scrubber.Measure(MeasureSpec.MakeMeasureSpec(mouth, MeasureSpecMode.Exactly), MeasureSpec.MakeMeasureSpec(height, MeasureSpecMode.Exactly));
        this._scrubber.Layout(0, 0, mouth, height);

        this._loading.Measure(MeasureSpec.MakeMeasureSpec(Math.Max(0, mouth - context.Px(TRACK_START + TRACK_END)), MeasureSpecMode.Exactly),
            MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified));
        loadingHeight = this._loading.MeasuredHeight;
        this._loading.Layout(context.Px(TRACK_START), axis - loadingHeight / 2, context.Px(TRACK_START) + this._loading.MeasuredWidth, axis + loadingHeight / 2 + loadingHeight % 2);

        this.Outline(context, height / context.Resources!.DisplayMetrics!.Density);
    }

    /// <inheritdoc />
    protected override void OnDraw(Canvas canvas)
    {
        Context context = this.Context!;
        float density = context.Resources!.DisplayMetrics!.Density;
        float axis = this.Height / 2f;
        float mouth = (float)(this.Mouth * density);
        float start = (float)(TRACK_START * density);
        float end = mouth - (float)(TRACK_END * density);
        bool live = this._track.State is FootState.Playing or FootState.Paused;
        bool timed = live && this._track.Length > 0;
        double played = !live ? 0 : timed ? this._scrubber.Progress / (double)this._scrubber.Max : 1;
        float cursor = start + (float)((end - start) * played);

        this._ribbonPaint.Alpha = (int)(255 * this._track.State switch { FootState.NoTrack => IDLE_RIBBON, FootState.Unreachable => DEAD_RIBBON, _ => 1f });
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

        if (live && this._track.Envelope is { Count: > 0 } envelope)
        {
            float funnel = (float)((this.Mouth - FUNNEL) * density);
            float tallest = axis - (float)((EDGE + BAR_ROOM) * density);
            float fall = (float)((FUNNEL - FUNNEL_TIP) * density);

            // The waveform falls into the funnel with the ribbons
            LuxPaint.DrawBars(canvas, context, this._paint, envelope, start, end, axis, (float)(BAR_GAP * density), tallest, played,
                x => x < funnel ? tallest : Math.Max(0, tallest * (1 - (float)Math.Pow((x - funnel) / fall, FUNNEL_FALL))));
        }
        else if (live)
        {
            this._line.StrokeWidth = context.Px(LuxShape.StrokeHair);
            this._line.Color = Natives.Native(Palette.Line);
            canvas.DrawLine(cursor, axis, mouth, axis, this._line);
            this._line.StrokeWidth = context.Px(LuxShape.StrokeControl);
            this._line.Color = Natives.Native(Palette.Text1);
            canvas.DrawLine(start, axis, cursor, axis, this._line);
        }
        if (timed)
        {
            float inset = (float)(CURSOR_INSET * density);

            this._line.StrokeWidth = context.Px(LuxShape.StrokeControl);
            this._line.Color = Natives.Native(Palette.Accent);
            canvas.DrawLine(cursor, inset, cursor, this.Height - inset, this._line);
        }
        canvas.Restore();

        if (this._track.State == FootState.Playing && !this._track.Reconnecting)
        {
            this._line.StrokeWidth = context.Px(LuxShape.StrokeLight);
            LuxPaint.DrawLight(canvas, context, this._line, mouth + (float)((LuxChips.Hero + LIGHT_GAP) * density), this.Width, axis);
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
        double axis = height / 2;
        double mouth = this.Mouth;
        double funnel = mouth - FUNNEL;
        double side = Math.Max(axis - SIDE_ABOVE_AXIS, EDGE + SIDE_LOWEST);
        double run = EDGE + RUN_THICKNESS;

        float P(double dp) => (float)(dp * density);
        Android.Graphics.Color veil = Natives.Native(Palette.Text1);

        this._ribbon.Reset();
        this._ribbon.MoveTo(0, P(side));
        this._ribbon.CubicTo(0, P(EDGE + OUTER_CORNER_DROP), P(OUTER_CORNER_PULL), P(EDGE), P(OUTER_CORNER_END), P(EDGE));
        this._ribbon.LineTo(P(funnel), P(EDGE));
        this._ribbon.CubicTo(P(funnel + OUTER_FUNNEL_PULL), P(EDGE), P(mouth - OUTER_MOUTH_PULL), P(axis - MOUTH_OUTER), P(mouth), P(axis - MOUTH_OUTER));
        this._ribbon.LineTo(P(mouth), P(axis - MOUTH_INNER));
        this._ribbon.CubicTo(P(mouth - INNER_MOUTH_PULL), P(axis - MOUTH_INNER), P(funnel + INNER_FUNNEL_PULL), P(run), P(funnel - INNER_FUNNEL_START), P(run));
        this._ribbon.LineTo(P(INNER_CORNER_END), P(run));
        this._ribbon.CubicTo(P(INNER_CORNER_PULL), P(run), P(SIDE_THICKNESS), P(run + RUN_THICKNESS), P(SIDE_THICKNESS), P(side));
        this._ribbon.Close();

        this._veil.Reset();
        this._veil.MoveTo(P(SIDE_THICKNESS), P(side));
        this._veil.CubicTo(P(SIDE_THICKNESS), P(run + RUN_THICKNESS), P(INNER_CORNER_PULL), P(run), P(INNER_CORNER_END), P(run));
        this._veil.LineTo(P(funnel - INNER_FUNNEL_START), P(run));
        this._veil.CubicTo(P(funnel + INNER_FUNNEL_PULL), P(run), P(mouth - INNER_MOUTH_PULL), P(axis - MOUTH_INNER), P(mouth), P(axis - MOUTH_INNER));
        this._veil.LineTo(P(mouth), P(axis - VEIL_GAP));
        this._veil.LineTo(P(SIDE_THICKNESS), P(axis - VEIL_GAP));
        this._veil.Close();

        this._ribbonPaint = LuxPaint.Ribbon(0, P(mouth), across: true);
        this._veilShader = new LinearGradient(P(SIDE_THICKNESS), 0, P(mouth), 0,
            Android.Graphics.Color.Argb((int)(VEIL_START * 255), veil.R, veil.G, veil.B), Android.Graphics.Color.Argb((int)(VEIL_END * 255), veil.R, veil.G, veil.B), Shader.TileMode.Clamp!);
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
/// The wings of the player in a page of MAUI: see <see cref="WingsView"/>. They take the height of their state, 156 dp
/// or up to 128 dp beside the cover, as the room of the column lets them, and 84 dp without a track, and reach past their right to the edge of the screen.
/// </summary>
public sealed class Wings : NativeView
{
    #region Constants

    /// <summary>
    /// The height of the wings under the cover
    /// </summary>
    private const double HEIGHT = 156;

    /// <summary>
    /// The height of the wings beside the cover
    /// </summary>
    private const double COMPACT_HEIGHT = 128;

    /// <summary>
    /// The height of the wings without a track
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
    /// The height the wings beside the cover can take, in dp
    /// </summary>
    private double _room = COMPACT_HEIGHT;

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
        this.HeightRequest = this._track.State == FootState.NoTrack ? LOWEST_HEIGHT : this._compact ? Math.Clamp(this._room, LOWEST_HEIGHT, COMPACT_HEIGHT) : HEIGHT;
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
    /// The height the wings beside the cover can take, in dp, between 84 and 128
    /// </summary>
    public double Room
    {
        set
        {
            if (value == this._room)
                return;
            this._room = value;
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
            this.Margin = new Thickness(0, 0, -value, 0);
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
