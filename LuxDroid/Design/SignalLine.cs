using Android.Content;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// The line of the signal path of the player, in <c>type.mono</c>: the time played in <c>text.1</c> and the duration
/// at the start, the indicator of the signal path after a dot of <c>warning</c> while LuxDSP is coming back, and the
/// format at the output in <c>accent</c> at the end; without the output the indicator stands at the end. The parts keep
/// a gap between them; when they do not fit, the format at the output gives way, cut at its end.
/// It is the way to the signal path: a tap anywhere on it opens it. As a tag, without the times, it carries the state
/// of the player in <c>type.caption</c> at the start.
/// </summary>
public sealed class SignalLine : NativeView
{
    #region Constants

    /// <summary>
    /// The distance of the dot from the indicator
    /// </summary>
    private const double DOT_GAP = LuxSpace.Space8;

    /// <summary>
    /// The least distance between the parts of the line
    /// </summary>
    private const double PART_GAP = LuxSpace.Space16;

    #endregion

    #region Class fields

    /// <summary>
    /// What a tap does
    /// </summary>
    private readonly Action _tapped;

    /// <summary>
    /// The line is a tag, without the times
    /// </summary>
    private readonly bool _tag;

    /// <summary>
    /// The time played
    /// </summary>
    private TextView? _elapsed;

    /// <summary>
    /// The duration, after a slash
    /// </summary>
    private TextView? _duration;

    /// <summary>
    /// The dot while LuxDSP is coming back
    /// </summary>
    private StatusDot.DotView? _dot;

    /// <summary>
    /// The indicator
    /// </summary>
    private TextView? _indicator;

    /// <summary>
    /// The format at the output
    /// </summary>
    private TextView? _output;

    /// <summary>
    /// The room between the indicator and the output
    /// </summary>
    private Android.Views.View? _outputRoom;

    /// <summary>
    /// The format at the output shown; null for none
    /// </summary>
    private string? _outputText;

    /// <summary>
    /// The time played shown
    /// </summary>
    private string? _elapsedText;

    /// <summary>
    /// The duration shown
    /// </summary>
    private string? _durationText;

    /// <summary>
    /// The indicator shown
    /// </summary>
    private string _indicatorText = string.Empty;

    /// <summary>
    /// LuxDSP is coming back
    /// </summary>
    private bool _reconnecting;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the line, as tall as the touch area
    /// </summary>
    /// <param name="tapped">What a tap does: it opens the signal path</param>
    /// <param name="tag">The line is a tag with the state of the player, without the times</param>
    public SignalLine(Action tapped, bool tag = false)
    {
        this._tapped = tapped;
        this._tag = tag;
        this.HeightRequest = LuxSizes.TouchMin;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Context android = context.Context!;
        int dot = android.Px(LuxShape.NodeSmallSide);
        int gap = android.Px(PART_GAP);
        LineRow row;

        this._elapsed = android.Text(LuxType.Mono);
        this._elapsed.SetTextColor(Natives.Native(Palette.Text1));
        this._duration = android.Text(LuxType.Mono);
        this._duration.SetTextColor(Natives.Native(Palette.Text2));
        this._dot = new StatusDot.DotView(android) { Tone = StatusTone.Warning };
        this._indicator = android.Text(this._tag ? LuxType.Caption : LuxType.Mono);
        this._indicator.SetTextColor(Natives.Native(Palette.Text2));
        this._indicator.SetSingleLine(true);
        this._indicator.Ellipsize = Android.Text.TextUtils.TruncateAt.End;
        this._output = android.Text(LuxType.Mono);
        this._output.SetTextColor(Natives.Native(Palette.Accent));
        this._output.SetSingleLine(true);
        row = new LineRow(android, this._output) { Clickable = true, Focusable = true };

        row.AddView(this._elapsed, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        row.AddView(this._duration, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        // The indicator stands at the end of a line with the times, right after the dot on a tag
        row.AddView(new Android.Views.View(android), new LinearLayout.LayoutParams(0, 0, this._tag ? 0 : 1) { MarginStart = this._tag ? 0 : gap });
        row.AddView(this._dot, new LinearLayout.LayoutParams(dot, dot) { MarginEnd = android.Px(DOT_GAP) });
        row.AddView(this._indicator, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { Weight = this._tag ? 1 : 0 });
        this._outputRoom = new Android.Views.View(android);
        row.AddView(this._outputRoom, new LinearLayout.LayoutParams(0, 0, 1) { MarginStart = gap });
        row.AddView(this._output, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        LuxStates.Row(row);
        row.Click += (_, _) => this._tapped();
        this.Show();
        return row;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the times, the dot and the indicator
    /// </summary>
    private void Show()
    {
        if (this._indicator is null)
            return;

        this._elapsed!.Text = this._elapsedText;
        this._elapsed.Visibility = this._tag || this._elapsedText is null ? ViewStates.Gone : ViewStates.Visible;
        this._duration!.Text = this._durationText is null ? null : $" / {this._durationText}";
        this._duration.Visibility = this._tag || this._durationText is null ? ViewStates.Gone : ViewStates.Visible;
        this._dot!.Visibility = this._reconnecting ? ViewStates.Visible : ViewStates.Gone;
        this._indicator.Text = this._indicatorText;
        this._output!.Text = this._outputText;
        this._output.Visibility = this._tag || this._outputText is null ? ViewStates.Gone : ViewStates.Visible;
        this._outputRoom!.Visibility = this._output.Visibility;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The time played; null hides the times
    /// </summary>
    public string? Elapsed
    {
        set
        {
            if (value == this._elapsedText)
                return;
            this._elapsedText = value;
            this.Show();
        }
    }

    /// <summary>
    /// The duration; null for a track without one
    /// </summary>
    public string? Duration
    {
        set
        {
            if (value == this._durationText)
                return;
            this._durationText = value;
            this.Show();
        }
    }

    /// <summary>
    /// The indicator of the signal path
    /// </summary>
    public string Indicator
    {
        set
        {
            this._indicatorText = value;
            this.Show();
        }
    }

    /// <summary>
    /// The format at the output, as «32/192 · USB»; null for none
    /// </summary>
    public string? Output
    {
        set
        {
            if (value == this._outputText)
                return;
            this._outputText = value;
            this.Show();
        }
    }

    /// <summary>
    /// Whether LuxDSP is coming back: the dot of <c>warning</c> stands before the indicator
    /// </summary>
    public bool Reconnecting
    {
        set
        {
            this._reconnecting = value;
            this.Show();
        }
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The row of the line: the times and the indicator keep their width, and the format at the output takes what they
    /// leave of the row, cut at its end
    /// </summary>
    private sealed class LineRow : WideLayout
    {
        #region Class fields

        /// <summary>
        /// The format at the output
        /// </summary>
        private readonly TextView _output;

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the row
        /// </summary>
        /// <param name="context">The context of Android</param>
        /// <param name="output">The format at the output, the part that gives way</param>
        public LineRow(Context context, TextView output)
            : base(context)
        {
            this._output = output;
        }

        #endregion

        #region Protected methods

        /// <inheritdoc />
        /// <remarks>
        /// A row of Android with weighted rooms measures each part on the whole row: the parts beyond its end narrow
        /// the format at the output by as much
        /// </remarks>
        protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
        {
            int used = this.PaddingLeft + this.PaddingRight;
            int over;

            base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
            for (int index = 0; index < this.ChildCount; index++)
            {
                Android.Views.View child = this.GetChildAt(index)!;
                if (child.Visibility == ViewStates.Gone)
                    continue;
                MarginLayoutParams margins = (MarginLayoutParams)child.LayoutParameters!;
                used += child.MeasuredWidth + margins.LeftMargin + margins.RightMargin;
            }
            over = used - this.MeasuredWidth;
            if (over <= 0 || this._output.Visibility == ViewStates.Gone)
                return;
            this._output.Measure(
                MeasureSpec.MakeMeasureSpec(Math.Max(0, this._output.MeasuredWidth - over), Android.Views.MeasureSpecMode.Exactly),
                MeasureSpec.MakeMeasureSpec(this._output.MeasuredHeight, Android.Views.MeasureSpecMode.Exactly));
        }

        #endregion
    }

    #endregion
}
