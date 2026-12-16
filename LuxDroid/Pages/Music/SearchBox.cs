using Android.Content;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using LuxDroid.Design;
using LuxHPA.Design.Tokens;
using LuxHPA.Design.Icons;

namespace LuxDroid.Pages.Music;

/// <summary>
/// The search bar, a pill in <c>surface.2</c>: the magnifier, the box and the cross that empties it while it has text. The search
/// starts after a short pause in the typing, or at once with the key of the keyboard.
/// </summary>
public sealed class SearchBox : NativeView
{
    #region Static fields

    /// <summary>
    /// The pause in the typing after which the search starts
    /// </summary>
    private static readonly TimeSpan s_pause = TimeSpan.FromMilliseconds(400);

    #endregion

    #region Class fields

    /// <summary>
    /// Runs the search, or goes back to the list without it when the box is empty
    /// </summary>
    private readonly Action _search;

    /// <summary>
    /// The text of the empty box
    /// </summary>
    private readonly string _placeholder;

    /// <summary>
    /// The text in the box
    /// </summary>
    private string _text = string.Empty;

    /// <summary>
    /// Stops the pause after the last key typed
    /// </summary>
    private CancellationTokenSource _typing = new CancellationTokenSource();

    /// <summary>
    /// The box of Android, once built
    /// </summary>
    private EditText? _box;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the bar
    /// </summary>
    /// <param name="placeholder">The text of the empty box</param>
    /// <param name="search">Runs the search, or goes back to the list without it when the box is empty</param>
    public SearchBox(string placeholder, Action search)
    {
        this._placeholder = placeholder;
        this._search = search;
        this.HeightRequest = 56;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Context android = context.Context!;
        WideRow row = new WideRow(android);
        GradientDrawable fill = new GradientDrawable();
        ImageView magnifier = new ImageView(android);
        EditText box = new EditText(android) { Hint = this._placeholder, Background = null, ImeOptions = ImeAction.Search };
        Android.Widget.ImageButton clear = android.IconButton(LuxIcons.Clear, () => box.Text = string.Empty);

        fill.SetCornerRadius(android.Px(28));
        fill.SetColor(Natives.Native(Palette.Surface2));
        row.Background = fill;
        row.SetPadding(android.Px(16), 0, android.Px(4), 0);
        magnifier.Show(LuxIcons.Search, Palette.Text2);
        row.AddView(magnifier, new LinearLayout.LayoutParams(android.Px(24), android.Px(24)) { MarginEnd = android.Px(8) });

        box.SetSingleLine(true);
        Typography.Apply(box, LuxType.Title);
        box.SetTextColor(Natives.Native(Palette.Text1));
        box.SetHintTextColor(Natives.Native(Palette.Text2));
        box.SetPadding(0, 0, 0, 0);
        box.Text = this._text;
        box.AfterTextChanged += async (_, _) =>
        {
            CancellationToken token;

            this._text = box.Text ?? string.Empty;
            clear.Visibility = box.HasFocus && !string.IsNullOrEmpty(this._text) ? ViewStates.Visible : ViewStates.Gone;
            this._typing.Cancel();
            this._typing = new CancellationTokenSource();
            token = this._typing.Token;
            try
            {
                await Task.Delay(s_pause, token);
            }
            catch (TaskCanceledException)
            {
                return;
            }
            this._search();
        };
        box.EditorAction += (_, action) =>
        {
            this._typing.Cancel();
            ((InputMethodManager)android.GetSystemService(Context.InputMethodService)!).HideSoftInputFromWindow(box.WindowToken, HideSoftInputFlags.None);
            this._search();
            action.Handled = true;
        };
        box.FocusChange += (_, _) => clear.Visibility = box.HasFocus && !string.IsNullOrEmpty(this._text) ? ViewStates.Visible : ViewStates.Gone;
        row.AddView(box, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));

        clear.Visibility = ViewStates.Gone;
        row.AddView(clear, new LinearLayout.LayoutParams(android.Px(48), android.Px(48)));

        this._box = box;
        return row;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The text in the box
    /// </summary>
    public string Text
    {
        get { return this._text; }
        set
        {
            this._text = value;
            if (this._box is not null)
                this._box.Text = value;
        }
    }

    #endregion
}
