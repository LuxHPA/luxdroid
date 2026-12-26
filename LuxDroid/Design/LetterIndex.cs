// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using LuxHPA.Api;
using LuxHPA.Api.Presentation;
using LuxHPA.Design.Tokens;
using Paint = Android.Graphics.Paint;

namespace LuxDroid.Design;

/// <summary>
/// The letter index at the right of a list the music server indexes: <c>#</c> and A to Z in <c>type.index</c> spread
/// over its height down to the fade above the foot, a letter without items dimmed, in a column 28 dp wide that the list leaves to it. A touch or a drag
/// on a letter lights it in <c>accent</c> 700, shows it in the letter bubble, an action chip 16 dp at the left of the
/// column level with the finger, and jumps to where the letter starts: while the finger moves to the rows already
/// read, once it lifts to any. Without a touch the letter of the first row in view is lit, following the scrolling. Only
/// the column takes the touches; the room of the bubble lets them through to the list.
/// </summary>
public sealed class LetterIndexView : NativeView
{
    #region Constants

    /// <summary>
    /// The width of the column, which the list leaves to it
    /// </summary>
    private const double STRIP_WIDTH = 28;

    /// <summary>
    /// The room between the body of the bubble and the column
    /// </summary>
    private const double BUBBLE_GAP = 16;

    /// <summary>
    /// The letter in the bubble
    /// </summary>
    private static readonly LuxTypeStyle BUBBLE_LETTER = new LuxTypeStyle("letter-bubble", LuxFontFamily.Sans, 28, 28, 300);

    #endregion

    #region Class fields

    /// <summary>
    /// The description of the column, for TalkBack
    /// </summary>
    private readonly string _description;

    /// <summary>
    /// Jumps to the index in the list of a row: while the finger moves, or once it lifts
    /// </summary>
    private readonly Action<int, bool> _jump;

    /// <summary>
    /// The list the index stands beside, which leaves it its room while it shows
    /// </summary>
    private readonly Microsoft.Maui.Controls.View _list;

    /// <summary>
    /// Whether each letter of <see cref="LetterJumps.LETTERS"/> has items, which the column draws
    /// </summary>
    private readonly bool[] _present = new bool[LetterJumps.LETTERS.Length];

    /// <summary>
    /// The index in the list each letter of <see cref="LetterJumps.LETTERS"/> jumps to
    /// </summary>
    private int[] _jumps = Array.Empty<int>();

    /// <summary>
    /// The letters with items and the index of the first item of each; empty before <see cref="Show"/>
    /// </summary>
    private IReadOnlyList<IndexLetter> _letters = Array.Empty<IndexLetter>();

    /// <summary>
    /// The letter of the first row in view, by its index in <see cref="LetterJumps.LETTERS"/>; -1 for none
    /// </summary>
    private int _current = -1;

    /// <summary>
    /// The column of Android, once built
    /// </summary>
    private LetterStripView? _strip;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the index, hidden until it has letters
    /// </summary>
    /// <param name="description">The description of the column, for TalkBack</param>
    /// <param name="jump">Jumps to the index in the list of the row where a letter starts, with whether the finger
    /// lifted on the letter</param>
    /// <param name="list">The list the index stands beside</param>
    public LetterIndexView(string description, Action<int, bool> jump, Microsoft.Maui.Controls.View list)
    {
        this._description = description;
        this._jump = jump;
        this._list = list;
        this.HorizontalOptions = LayoutOptions.End;
        // The column ends above the fade over the bottom of the list, where its last letters would fade
        this.Margin = new Thickness(0, 0, 0, PageContent.BOTTOM_FADE);
        this.WidthRequest = LuxChips.LetterBubble + ChipView.Reach(LuxChips.LetterBubble) + BUBBLE_GAP + STRIP_WIDTH;
        this.Shown = false;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Shows the letters that have items, the others dimmed, and jumps from each letter to where
    /// <see cref="LetterJumps"/> places it
    /// </summary>
    /// <param name="letters">The letters with items and the index of the first item of each, in the order of the list;
    /// not empty</param>
    public void Show(IReadOnlyList<IndexLetter> letters)
    {
        this._letters = letters;
        this._jumps = LetterJumps.Of(letters);
        for (int letter = 0; letter < this._present.Length; letter++)
        {
            this._present[letter] = false;
            foreach (IndexLetter known in letters)
            {
                if (known.Letter[0] == LetterJumps.LETTERS[letter])
                    this._present[letter] = true;
            }
        }
        this._strip?.Invalidate();
    }

    /// <summary>
    /// Lights the letter of the row at <paramref name="offset"/>, the first one in view
    /// </summary>
    /// <param name="offset">The index in the list of the row</param>
    public void Follow(int offset)
    {
        if (this._letters.Count == 0)
            return;

        this._current = LetterJumps.LetterOf(this._letters, offset);
        this._strip?.Current = this._current;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Context android = context.Context!;
        FrameLayout frame = new FrameLayout(android);
        FrameLayout bubble = new FrameLayout(android) { Visibility = ViewStates.Gone };
        ChipView chip = new ChipView(android, LuxChips.LetterBubble, ChipState.On);
        TextView letterText = new TextView(android) { Gravity = GravityFlags.Center };
        int box = android.Px(LuxChips.LetterBubble + 2 * ChipView.Reach(LuxChips.LetterBubble));

        frame.SetClipChildren(false);
        Typography.Apply(letterText, BUBBLE_LETTER);
        letterText.SetTextColor(Natives.Native(Palette.OnAccent));
        letterText.SetIncludeFontPadding(false);
        bubble.AddView(chip, new FrameLayout.LayoutParams(box, box));
        bubble.AddView(letterText, new FrameLayout.LayoutParams(box, box));
        // The body of the chip ends 16 dp before the column; its room for the pins and the glow passes over it
        frame.AddView(bubble, new FrameLayout.LayoutParams(box, box, GravityFlags.Top | GravityFlags.End)
        {
            RightMargin = android.Px(STRIP_WIDTH + BUBBLE_GAP - ChipView.Reach(LuxChips.LetterBubble)),
        });

        this._strip = new LetterStripView(android, this._present, (letter, centre) =>
        {
            // The bubble stands level with the letter, within the column
            letterText.Text = LetterJumps.LETTERS[letter].ToString();
            bubble.TranslationY = Math.Clamp(centre - box / 2f, 0, Math.Max(0, frame.Height - box));
            bubble.Visibility = ViewStates.Visible;
            this._jump(this._jumps[letter], false);
        }, letter =>
        {
            bubble.Visibility = ViewStates.Gone;
            this._jump(this._jumps[letter], true);
        }) { ContentDescription = this._description, Current = this._current };
        frame.AddView(this._strip, new FrameLayout.LayoutParams(android.Px(STRIP_WIDTH), ViewGroup.LayoutParams.MatchParent, GravityFlags.End));
        return frame;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The index shows, and the list leaves it its room so that the end of its rows stays free
    /// </summary>
    public bool Shown
    {
        set
        {
            this.IsVisible = value;
            this._list.Margin = new Thickness(0, 0, value ? STRIP_WIDTH : 0, 0);
        }
    }

    #endregion
}

/// <summary>
/// The column of Android of a <see cref="LetterIndexView"/>: the letters in equal parts of its height, the one under the
/// finger lit, or without a touch the current one, and the touches that move from one to another
/// </summary>
public sealed class LetterStripView : Android.Views.View
{
    #region Class fields

    /// <summary>
    /// Whether each letter has items
    /// </summary>
    private readonly bool[] _present;

    /// <summary>
    /// Takes a letter touched, by its index, with the height of its centre in pixels
    /// </summary>
    private readonly Action<int, float> _touched;

    /// <summary>
    /// Takes the letter a touch ends on, by its index
    /// </summary>
    private readonly Action<int> _released;

    /// <summary>
    /// The paint of the letters
    /// </summary>
    private readonly Paint _paint = new Paint(PaintFlags.AntiAlias) { TextAlign = Paint.Align.Center };

    /// <summary>
    /// The size of the letters in pixels
    /// </summary>
    private readonly float _textSize;

    /// <summary>
    /// The letter under the finger; -1 without a touch
    /// </summary>
    private int _letter = -1;

    /// <summary>
    /// The letter of the first row in view, lit without a touch; -1 for none
    /// </summary>
    private int _current = -1;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the column
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="present">Whether each letter has items, which the owner changes</param>
    /// <param name="touched">Takes a letter touched, by its index, with the height of its centre in pixels</param>
    /// <param name="released">Takes the letter a touch ends on, by its index</param>
    public LetterStripView(Context context, bool[] present, Action<int, float> touched, Action<int> released)
        : base(context)
    {
        this._present = present;
        this._touched = touched;
        this._released = released;
        // The letters are in type.index, smaller when the column is too short for them
        this._textSize = Android.Util.TypedValue.ApplyDimension(Android.Util.ComplexUnitType.Sp, (float)LuxType.Index.Size, context.Resources!.DisplayMetrics);
    }

    #endregion

    #region Public methods

    /// <inheritdoc />
    public override bool OnTouchEvent(MotionEvent? e)
    {
        MotionEventActions action = e!.ActionMasked;
        int letter;

        if ((action == MotionEventActions.Up || action == MotionEventActions.Cancel) && this._letter >= 0)
        {
            this._released(this._letter);
            this._letter = -1;
            this.Invalidate();
        }
        else if (action == MotionEventActions.Down || action == MotionEventActions.Move)
        {
            // The list does not take a drag that starts on the column
            this.Parent?.RequestDisallowInterceptTouchEvent(true);
            letter = LetterJumps.LetterAt(e.GetY(), this.Height);
            if (letter != this._letter)
            {
                this._letter = letter;
                this.PerformHapticFeedback(FeedbackConstants.ClockTick);
                this._touched(letter, (letter + 0.5f) * this.Height / LetterJumps.LETTERS.Length);
                this.Invalidate();
            }
        }
        return true;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnDraw(Canvas canvas)
    {
        float part = this.Height / (float)LetterJumps.LETTERS.Length;
        Android.Graphics.Color present = Natives.Native(Palette.Text2);
        Android.Graphics.Color absent = Natives.Native(Palette.Text2.Faded((float)DisabledFade.OPACITY));
        Android.Graphics.Color lit = Natives.Native(Palette.Accent);
        float baseline;

        this._paint.TextSize = Math.Min(this._textSize, part * 0.9f);
        for (int letter = 0; letter < LetterJumps.LETTERS.Length; letter++)
        {
            // The letter under the finger, or without a touch the one of the first row in view
            bool active = letter == (this._letter >= 0 ? this._letter : this._current);
            this._paint.SetTypeface(LuxFonts.Get(LuxType.Index.Family, active ? LuxType.Index.ActiveWeight ?? LuxType.Index.Weight : LuxType.Index.Weight));
            this._paint.Color = active ? lit : this._present[letter] ? present : absent;
            // From the centre of a part to the baseline of its letter
            baseline = -(this._paint.Ascent() + this._paint.Descent()) / 2;
            canvas.DrawText(LetterJumps.LETTERS, letter, letter + 1, this.Width / 2f, (letter + 0.5f) * part + baseline, this._paint);
        }
    }

    #endregion

    #region Properties

    /// <summary>
    /// The letter of the first row in view, by its index in <see cref="LetterJumps.LETTERS"/>, lit without a touch; -1
    /// for none
    /// </summary>
    public int Current
    {
        set
        {
            if (this._current == value)
                return;
            this._current = value;
            this.Invalidate();
        }
    }

    #endregion
}
