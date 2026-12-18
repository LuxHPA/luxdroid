// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// What the player shows of the output of the signal path
/// </summary>
/// <param name="Format">The format at the output, as «32/192»; null for none</param>
/// <param name="Device">The name of the device that plays, as «Topping G5»; null for none</param>
/// <param name="Driver">The short name of the driver it plays with, as «USB LuxDroid»; null for none</param>
public sealed record SignalOutput(string? Format, string? Device, string? Driver);

/// <summary>
/// The line of the signal path of the player, in <c>type.mono</c>: the time played in <c>text.1</c> and the duration
/// at the start, the device that plays and its driver in <c>accent</c> at the end, as «Topping G5 · USB LuxDroid». The
/// parts keep a gap between them; when they do not fit, the name of the device gives way and scrolls, while the driver
/// keeps its width, as the driver tells at a glance which way the music goes. It is the way to the signal path: a tap
/// anywhere on it opens it. As a tag, without the times and the output, it carries the state of the player in
/// <c>type.caption</c>, after a dot of <c>warning</c> while LuxDSP is coming back.
/// </summary>
public sealed class SignalLine : NativeView
{
    #region Constants

    /// <summary>
    /// The distance of the dot from the state of the player
    /// </summary>
    private const double DOT_GAP = LuxSpace.Space8;

    /// <summary>
    /// The least distance between the times and the output
    /// </summary>
    private const double PART_GAP = LuxSpace.Space16;

    #endregion

    #region Class fields

    /// <summary>
    /// What a tap does
    /// </summary>
    private readonly Action _tapped;

    /// <summary>
    /// The line is a tag, without the times and the output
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
    /// The room between the times and the output
    /// </summary>
    private Android.Views.View? _outputRoom;

    /// <summary>
    /// The device that plays
    /// </summary>
    private TextView? _device;

    /// <summary>
    /// The driver, with the dot after the device
    /// </summary>
    private TextView? _driver;

    /// <summary>
    /// On a tag, the dot while LuxDSP is coming back
    /// </summary>
    private StatusDot.DotView? _dot;

    /// <summary>
    /// On a tag, the state of the player
    /// </summary>
    private TextView? _indicator;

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
    /// The state of the player shown on a tag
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
    /// <param name="tag">The line is a tag with the state of the player, without the times and the output</param>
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
        LineRow row;

        this._elapsed = android.Text(LuxType.Mono);
        this._elapsed.SetTextColor(Natives.Native(Palette.Text1));
        this._duration = android.Text(LuxType.Mono);
        this._duration.SetTextColor(Natives.Native(Palette.Text2));
        this._outputRoom = new Android.Views.View(android);
        this._device = android.Text(LuxType.Mono);
        this._device.SetTextColor(Natives.Native(Palette.Accent));
        this._driver = android.Text(LuxType.Mono);
        this._driver.SetTextColor(Natives.Native(Palette.Accent));
        this._dot = new StatusDot.DotView(android) { Tone = StatusTone.Warning };
        this._indicator = android.Text(LuxType.Caption);
        this._indicator.SetTextColor(Natives.Native(Palette.Text2));
        row = new LineRow(android, this._device) { Clickable = true, Focusable = true };

        row.AddView(this._elapsed, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        row.AddView(this._duration, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        // The output stands at the end of the line, at least the gap after the times
        row.AddView(this._outputRoom, new LinearLayout.LayoutParams(0, 0, 1) { MarginStart = android.Px(PART_GAP) });
        row.AddView(this._device, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        row.AddView(this._driver, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        row.AddView(this._dot, new LinearLayout.LayoutParams(dot, dot) { MarginEnd = android.Px(DOT_GAP) });
        row.AddView(this._indicator, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        LuxStates.Row(row);
        row.Click += (_, _) => this._tapped();
        this.Show();
        return row;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the times and the output, or on a tag the dot and the state of the player
    /// </summary>
    private void Show()
    {
        string? device = this._shownOutput?.Device;
        string? driver = this._shownOutput?.Driver;
        string duration = this._durationText is null ? string.Empty : $" / {this._durationText}";
        string driverText = device is null ? driver ?? string.Empty : $" · {driver}";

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
        if (this._device!.Text != (device ?? string.Empty))
            this._device.Text = device;
        this._device.Visibility = this._tag || device is null ? ViewStates.Gone : ViewStates.Visible;
        if (this._driver!.Text != driverText)
            this._driver.Text = driverText;
        this._driver.Visibility = this._tag || driver is null ? ViewStates.Gone : ViewStates.Visible;
        this._outputRoom!.Visibility = this._tag || (device is null && driver is null) ? ViewStates.Gone : ViewStates.Visible;
        this._dot!.Visibility = this._tag && this._reconnecting ? ViewStates.Visible : ViewStates.Gone;
        if (this._indicator.Text != this._indicatorText)
            this._indicator.Text = this._indicatorText;
        this._indicator.Visibility = this._tag ? ViewStates.Visible : ViewStates.Gone;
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
    /// On a tag, the state of the player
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
    /// The device that plays and its driver; null for none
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
    /// On a tag, whether LuxDSP is coming back: the dot of <c>warning</c> stands before the state of the player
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
    /// The row of the line: the times and the driver keep their width, and the device takes what they leave of the row
    /// and scrolls in it
    /// </summary>
    private sealed class LineRow : WideLayout
    {
        #region Class fields

        /// <summary>
        /// The device that plays, the part that gives way
        /// </summary>
        private readonly TextView _device;

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the row
        /// </summary>
        /// <param name="context">The context of Android</param>
        /// <param name="device">The device that plays</param>
        public LineRow(Context context, TextView device)
            : base(context)
        {
            this._device = device;
        }

        #endregion

        #region Protected methods

        /// <inheritdoc />
        /// <remarks>
        /// A row of Android with a weighted room measures each part on the whole row: the parts beyond its end narrow
        /// the device by as much as is over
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
            if (over <= 0 || this._device.Visibility == ViewStates.Gone)
                return;
            this._device.Measure(
                MeasureSpec.MakeMeasureSpec(Math.Max(0, this._device.MeasuredWidth - over), Android.Views.MeasureSpecMode.Exactly),
                MeasureSpec.MakeMeasureSpec(this._device.MeasuredHeight, Android.Views.MeasureSpecMode.Exactly));
        }

        #endregion
    }

    #endregion
}
