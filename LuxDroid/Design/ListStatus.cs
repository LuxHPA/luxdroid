// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// The state of a list or of a page while it has nothing to show. Loading: the loading thread across the top. Empty:
/// the empty state, a thread of <c>line</c> that reaches an idle chip outlined in <c>text.2</c> from which no light
/// leaves, and the tapered title under it.
/// Failed: the same with a dead chip, the message, the cause when there is one, and «Riprova»; a failure the user
/// resolves outside the app tells it in <c>type.body</c>, without a button. The empty state stands at the left, a little
/// above the middle of the height it is given.
/// </summary>
public sealed class ListStatus : NativeView
{
    #region Constants

    /// <summary>
    /// The length of the thread that reaches the chip
    /// </summary>
    private const double THREAD_LENGTH = 150;

    /// <summary>
    /// The distance from the body of the chip to the text
    /// </summary>
    private const double TITLE_GAP = 32;

    /// <summary>
    /// The room under the empty state, which lifts it above the middle of its height
    /// </summary>
    private const double BOTTOM_ROOM = 34;

    #endregion

    #region Class fields

    /// <summary>
    /// «Riprova»; null for a failure the user resolves outside the app
    /// </summary>
    private readonly Button? _retry;

    /// <summary>
    /// Something is being read
    /// </summary>
    private bool _loading = true;

    /// <summary>
    /// The text of the empty state, or the failure; null for none
    /// </summary>
    private string? _message;

    /// <summary>
    /// The cause of the failure; null for none
    /// </summary>
    private string? _cause;

    /// <summary>
    /// The state tells a failure, with «Riprova»
    /// </summary>
    private bool _failed;

    /// <summary>
    /// The loading thread of Android, once built
    /// </summary>
    private LoadingThreadView? _thread;

    /// <summary>
    /// The empty state of Android, once built
    /// </summary>
    private LinearLayout? _empty;

    /// <summary>
    /// The chip of the empty state, once built
    /// </summary>
    private ChipView? _chip;

    /// <summary>
    /// The title of the empty state, or the message of a failure resolved outside the app, once built
    /// </summary>
    private Android.Views.View? _title;

    /// <summary>
    /// The cause of the failure, once built
    /// </summary>
    private TextView? _causeText;

    /// <summary>
    /// «Riprova» of Android, once built
    /// </summary>
    private Android.Views.View? _retryView;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the state, loading
    /// </summary>
    /// <param name="retryText">The text of «Riprova»</param>
    /// <param name="retry">What «Riprova» does</param>
    public ListStatus(string retryText, Action retry)
    {
        this._retry = new Button(retryText) { Icon = LuxIcons.Retry };
        this._retry.Clicked += (_, _) => retry();
    }

    /// <summary>
    /// Creates the state of a failure the user resolves outside the app, on a page without the frame: 16 from the sides
    /// of the room
    /// </summary>
    /// <param name="failure">The failure, with what resolves it</param>
    public ListStatus(string failure)
    {
        this.Margin = new Thickness(LuxSpace.Space16, 0);
        this._loading = false;
        this._message = failure;
        this._failed = true;
    }

    /// <summary>
    /// Creates the empty state without text: the thread and the idle chip alone, as the detail pane with nothing
    /// chosen
    /// </summary>
    public ListStatus()
    {
        this._loading = false;
        this._message = string.Empty;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Context android = context.Context!;
        FrameLayout status = new FrameLayout(android);
        WideLayout empty = new WideLayout(android, Orientation.Vertical);
        LinearLayout mark = new LinearLayout(android) { Orientation = Orientation.Horizontal };
        Android.Views.View line = new Android.Views.View(android);
        double reach = ChipView.Reach(LuxChips.State);

        this._thread = new LoadingThreadView(android, Palette.Accent, Palette.Rule, glow: true);
        status.AddView(this._thread, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, GravityFlags.Top));

        mark.SetGravity(GravityFlags.CenterVertical);
        line.SetBackgroundColor(Natives.Native(Palette.Line));
        mark.AddView(line, new LinearLayout.LayoutParams(android.Px(THREAD_LENGTH), android.Px(LuxShape.StrokeHair)));
        this._chip = new ChipView(android, LuxChips.State, ChipState.Idle) { Outline = Palette.Text2 };
        mark.AddView(this._chip, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { MarginStart = android.Px(LuxSpace.Space4 - reach) });
        empty.AddView(mark);

        if (this._retry is null)
        {
            TextView message = new TextView(android);
            Typography.Apply(message, LuxType.Body);
            message.SetTextColor(Natives.Native(Palette.Text1));
            this._title = message;
        }
        else
        {
            this._title = new TaperTitleView(android, LuxType.DisplaySm);
        }
        empty.AddView(this._title, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = android.Px(TITLE_GAP - reach) });

        this._causeText = new TextView(android);
        Typography.Apply(this._causeText, LuxType.Secondary);
        this._causeText.SetTextColor(Natives.Native(Palette.Text2));
        empty.AddView(this._causeText, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { TopMargin = android.Px(LuxSpace.Space4) });

        if (this._retry is not null)
        {
            this._retryView = this._retry.Native(android);
            empty.AddView(this._retryView, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { TopMargin = android.Px(LuxSpace.Space24), MarginStart = -android.Px(Button.RING_ROOM) });
        }

        status.AddView(empty, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, GravityFlags.CenterVertical)
        {
            BottomMargin = android.Px(BOTTOM_ROOM),
        });
        this._empty = empty;
        this.Show();
        return status;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the state, once built: the page shows the state only while it has something to show
    /// </summary>
    private void Show()
    {
        this.IsVisible = this._loading || this._message is not null;
        if (this._empty is null)
            return;

        this._thread!.Visibility = this._loading ? ViewStates.Visible : ViewStates.Gone;
        this._empty.Visibility = this._message is null ? ViewStates.Gone : ViewStates.Visible;
        this._chip!.State = this._failed ? ChipState.Dead : ChipState.Idle;
        if (this._title is TaperTitleView title)
            title.Title = this._message ?? string.Empty;
        else
            ((TextView)this._title!).Text = this._message;
        this._title.Visibility = string.IsNullOrEmpty(this._message) ? ViewStates.Gone : ViewStates.Visible;
        this._causeText!.Text = this._cause;
        this._causeText.Visibility = this._failed && this._cause is not null ? ViewStates.Visible : ViewStates.Gone;
        if (this._retryView is not null)
            this._retryView.Visibility = this._failed ? ViewStates.Visible : ViewStates.Gone;
    }

    #endregion

    #region Properties

    /// <summary>
    /// Something is being read: the loading thread shows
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
    /// The text of the empty state, or the failure; null for none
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
    /// Whether the message tells a failure, with its cause and «Riprova»
    /// </summary>
    public bool Retry
    {
        set
        {
            this._failed = value;
            this.Show();
        }
    }

    /// <summary>
    /// The cause of the failure, under its message; null for none
    /// </summary>
    public string? Cause
    {
        set
        {
            this._cause = value;
            this.Show();
        }
    }

    #endregion
}
