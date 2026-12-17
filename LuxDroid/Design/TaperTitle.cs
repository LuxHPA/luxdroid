using System.Globalization;
using Android.Content;
using Android.Text;
using Android.Text.Style;
using LuxHPA.Design.Geometry;
using LuxHPA.Design.Tokens;
using Typeface = Android.Graphics.Typeface;

namespace LuxDroid.Design;

/// <summary>
/// The tapered title: one line in <c>text.1</c> where every letter has its own weight, from 720 on the first to 160 on
/// the last, spaces included, as the ribbon thins into the thread. A letter is a grapheme, so accents and emoji stay
/// whole. The title takes the largest step that fits its width, from the one it is given down to
/// <c>type.display-sm</c>; past that it is cut with an ellipsis that takes the last weight. Its accessible name is the
/// whole text.
/// </summary>
public sealed class TaperTitleView : Android.Views.View
{
    #region Constants

    /// <summary>
    /// The ellipsis of a title cut
    /// </summary>
    private const string ELLIPSIS = "…";

    /// <summary>
    /// The step the weights are rounded to, so that the typefaces built stay few
    /// </summary>
    private const int WEIGHT_STEP = 10;

    #endregion

    #region Class fields

    /// <summary>
    /// The paint of the text
    /// </summary>
    private readonly TextPaint _paint = new TextPaint(Android.Graphics.PaintFlags.AntiAlias);

    /// <summary>
    /// The letters of the title
    /// </summary>
    private List<string> _letters = new List<string>();

    /// <summary>
    /// The largest step the title takes
    /// </summary>
    private LuxTypeStyle _largest;

    /// <summary>
    /// The line laid out, once measured
    /// </summary>
    private StaticLayout? _line;

    /// <summary>
    /// The step the line was laid out in
    /// </summary>
    private LuxTypeStyle _step;

    /// <summary>
    /// The width the line was laid out for, and the largest step it was laid out from
    /// </summary>
    private (int Width, LuxTypeStyle Largest)? _laidOut;

    /// <summary>
    /// The title goes on a second line where one is not enough
    /// </summary>
    private bool _twoLines;

    /// <summary>
    /// The colour of the title
    /// </summary>
    private ThemeColor _color = Palette.Text1;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates a title without text
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="largest">The largest step the title takes, one of <see cref="TaperWeights.Steps"/></param>
    public TaperTitleView(Context context, LuxTypeStyle largest)
        : base(context)
    {
        this._largest = largest;
        this._step = largest;
        this._paint.FontFeatureSettings = Typography.TABULAR_FIGURES;
        this.ImportantForAccessibility = Android.Views.ImportantForAccessibility.Yes;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        Android.Views.MeasureSpecMode mode = MeasureSpec.GetMode(widthMeasureSpec);
        int available = mode == Android.Views.MeasureSpecMode.Unspecified ? int.MaxValue : MeasureSpec.GetSize(widthMeasureSpec);
        LuxTypeStyle step = this.Lay(available);
        int width = mode == Android.Views.MeasureSpecMode.Exactly ? available : Math.Min(available, this._line!.Width);

        this.SetMeasuredDimension(width, this.Sp(step.LineHeight) * this._line!.LineCount);
    }

    /// <inheritdoc />
    protected override void OnDraw(Android.Graphics.Canvas canvas)
    {
        base.OnDraw(canvas);
        if (this._line is null)
            return;

        this._paint.Color = Natives.Native(this._color);
        canvas.Save();
        // The lines stand in the middle of the line height of their step
        canvas.Translate(0, (this.Height - this._line.Height) / 2f);
        this._line.Draw(canvas);
        canvas.Restore();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Lays the title out in <paramref name="available"/>: the largest step that fits, otherwise the smallest one cut
    /// with the ellipsis, the letters thinning down to it
    /// </summary>
    /// <param name="available">The width at hand, in pixels</param>
    /// <returns>The step taken</returns>
    private LuxTypeStyle Lay(int available)
    {
        SpannableStringBuilder text = Tapered(this._letters);
        int width = 0;

        if (this._laidOut == (available, this._largest))
            return this._step;

        if (this._twoLines)
        {
            // Two lines keep the largest step; the taper runs across both as one text
            this._step = this._largest;
            this._paint.TextSize = this.Sp(this._largest.Size);
            this._paint.LetterSpacing = (float)this._largest.TrackingEm;
            width = (int)Math.Ceiling(Android.Text.Layout.GetDesiredWidth(text, this._paint));
            this._line = StaticLayout.Builder.Obtain(text, 0, text.Length(), this._paint, Math.Max(1, Math.Min(width, available)))!
                .SetIncludePad(false)!
                .SetMaxLines(2)!
                .SetEllipsize(TextUtils.TruncateAt.End)!
                .SetLineSpacing(this.Sp(this._largest.LineHeight) - this._paint.FontSpacing, 1)!
                .Build();
            this._laidOut = (available, this._largest);
            return this._step;
        }
        foreach (LuxTypeStyle step in TaperWeights.Steps.SkipWhile(step => step != this._largest))
        {
            this._step = step;
            this._paint.TextSize = this.Sp(step.Size);
            this._paint.LetterSpacing = (float)step.TrackingEm;
            width = (int)Math.Ceiling(Android.Text.Layout.GetDesiredWidth(text, this._paint));
            if (width <= available)
                break;
        }
        for (int count = this._letters.Count - 1; width > available && count > 0; count--)
        {
            List<string> kept = this._letters.Take(count).ToList();

            while (kept.Count > 1 && string.IsNullOrWhiteSpace(kept[^1]))
                kept.RemoveAt(kept.Count - 1);
            kept.Add(ELLIPSIS);
            text = Tapered(kept);
            width = (int)Math.Ceiling(Android.Text.Layout.GetDesiredWidth(text, this._paint));
        }

        this._line = StaticLayout.Builder.Obtain(text, 0, text.Length(), this._paint, Math.Max(1, Math.Min(width, available)))!
            .SetIncludePad(false)!
            .SetMaxLines(1)!
            .Build();
        this._laidOut = (available, this._largest);
        return this._step;
    }

    /// <summary>
    /// The pixels of <paramref name="sp"/>, which follow the size of the text the user chose
    /// </summary>
    /// <param name="sp">The length in sp</param>
    /// <returns>The pixels</returns>
    private int Sp(double sp)
    {
        return (int)Math.Round(Android.Util.TypedValue.ApplyDimension(Android.Util.ComplexUnitType.Sp, (float)sp, this.Resources!.DisplayMetrics));
    }

    /// <summary>
    /// <paramref name="letters"/> with the weight of each one, from the first weight of the taper to the last
    /// </summary>
    /// <param name="letters">The letters</param>
    /// <returns>The text</returns>
    private static SpannableStringBuilder Tapered(List<string> letters)
    {
        SpannableStringBuilder text = new SpannableStringBuilder();

        for (int index = 0; index < letters.Count; index++)
        {
            int start = text.Length();
            int weight = (int)Math.Round(TaperWeights.Weight(index, letters.Count) / WEIGHT_STEP) * WEIGHT_STEP;

            text.Append(letters[index]);
            text.SetSpan(new WeightSpan(LuxFonts.Get(LuxFontFamily.Sans, weight)), start, text.Length(), SpanTypes.ExclusiveExclusive);
        }
        return text;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The text of the title
    /// </summary>
    public string Text
    {
        set
        {
            TextElementEnumerator graphemes = StringInfo.GetTextElementEnumerator(value);

            this._letters = new List<string>();
            while (graphemes.MoveNext())
                this._letters.Add(graphemes.GetTextElement());
            this.ContentDescription = value;
            this._laidOut = null;
            this.RequestLayout();
            this.Invalidate();
        }
    }

    /// <summary>
    /// The largest step the title takes, one of <see cref="TaperWeights.Steps"/>
    /// </summary>
    public LuxTypeStyle Largest
    {
        set
        {
            if (value == this._largest)
                return;
            this._largest = value;
            this._laidOut = null;
            this.RequestLayout();
            this.Invalidate();
        }
    }

    /// <summary>
    /// Whether the title goes on a second line where one is not enough, at its largest step: only the title of an error
    /// at full page does
    /// </summary>
    public bool TwoLines
    {
        set
        {
            this._twoLines = value;
            this._laidOut = null;
            this.RequestLayout();
        }
    }

    /// <summary>
    /// The colour of the title: <c>text.1</c>, or <c>accent</c> for a title that a tap acts on
    /// </summary>
    public ThemeColor Color
    {
        set
        {
            this._color = value;
            this.Invalidate();
        }
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The typeface of one letter, with its own weight
    /// </summary>
    /// <param name="typeface">The typeface</param>
    private sealed class WeightSpan(Typeface typeface) : MetricAffectingSpan
    {
        #region Public methods

        /// <inheritdoc />
        public override void UpdateMeasureState(TextPaint textPaint)
        {
            textPaint.SetTypeface(typeface);
        }

        /// <inheritdoc />
        public override void UpdateDrawState(TextPaint? tp)
        {
            tp?.SetTypeface(typeface);
        }

        #endregion
    }

    #endregion
}

/// <summary>
/// The tapered title in a page of MAUI: see <see cref="TaperTitleView"/>
/// </summary>
public sealed class TaperTitle : NativeView
{
    #region Class fields

    /// <summary>
    /// The text
    /// </summary>
    private string _text = string.Empty;

    /// <summary>
    /// The largest step the title takes
    /// </summary>
    private LuxTypeStyle _largest = LuxType.DisplaySm;

    /// <summary>
    /// The title goes on a second line where one is not enough
    /// </summary>
    private bool _twoLines;

    /// <summary>
    /// The colour of the title
    /// </summary>
    private ThemeColor _color = Palette.Text1;

    /// <summary>
    /// The title of Android, once built
    /// </summary>
    private TaperTitleView? _view;

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        this._view = new TaperTitleView(context.Context!, this._largest) { Text = this._text, TwoLines = this._twoLines, Color = this._color };
        return this._view;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The text of the title
    /// </summary>
    public string Text
    {
        set
        {
            this._text = value;
            if (this._view is null)
                return;
            this._view.Text = value;
            this.InvalidateMeasure();
        }
    }

    /// <summary>
    /// The largest step the title takes, one of <see cref="TaperWeights.Steps"/>: <c>type.display-sm</c> unless
    /// given
    /// </summary>
    public LuxTypeStyle Largest
    {
        set
        {
            if (value == this._largest)
                return;
            this._largest = value;
            if (this._view is null)
                return;
            this._view.Largest = value;
            this.InvalidateMeasure();
        }
    }

    /// <summary>
    /// Whether the title goes on a second line where one is not enough, at its largest step: only the title of an error
    /// at full page does
    /// </summary>
    public bool TwoLines
    {
        init { this._twoLines = value; }
    }

    /// <summary>
    /// The colour of the title: <c>text.1</c>, or <c>accent</c> for a title that a tap acts on
    /// </summary>
    public ThemeColor Color
    {
        set
        {
            this._color = value;
            this._view?.Color = value;
        }
    }

    #endregion
}
