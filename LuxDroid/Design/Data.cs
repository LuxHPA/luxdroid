// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Tokens;
using Paint = Android.Graphics.Paint;

namespace LuxDroid.Design;

/// <summary>
/// The colour of a <see cref="Tag"/>
/// </summary>
public enum TagTone
{
    /// <summary>
    /// <c>text.2</c>
    /// </summary>
    Plain,

    /// <summary>
    /// <c>accent</c>, for something active
    /// </summary>
    On,

    /// <summary>
    /// <c>error</c>
    /// </summary>
    Error,
}

/// <summary>
/// The colour of a <see cref="StatusDot"/>
/// </summary>
public enum StatusTone
{
    /// <summary>
    /// <c>good</c>, as a player that plays
    /// </summary>
    Good,

    /// <summary>
    /// <c>accent</c>, as a player that is ready
    /// </summary>
    On,

    /// <summary>
    /// <c>warning</c>, as a connection that is coming back
    /// </summary>
    Warning,

    /// <summary>
    /// <c>error</c>
    /// </summary>
    Error,
}

/// <summary>
/// A tag: a short text of 12 without a background, in the colour of its tone, wrapping when it is longer than its room;
/// tags in a row stand apart with «·»
/// </summary>
public sealed class Tag : Label
{
    #region Constructor

    /// <summary>
    /// Creates the tag
    /// </summary>
    /// <param name="text">The text</param>
    public Tag(string text)
    {
        this.Text = text;
        this.Typed(LuxType.Caption);
        this.Tone = TagTone.Plain;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The colour
    /// </summary>
    public TagTone Tone
    {
        set { this.Themed(TextColorProperty, value switch { TagTone.On => Palette.Accent, TagTone.Error => Palette.Error, _ => Palette.Text2 }); }
    }

    #endregion
}

/// <summary>
/// A status dot: a node of 9 filled with the colour of its tone
/// </summary>
public sealed class StatusDot : NativeView
{
    #region Class fields

    /// <summary>
    /// The colour
    /// </summary>
    private StatusTone _tone;

    /// <summary>
    /// The node of Android, once built
    /// </summary>
    private DotView? _dot;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the dot
    /// </summary>
    /// <param name="tone">The colour</param>
    public StatusDot(StatusTone tone)
    {
        this._tone = tone;
        this.WidthRequest = LuxShape.NodeSmallSide;
        this.HeightRequest = LuxShape.NodeSmallSide;
        this.VerticalOptions = LayoutOptions.Center;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        this._dot = new DotView(context.Context!) { Tone = this._tone };
        return this._dot;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The colour
    /// </summary>
    public StatusTone Tone
    {
        set
        {
            this._tone = value;
            if (this._dot is not null)
                this._dot.Tone = value;
        }
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The node of Android
    /// </summary>
    internal sealed class DotView : Android.Views.View
    {
        /// <summary>
        /// The paint of the node
        /// </summary>
        private readonly Paint _paint = new Paint(PaintFlags.AntiAlias);

        /// <summary>
        /// The colour
        /// </summary>
        private StatusTone _tone;

        /// <summary>
        /// Creates the node
        /// </summary>
        /// <param name="context">The context of Android</param>
        public DotView(Context context)
            : base(context)
        {
        }

        /// <summary>
        /// The colour
        /// </summary>
        public StatusTone Tone
        {
            set
            {
                this._tone = value;
                this.Invalidate();
            }
        }

        /// <inheritdoc />
        protected override void OnDraw(Canvas canvas)
        {
            this._paint.Color = Natives.Native(this._tone switch { StatusTone.Good => Palette.Good, StatusTone.On => Palette.Accent, StatusTone.Warning => Palette.Warning, _ => Palette.Error });
            LuxPaint.DrawNode(canvas, this.Context!, this.Width / 2f, this.Height / 2f, LuxShape.NodeSmallSide, this._paint);
        }
    }

    #endregion
}

/// <summary>
/// A row of data at least 44 dp high: the key in <c>text.2</c> at the start, the value at the end, in <c>type.mono</c>
/// for a technical value; key and value share the width in halves, and a long one wraps in its half
/// </summary>
public sealed class KeyValue : NativeView
{
    #region Class fields

    /// <summary>
    /// The key
    /// </summary>
    private readonly string _key;

    /// <summary>
    /// The value
    /// </summary>
    private string? _value;

    /// <summary>
    /// The value of Android, once built
    /// </summary>
    private TextView? _valueText;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the row
    /// </summary>
    /// <param name="key">The key</param>
    /// <param name="value">The value</param>
    public KeyValue(string key, string? value = null)
    {
        this._key = key;
        this._value = value;
        this.MinimumHeightRequest = LuxSizes.RowData;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Context android = context.Context!;
        WideLayout row = new WideLayout(android);
        // A key of constants, as PROPERTY_OUTPUT_SAMPLE_RATE, breaks after an underscore rather than within a word
        TextView key = new TextView(android) { Text = this._key.Replace("_", "_\u200B") };

        row.SetMinimumHeight(android.Px(LuxSizes.RowData));
        row.SetPadding(0, android.Px(LuxSpace.Space8), 0, android.Px(LuxSpace.Space8));
        Typography.Apply(key, LuxType.Body);
        key.SetTextColor(Natives.Native(Palette.Text2));
        row.AddView(key, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1) { MarginEnd = android.Px(LuxSpace.Space16) });

        this._valueText = new TextView(android) { Text = this._value, Gravity = GravityFlags.End };
        Typography.Apply(this._valueText, this.Mono ? LuxType.Mono : LuxType.Body);
        this._valueText.SetTextColor(Natives.Native(Palette.Text1));
        row.AddView(this._valueText, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        return row;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The value
    /// </summary>
    public string? Value
    {
        get { return this._value; }
        set
        {
            this._value = value;
            if (this._valueText is not null)
                this._valueText.Text = value;
        }
    }

    /// <summary>
    /// Whether the value is a technical one, in <c>type.mono</c>
    /// </summary>
    public bool Mono { get; init; }

    #endregion
}
