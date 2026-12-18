// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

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
/// <c>type.display-sm</c>; past that it scrolls as any line that does not fit (see
/// <see cref="Natives.Marquee(Android.Widget.TextView)"/>).
/// </summary>
public sealed class TaperTitleView : Android.Widget.TextView
{
    #region Constants

    /// <summary>
    /// The step the weights are rounded to, so that the typefaces built stay few
    /// </summary>
    private const int WEIGHT_STEP = 10;

    #endregion

    #region Class fields

    /// <summary>
    /// The paint the steps are measured with
    /// </summary>
    private readonly TextPaint _paint = new TextPaint(Android.Graphics.PaintFlags.AntiAlias);

    /// <summary>
    /// The largest step the title takes
    /// </summary>
    private LuxTypeStyle _largest;

    /// <summary>
    /// The step the title is in
    /// </summary>
    private LuxTypeStyle? _step;

    /// <summary>
    /// The most lines the title takes
    /// </summary>
    private int _lines = 1;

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
        this._paint.FontFeatureSettings = Typography.TABULAR_FIGURES;
        this.FontFeatureSettings = Typography.TABULAR_FIGURES;
        this.SetIncludeFontPadding(false);
        this.SetTextColor(Natives.Native(Palette.Text1));
        this.Marquee();
        this.Take(largest);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        Android.Views.MeasureSpecMode mode = MeasureSpec.GetMode(widthMeasureSpec);
        int available = MeasureSpec.GetSize(widthMeasureSpec) - this.PaddingLeft - this.PaddingRight;
        LuxTypeStyle step = this._largest;

        if (this._lines == 1 && mode != Android.Views.MeasureSpecMode.Unspecified)
        {
            foreach (LuxTypeStyle candidate in TaperWeights.Steps.SkipWhile(candidate => candidate != this._largest))
            {
                step = candidate;
                this._paint.TextSize = this.Sp(candidate.Size);
                this._paint.LetterSpacing = (float)candidate.TrackingEm;
                if (Android.Text.Layout.GetDesiredWidth(this.TextFormatted, this._paint) <= available)
                    break;
            }
        }
        this.Take(step);
        base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Sets the title in <paramref name="step"/>, unless it is in it already
    /// </summary>
    /// <param name="step">The step</param>
    private void Take(LuxTypeStyle step)
    {
        if (step == this._step)
            return;

        this._step = step;
        this.SetTextSize(Android.Util.ComplexUnitType.Px, this.Sp(step.Size));
        this.LetterSpacing = (float)step.TrackingEm;
        AndroidX.Core.Widget.TextViewCompat.SetLineHeight(this, this.Sp(step.LineHeight));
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
            text.SetSpan(new TypeSpan(LuxFonts.Get(LuxFontFamily.Sans, weight)), start, text.Length(), SpanTypes.ExclusiveExclusive);
        }
        return text;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The text of the title
    /// </summary>
    public string Title
    {
        set
        {
            TextElementEnumerator graphemes;
            List<string> letters = new List<string>();

            // A text set again lays the title out again, and its scroll starts again from its start
            if (value == this.Text)
                return;
            graphemes = StringInfo.GetTextElementEnumerator(value);
            while (graphemes.MoveNext())
                letters.Add(graphemes.GetTextElement());
            this.TextFormatted = Tapered(letters);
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
            this.RequestLayout();
        }
    }

    /// <summary>
    /// The most lines the title takes where one is not enough, at its largest step, cut past them: 1 unless given; the
    /// title of an error at full page takes 2, the title of an album in its information as many as it needs
    /// </summary>
    public int Lines
    {
        set
        {
            if (value == this._lines)
                return;
            this._lines = value;
            if (value == 1)
            {
                this.Marquee();
            }
            else
            {
                this.SetSingleLine(false);
                this.SetMaxLines(value);
                this.Ellipsize = TextUtils.TruncateAt.End;
            }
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
            this.SetTextColor(Natives.Native(value));
        }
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
    /// The most lines the title takes
    /// </summary>
    private int _lines = 1;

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
        this._view = new TaperTitleView(context.Context!, this._largest) { Title = this._text, Lines = this._lines, Color = this._color };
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
            if (value == this._text)
                return;
            this._text = value;
            if (this._view is null)
                return;
            this._view.Title = value;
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
    /// The most lines the title takes where one is not enough, at its largest step, cut past them: 1 unless given; the
    /// title of an error at full page takes 2
    /// </summary>
    public int Lines
    {
        set
        {
            if (value == this._lines)
                return;
            this._lines = value;
            if (this._view is null)
                return;
            this._view.Lines = value;
            this.InvalidateMeasure();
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
            this._view?.Color = value;
        }
    }

    #endregion
}
