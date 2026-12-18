using Android.Content;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// What the signal line shows at the output
/// </summary>
/// <param name="Format">The format at the output, as «32/192»; null for none</param>
/// <param name="Device">The device that plays, as «Topping G5»; null for none</param>
public sealed record SignalOutput(string? Format, string? Device);

/// <summary>
/// The line of the signal path of the player, in <c>type.mono</c>: the time played in <c>text.1</c> and the duration
/// at the start, the indicator of the signal path after a dot of <c>warning</c> while LuxDSP is coming back, and the
/// format at the output and the device that plays in <c>accent</c> at the end; without the output the indicator stands
/// at the end. The parts keep a gap between them; when they do not fit, the format at the output gives way first, then
/// the name of the device, which scrolls, as the device is what tells where the music goes.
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
    /// The format at the output, with the dot before the device
    /// </summary>
    private TextView? _format;

    /// <summary>
    /// The device that plays
    /// </summary>
    private TextView? _device;

    /// <summary>
    /// The room between the indicator and the output
    /// </summary>
    private Android.Views.View? _outputRoom;

    /// <summary>
    /// What the line shows at the output; null for nothing
    /// </summary>
    private SignalOutput? _shownOutput;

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
        this._format = android.Text(LuxType.Mono);
        this._format.SetTextColor(Natives.Native(Palette.Accent));
        this._device = android.Text(LuxType.Mono);
        this._device.SetTextColor(Natives.Native(Palette.Accent));
        row = new LineRow(android, this._format, this._device) { Clickable = true, Focusable = true };

        row.AddView(this._elapsed, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        row.AddView(this._duration, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        // The indicator stands at the end of a line with the times, right after the dot on a tag
        row.AddView(new Android.Views.View(android), new LinearLayout.LayoutParams(0, 0, this._tag ? 0 : 1) { MarginStart = this._tag ? 0 : gap });
        row.AddView(this._dot, new LinearLayout.LayoutParams(dot, dot) { MarginEnd = android.Px(DOT_GAP) });
        row.AddView(this._indicator, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { Weight = this._tag ? 1 : 0 });
        this._outputRoom = new Android.Views.View(android);
        row.AddView(this._outputRoom, new LinearLayout.LayoutParams(0, 0, 1) { MarginStart = gap });
        row.AddView(this._format, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        row.AddView(this._device, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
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
        string? format = this._shownOutput?.Format;
        string? device = this._shownOutput?.Device;
        string duration = this._durationText is null ? string.Empty : $" / {this._durationText}";
        string formatText = device is null ? format ?? string.Empty : $"{format} · ";

        if (this._indicator is null)
            return;

        // A text set again lays its part out again, and the device that scrolls starts again from its start: each text
        // is set only when it changes
        if (this._elapsed!.Text != (this._elapsedText ?? string.Empty))
            this._elapsed.Text = this._elapsedText;
        this._elapsed.Visibility = this._tag || this._elapsedText is null ? ViewStates.Gone : ViewStates.Visible;
        if (this._duration!.Text != duration)
            this._duration.Text = duration;
        this._duration.Visibility = this._tag || this._durationText is null ? ViewStates.Gone : ViewStates.Visible;
        this._dot!.Visibility = this._reconnecting ? ViewStates.Visible : ViewStates.Gone;
        if (this._indicator.Text != this._indicatorText)
            this._indicator.Text = this._indicatorText;
        if (this._format!.Text != formatText)
            this._format.Text = formatText;
        this._format.Visibility = this._tag || format is null ? ViewStates.Gone : ViewStates.Visible;
        if (this._device!.Text != (device ?? string.Empty))
            this._device.Text = device;
        this._device.Visibility = this._tag || device is null ? ViewStates.Gone : ViewStates.Visible;
        this._outputRoom!.Visibility = this._tag || (format is null && device is null) ? ViewStates.Gone : ViewStates.Visible;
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
            if (value == this._indicatorText)
                return;
            this._indicatorText = value;
            this.Show();
        }
    }

    /// <summary>
    /// The format at the output and the device that plays; null for none
    /// </summary>
    public SignalOutput? Output
    {
        set
        {
            if (value == this._shownOutput)
                return;
            this._shownOutput = value;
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
            if (value == this._reconnecting)
                return;
            this._reconnecting = value;
            this.Show();
        }
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The row of the line: the times and the indicator keep their width, and the output takes what they leave of the
    /// row: the format gives way first, then the device, which scrolls
    /// </summary>
    private sealed class LineRow : WideLayout
    {
        #region Class fields

        /// <summary>
        /// The format at the output, the part that gives way first
        /// </summary>
        private readonly TextView _format;

        /// <summary>
        /// The device that plays, the part that gives way last
        /// </summary>
        private readonly TextView _device;

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the row
        /// </summary>
        /// <param name="context">The context of Android</param>
        /// <param name="format">The format at the output</param>
        /// <param name="device">The device that plays</param>
        public LineRow(Context context, TextView format, TextView device)
            : base(context)
        {
            this._format = format;
            this._device = device;
        }

        #endregion

        #region Protected methods

        /// <inheritdoc />
        /// <remarks>
        /// A row of Android with weighted rooms measures each part on the whole row: the parts beyond its end take the
        /// format away, then narrow the device by as much as is still over
        /// </remarks>
        protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
        {
            int used = this.PaddingLeft + this.PaddingRight;
            int over;
            TextView last;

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
            if (over <= 0)
                return;
            if (this._format.Visibility != ViewStates.Gone && this._device.Visibility != ViewStates.Gone)
            {
                over -= this._format.MeasuredWidth;
                this._format.Measure(MeasureSpec.MakeMeasureSpec(0, Android.Views.MeasureSpecMode.Exactly),
                    MeasureSpec.MakeMeasureSpec(this._format.MeasuredHeight, Android.Views.MeasureSpecMode.Exactly));
            }
            last = this._device.Visibility != ViewStates.Gone ? this._device : this._format;
            if (over <= 0 || last.Visibility == ViewStates.Gone)
                return;
            last.Measure(
                MeasureSpec.MakeMeasureSpec(Math.Max(0, last.MeasuredWidth - over), Android.Views.MeasureSpecMode.Exactly),
                MeasureSpec.MakeMeasureSpec(last.MeasuredHeight, Android.Views.MeasureSpecMode.Exactly));
        }

        #endregion
    }

    #endregion
}
