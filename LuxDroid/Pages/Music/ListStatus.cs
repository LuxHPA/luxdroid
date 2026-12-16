using Android.Views;
using Android.Widget;
using ProgressBar = Android.Widget.ProgressBar;
using LuxDroid.Design;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Pages.Music;

/// <summary>
/// The state of a list while it has no rows: the wheel while the first page is read, then the empty text or the
/// failure, with Riprova after a failure, built only then
/// </summary>
public sealed class ListStatus : NativeView
{
    #region Class fields

    /// <summary>
    /// The text of Riprova
    /// </summary>
    private readonly string _retryText;

    /// <summary>
    /// What Riprova does
    /// </summary>
    private readonly Action _retry;

    /// <summary>
    /// The first page is being read
    /// </summary>
    private bool _loading = true;

    /// <summary>
    /// The empty text or the failure; null for none
    /// </summary>
    private string? _message;

    /// <summary>
    /// Riprova shows
    /// </summary>
    private bool _retryShown;

    /// <summary>
    /// The wheel of Android, once built
    /// </summary>
    private ProgressBar? _wheel;

    /// <summary>
    /// The text of Android, once built
    /// </summary>
    private TextView? _text;

    /// <summary>
    /// Riprova of Android, built the first time it shows
    /// </summary>
    private Google.Android.Material.Button.MaterialButton? _button;

    /// <summary>
    /// The state of Android, once built
    /// </summary>
    private LinearLayout? _status;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the state, with the wheel
    /// </summary>
    /// <param name="retryText">The text of Riprova</param>
    /// <param name="retry">What Riprova does</param>
    public ListStatus(string retryText, Action retry)
    {
        this._retryText = retryText;
        this._retry = retry;
        this.VerticalOptions = LayoutOptions.Start;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Android.Content.Context android = context.Context!;
        LinearLayout status = new LinearLayout(android) { Orientation = Orientation.Vertical };
        int margin = android.Px(24);

        this._wheel = new ProgressBar(android) { Indeterminate = true };
        this._wheel.IndeterminateTintList = Android.Content.Res.ColorStateList.ValueOf(Natives.Native(Palette.Accent));
        status.AddView(this._wheel, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
        {
            Gravity = GravityFlags.CenterHorizontal,
            TopMargin = margin,
            BottomMargin = margin,
        });

        this._text = new TextView(android);
        Typography.Apply(this._text, LuxType.Body);
        this._text.SetTextColor(Natives.Native(Palette.Text2));
        this._text.SetPadding(android.Px(16), android.Px(16), android.Px(16), android.Px(16));
        status.AddView(this._text);

        this._status = status;
        this._button = null;
        this.Show();
        return status;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the state, once built
    /// </summary>
    private void Show()
    {
        Android.Content.Context android;

        if (this._status is null)
            return;

        this._wheel!.Visibility = this._loading ? ViewStates.Visible : ViewStates.Gone;
        this._text!.Text = this._message;
        this._text.Visibility = this._message is null ? ViewStates.Gone : ViewStates.Visible;
        if (this._retryShown && this._button is null)
        {
            android = this._status.Context!;
            this._button = new Google.Android.Material.Button.MaterialButton(android) { Text = this._retryText };
            this._button.SetPadding(android.Px(24), 0, android.Px(24), 0);
            Typography.ApplyFamily(this._button, LuxType.BodyStrong.Weight);
            LuxStates.Control(this._button);
            this._button.Click += (_, _) => this._retry();
            this._status.AddView(this._button, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, android.Px(40)) { MarginStart = android.Px(16) });
        }
        if (this._button is not null)
            this._button.Visibility = this._retryShown ? ViewStates.Visible : ViewStates.Gone;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The first page is being read: the wheel shows
    /// </summary>
    public bool Loading
    {
        get { return this._loading; }
        set
        {
            this._loading = value;
            this.Show();
        }
    }

    /// <summary>
    /// The empty text or the failure; null for none
    /// </summary>
    public string? Message
    {
        set
        {
            this._message = value;
            this.Show();
        }
    }

    /// <summary>
    /// Riprova shows
    /// </summary>
    public bool Retry
    {
        set
        {
            this._retryShown = value;
            this.Show();
        }
    }

    #endregion
}
