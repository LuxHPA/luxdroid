using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using LuxDroid.Core;
using Paint = Android.Graphics.Paint;

namespace LuxDroid.Pages.Music;

/// <summary>
/// The strip of the initial letters at the right of a list of the library, <c>#</c> and A to Z, a letter without items
/// dimmed: a tap or a drag on a letter shows it in a bubble beside the finger and jumps to where the letter starts,
/// while the finger moves to the rows already read and once it lifts to any. Only the strip takes the touches; the room
/// of the bubble lets them through to the list.
/// </summary>
public sealed class LetterIndexView : NativeView
{
    #region Constants

    /// <summary>
    /// The width of the strip in dp, which the rows of the list leave to it
    /// </summary>
    public const int STRIP_WIDTH = 28;

    /// <summary>
    /// The side of the bubble in dp
    /// </summary>
    private const int BUBBLE_SIZE = 64;

    /// <summary>
    /// The room between the bubble and the strip in dp
    /// </summary>
    private const int BUBBLE_GAP = 16;

    #endregion

    #region Class fields

    /// <summary>
    /// The description of the strip, for TalkBack
    /// </summary>
    private readonly string _description;

    /// <summary>
    /// Jumps to the index in the list of a row: while the finger moves, or once it lifts
    /// </summary>
    private readonly Action<int, bool> _jump;

    /// <summary>
    /// Whether each letter of <see cref="LetterJumps.LETTERS"/> has items, which the strip draws
    /// </summary>
    private readonly bool[] _present = new bool[LetterJumps.LETTERS.Length];

    /// <summary>
    /// The index in the list each letter of <see cref="LetterJumps.LETTERS"/> jumps to
    /// </summary>
    private int[] _jumps = Array.Empty<int>();

    /// <summary>
    /// The strip of Android, once built
    /// </summary>
    private LetterStripView? _strip;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the strip, hidden until it has letters
    /// </summary>
    /// <param name="description">The description of the strip, for TalkBack</param>
    /// <param name="jump">Jumps to the index in the list of the row where a letter starts, with whether the finger
    /// lifted on the letter</param>
    public LetterIndexView(string description, Action<int, bool> jump)
    {
        this._description = description;
        this._jump = jump;
        this.HorizontalOptions = LayoutOptions.End;
        this.WidthRequest = BUBBLE_SIZE + BUBBLE_GAP + STRIP_WIDTH;
        this.IsVisible = false;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Shows the letters that have items, the others dimmed, and jumps from each letter to where
    /// <see cref="LetterJumps"/> places it
    /// </summary>
    /// <param name="letters">The letters with items and the index of the first item of each, in the order of the list;
    /// not empty</param>
    public void Show(IReadOnlyList<LetterOffset> letters)
    {
        this._jumps = LetterJumps.Of(letters);
        for (int letter = 0; letter < this._present.Length; letter++)
        {
            this._present[letter] = false;
            foreach (LetterOffset known in letters)
            {
                if (known.Letter == LetterJumps.LETTERS[letter])
                    this._present[letter] = true;
            }
        }
        this._strip?.Invalidate();
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Context android = context.Context!;
        FrameLayout frame = new FrameLayout(android);
        TextView bubble = new TextView(android) { Gravity = GravityFlags.Center, Visibility = ViewStates.Gone, Typeface = Natives.Medium };
        GradientDrawable round = new GradientDrawable();
        int bubbleSize = android.Px(BUBBLE_SIZE);

        round.SetShape(ShapeType.Oval);
        round.SetColor(Natives.Native(Palette.Primary));
        bubble.Background = round;
        bubble.SetTextColor(Natives.Native(Palette.OnPrimary));
        bubble.SetTextSize(Android.Util.ComplexUnitType.Sp, 32);
        frame.AddView(bubble, new FrameLayout.LayoutParams(bubbleSize, bubbleSize, GravityFlags.Top | GravityFlags.Start));

        this._strip = new LetterStripView(android, this._present, (letter, centre) =>
        {
            // The bubble stands level with the letter, within the strip
            bubble.Text = LetterJumps.LETTERS[letter].ToString();
            bubble.TranslationY = Math.Clamp(centre - bubbleSize / 2f, 0, Math.Max(0, frame.Height - bubbleSize));
            bubble.Visibility = ViewStates.Visible;
            this._jump(this._jumps[letter], false);
        }, letter =>
        {
            bubble.Visibility = ViewStates.Gone;
            this._jump(this._jumps[letter], true);
        }) { ContentDescription = this._description };
        frame.AddView(this._strip, new FrameLayout.LayoutParams(android.Px(STRIP_WIDTH), ViewGroup.LayoutParams.MatchParent, GravityFlags.End));
        return frame;
    }

    #endregion
}

/// <summary>
/// The strip of Android of a <see cref="LetterIndexView"/>: the letters in equal parts of its height, and the touches
/// that move from one to another
/// </summary>
public sealed class LetterStripView : Android.Views.View
{
    #region Constants

    /// <summary>
    /// The size of the letters in sp, smaller when the strip is too short for them
    /// </summary>
    private const float TEXT_SIZE = 11;

    #endregion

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

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the strip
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
        this._textSize = Android.Util.TypedValue.ApplyDimension(Android.Util.ComplexUnitType.Sp, TEXT_SIZE, context.Resources!.DisplayMetrics);
        this._paint.SetTypeface(Natives.Medium);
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
        }
        else if (action == MotionEventActions.Down || action == MotionEventActions.Move)
        {
            // The list does not take a drag that starts on the strip
            this.Parent?.RequestDisallowInterceptTouchEvent(true);
            letter = LetterJumps.LetterAt(e.GetY(), this.Height);
            if (letter != this._letter)
            {
                this._letter = letter;
                this.PerformHapticFeedback(FeedbackConstants.ClockTick);
                this._touched(letter, (letter + 0.5f) * this.Height / LetterJumps.LETTERS.Length);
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
        Android.Graphics.Color present = Natives.Native(Palette.OnSurfaceVariant);
        Android.Graphics.Color absent = Natives.Native(Palette.Outline);
        float baseline;

        this._paint.TextSize = Math.Min(this._textSize, part * 0.9f);
        // From the centre of a part to the baseline of its letter
        baseline = -(this._paint.Ascent() + this._paint.Descent()) / 2;
        for (int letter = 0; letter < LetterJumps.LETTERS.Length; letter++)
        {
            this._paint.Color = this._present[letter] ? present : absent;
            canvas.DrawText(LetterJumps.LETTERS, letter, letter + 1, this.Width / 2f, (letter + 0.5f) * part + baseline, this._paint);
        }
    }

    #endregion
}
