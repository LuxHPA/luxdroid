// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;
using LuxDroid.Localization;
using Microsoft.Extensions.Localization;
using Paint = Android.Graphics.Paint;

namespace LuxDroid.Design;

/// <summary>
/// A row of a list, as wide as the list. A media row is 64 dp tall: the cover of 48 dp, the title in
/// <c>type.body-strong</c> and the subtitle in <c>type.secondary</c>, then at the end the datum in <c>type.mono</c> and
/// one control: «…» for a row with actions, the bin before it in an editable list, or the arrow of a row that opens a
/// page without actions. The icon of the last control lines up with the end of the content. A track row is 50 dp tall: the number in <c>type.mono</c> in a column of 20 dp aligned to the
/// right, the title in <c>type.body</c>, then the same end. The row that plays has its title heavier and a thread of
/// light under it, from the text to the end; a track row shows the mark chip in place of its number. A row already
/// played has its title in <c>type.body</c> and <c>text.2</c>. Given the time played, the row that plays shows it
/// before its duration, as «1:42 / 3:47», in <c>text.1</c> on a track row, moving on while the window of the row shows.
/// The chosen row of a master, whose page stands in the detail, has the thread of light alone. A heading shows only
/// its label, 16 dp under the row before and 4 dp over the next. Texts stay on one line; the title and the subtitle that
/// do not fit scroll while the row plays, and are cut with «…» otherwise.
/// </summary>
public sealed class MediaRowView : FrameLayout
{
    #region Constants

    /// <summary>
    /// The room between the lead, the texts and the end of the row
    /// </summary>
    private const double GAP = 14;

    /// <summary>
    /// The width of the column of the number of a track row
    /// </summary>
    private const double NUMBER_WIDTH = 20;

    /// <summary>
    /// How far right of the middle of its touch area the icon of «…» stands, so that it lines up with the content edge
    /// while the touch area stays in the row
    /// </summary>
    private const double MORE_SHIFT = 10;

    /// <summary>
    /// The distance of the light of a media row from its bottom
    /// </summary>
    private const double LIGHT_RISE = 4;

    /// <summary>
    /// The share of the light at full strength before it fades out at the end
    /// </summary>
    private const float LIGHT_SOLID = 0.7f;

    /// <summary>
    /// The time between two readings of the time played, in milliseconds
    /// </summary>
    private const long ELAPSED_TICK = 500;

    /// <summary>
    /// The title of a track row: <c>type.body</c>, 600 while it plays
    /// </summary>
    private static readonly LuxTypeStyle TRACK_TITLE = LuxType.Body with { ActiveWeight = 600 };

    #endregion

    #region Class fields

    /// <summary>
    /// The row, hidden for a heading
    /// </summary>
    private readonly WideLayout _row;

    /// <summary>
    /// The cover of a media row
    /// </summary>
    private readonly CoverView _cover;

    /// <summary>
    /// The column of the number of a track row
    /// </summary>
    private readonly FrameLayout _lead;

    /// <summary>
    /// The number of a track row
    /// </summary>
    private readonly TextView _number;

    /// <summary>
    /// The mark of the track row that plays
    /// </summary>
    private readonly ChipView _mark;

    /// <summary>
    /// The title
    /// </summary>
    private readonly TextView _title;

    /// <summary>
    /// The line under the title
    /// </summary>
    private readonly TextView _subtitle;

    /// <summary>
    /// The datum at the end
    /// </summary>
    private readonly TextView _datum;

    /// <summary>
    /// The arrow of a row that opens a page
    /// </summary>
    private readonly ImageView _chevron;

    /// <summary>
    /// The bin of a row of an editable list
    /// </summary>
    private readonly Android.Widget.ImageButton _remove;

    /// <summary>
    /// «…»
    /// </summary>
    private readonly Android.Widget.ImageButton _more;

    /// <summary>
    /// The label of a heading
    /// </summary>
    private readonly TextView _heading;

    /// <summary>
    /// The paint of the light under the row that plays
    /// </summary>
    private readonly Paint _light;

    /// <summary>
    /// Shows the time played again while the row is on the screen
    /// </summary>
    private readonly Java.Lang.Runnable _tick;

    /// <summary>
    /// What a tap on the row does
    /// </summary>
    private Action? _tapped;

    /// <summary>
    /// The duration at the end; null for none
    /// </summary>
    private string? _total;

    /// <summary>
    /// Reads the time played of the row that plays; null for a row without it
    /// </summary>
    private Func<string>? _elapsed;

    /// <summary>
    /// What the bin does; null for a row without it
    /// </summary>
    private Action? _removed;

    /// <summary>
    /// What «…» does; null for a row without it
    /// </summary>
    private Action? _moreTapped;

    /// <summary>
    /// The row is a track row
    /// </summary>
    private bool _track;

    /// <summary>
    /// The row plays
    /// </summary>
    private bool _current;

    /// <summary>
    /// The row is the chosen one of a master
    /// </summary>
    private bool _chosen;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the row
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="covers">Where the covers come from</param>
    /// <param name="coverSide">The side in dp asked of <paramref name="covers"/> for the cover</param>
    public MediaRowView(Context context, ICoverSource covers, double coverSide)
        : base(context)
    {
        LinearLayout texts = new LinearLayout(context) { Orientation = Orientation.Vertical };
        IStringLocalizer<AppTexts> names = IPlatformApplication.Current!.Services.GetRequiredService<IStringLocalizer<AppTexts>>();
        int gap = context.Px(GAP);
        double markReach = ChipView.Reach(LuxChips.Mark);

        this.SetWillNotDraw(false);
        LuxPaint.Glowing(this);
        this._tick = new Java.Lang.Runnable(() =>
        {
            if (this._elapsed is null || this.WindowVisibility != ViewStates.Visible)
                return;
            this.ShowDatum();
            this.PostDelayed(this._tick!, ELAPSED_TICK);
        });
        this._light = LuxPaint.Thread(context, Palette.Accent);
        this._light.StrokeCap = Paint.Cap.Butt;

        this._row = new WideLayout(context) { Clickable = true };
        LuxStates.Row(this._row);
        this._row.Click += (_, _) => this._tapped?.Invoke();

        this._cover = new CoverView(context, covers, coverSide);
        this._row.AddView(this._cover, new LinearLayout.LayoutParams(context.Px(LuxSizes.RowMediaImage), context.Px(LuxSizes.RowMediaImage)) { MarginEnd = gap });

        this._lead = new FrameLayout(context);
        this._lead.SetClipChildren(false);
        this._number = context.Text(LuxType.Mono);
        this._number.Gravity = GravityFlags.End | GravityFlags.CenterVertical;
        this._number.SetTextColor(Natives.Native(Palette.Text2));
        this._lead.AddView(this._number, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, GravityFlags.CenterVertical));
        // The mark keeps the room of its pins and glow around its body, which overflows the column
        this._mark = new ChipView(context, LuxChips.Mark, ChipState.On) { Visibility = ViewStates.Gone };
        this._lead.AddView(this._mark, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent, GravityFlags.Center)
        {
            LeftMargin = -context.Px(markReach),
            RightMargin = -context.Px(markReach),
            TopMargin = -context.Px(markReach),
            BottomMargin = -context.Px(markReach),
        });
        this._row.SetClipChildren(false);
        this._row.SetClipToPadding(false);
        this._row.AddView(this._lead, new LinearLayout.LayoutParams(context.Px(NUMBER_WIDTH), ViewGroup.LayoutParams.WrapContent) { MarginEnd = gap });

        this._title = context.RowText(LuxType.BodyStrong);
        this._subtitle = context.RowText(LuxType.Secondary);
        this._subtitle.SetTextColor(Natives.Native(Palette.Text2));
        texts.AddView(this._title);
        texts.AddView(this._subtitle);
        this._row.AddView(texts, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));

        this._datum = context.Text(LuxType.Mono);
        this._datum.SetTextColor(Natives.Native(Palette.Text2));
        this._row.AddView(this._datum, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { MarginStart = gap });

        this._chevron = new ImageView(context);
        this._chevron.Show(LuxIcons.OpensPage, Palette.Text2);
        this._row.AddView(this._chevron, new LinearLayout.LayoutParams(context.Px(LuxSizes.IconSmall), context.Px(LuxSizes.IconSmall)) { MarginStart = gap });

        this._remove = context.IconButton(LuxIcons.Delete, names["player.remove"], () => this._removed?.Invoke());
        this._row.AddView(this._remove, new LinearLayout.LayoutParams(context.Px(LuxSizes.TouchMin), context.Px(LuxSizes.TouchMin)));
        this._more = context.IconButton(LuxIcons.More, names["player.more"], () => this._moreTapped?.Invoke());
        this._more.SetPadding(this._more.PaddingLeft + context.Px(MORE_SHIFT), this._more.PaddingTop, this._more.PaddingRight - context.Px(MORE_SHIFT), this._more.PaddingBottom);
        this._row.AddView(this._more, new LinearLayout.LayoutParams(context.Px(LuxSizes.TouchMin), context.Px(LuxSizes.TouchMin)));

        this._heading = context.Text(LuxType.Label);
        this._heading.SetTextColor(Natives.Native(Palette.Text2));
        this._heading.SetPadding(0, context.Px(LuxSpace.Space16), 0, context.Px(LuxSpace.Space4));

        this.AddView(this._row, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        this.AddView(this._heading, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        this.Track = false;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Shows a heading in place of the row
    /// </summary>
    /// <param name="label">The label</param>
    public void ShowHeading(string label)
    {
        this._heading.Text = label;
        this._heading.Visibility = ViewStates.Visible;
        this._row.Visibility = ViewStates.Gone;
        this._current = false;
        this._chosen = false;
        this._elapsed = null;
        this.RemoveCallbacks(this._tick);
        this.Invalidate();
    }

    /// <summary>
    /// Shows the row, in place of a heading
    /// </summary>
    /// <param name="title">The title</param>
    /// <param name="subtitle">The line under the title; null for none</param>
    /// <param name="datum">The datum at the end, as the duration; null for none</param>
    /// <param name="opens">The row opens a page: it shows the arrow, without «…» and the bin, which
    /// <see cref="More"/> and <see cref="Removed"/> set before</param>
    /// <param name="current">The row plays</param>
    /// <param name="played">The row was already played</param>
    /// <param name="chosen">The row is the chosen one of a master</param>
    /// <param name="elapsed">Reads the time played, shown before the datum while the row plays; null for none</param>
    public void ShowRow(string title, string? subtitle, string? datum, bool opens, bool current, bool played, bool chosen, Func<string>? elapsed)
    {
        Context context = this.Context!;
        int reach = context.Px(PageHeader.REACH);
        int shift = this._moreTapped is null ? reach : 0;

        this._heading.Visibility = ViewStates.Gone;
        this._row.Visibility = ViewStates.Visible;
        this._current = current;
        this._chosen = chosen;
        this._title.Text = title;
        Typography.Apply(this._title, played ? LuxType.Body : this._track ? TRACK_TITLE : LuxType.BodyStrong, current);
        this._title.SetTextColor(Natives.Native(played ? Palette.Text2 : Palette.Text1));
        this._subtitle.Text = subtitle;
        this._subtitle.Visibility = string.IsNullOrEmpty(subtitle) ? ViewStates.Gone : ViewStates.Visible;
        this._title.Scrolls(current);
        this._subtitle.Scrolls(current);
        this._total = datum;
        this._elapsed = datum is null || !current ? null : elapsed;
        this.ShowDatum();
        this._datum.Visibility = datum is null ? ViewStates.Gone : ViewStates.Visible;
        this.RemoveCallbacks(this._tick);
        if (this._elapsed is not null)
            this.PostDelayed(this._tick, ELAPSED_TICK);
        // Without «…» the bin is the end control: its icon moves to the end of its touch area, as the bin of a sheet title
        this._remove.SetPadding(reach + shift, reach, reach - shift, reach);
        // The arrow is the end control of a row that opens a page and has no other one
        this._chevron.Visibility = opens && this._moreTapped is null && this._removed is null ? ViewStates.Visible : ViewStates.Gone;
        this._number.Visibility = current ? ViewStates.Invisible : ViewStates.Visible;
        this._mark.Visibility = this._track && current ? ViewStates.Visible : ViewStates.Gone;
        this._row.SetMinimumHeight(context.Px(this._track ? LuxSizes.RowTrack : LuxSizes.RowMedia));
        this.Invalidate();
    }

    /// <summary>
    /// Shows the image of <paramref name="key"/> in the cover of a media row, or its placeholder
    /// </summary>
    /// <param name="key">The key of the image; null for none</param>
    /// <param name="icon">The icon of the placeholder</param>
    /// <param name="person">The image is of a person, a squircle</param>
    public void ShowCover(string? key, LuxIcon icon, bool person)
    {
        this._cover.Person = person;
        this._cover.Show(key, icon);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows the datum at the end: the duration, after the time played while there is one, in <c>text.1</c> on a track
    /// row
    /// </summary>
    private void ShowDatum()
    {
        string elapsed;
        Android.Text.SpannableString text;

        if (this._elapsed is null)
        {
            this._datum.Text = this._total;
            return;
        }

        elapsed = this._elapsed();
        text = new Android.Text.SpannableString($"{elapsed} / {this._total}");
        if (this._track)
            text.SetSpan(new Android.Text.Style.ForegroundColorSpan(Natives.Native(Palette.Text1)), 0, elapsed.Length, Android.Text.SpanTypes.ExclusiveExclusive);
        this._datum.TextFormatted = text;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnWindowVisibilityChanged(ViewStates visibility)
    {
        base.OnWindowVisibilityChanged(visibility);
        // The time played moves on while the window shows, from the attachment of the row on
        this.RemoveCallbacks(this._tick);
        if (visibility == ViewStates.Visible && this._elapsed is not null)
            this.Post(this._tick);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromWindow()
    {
        this.RemoveCallbacks(this._tick);
        base.OnDetachedFromWindow();
    }

    /// <inheritdoc />
    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        // The row takes the whole width it is offered, so the controls stand at the end
        if (MeasureSpec.GetMode(widthMeasureSpec) == MeasureSpecMode.AtMost)
            widthMeasureSpec = MeasureSpec.MakeMeasureSpec(MeasureSpec.GetSize(widthMeasureSpec), MeasureSpecMode.Exactly);
        base.OnMeasure(widthMeasureSpec, heightMeasureSpec);
    }

    /// <inheritdoc />
    protected override void DispatchDraw(Canvas canvas)
    {
        Context context = this.Context!;
        float from;
        float y;

        base.DispatchDraw(canvas);
        if (!this._current && !this._chosen)
            return;

        from = context.Px((this._track ? NUMBER_WIDTH : LuxSizes.RowMediaImage) + GAP);
        y = this.Height - this._light.StrokeWidth / 2f - (this._track ? 0 : context.Px(LIGHT_RISE));
        this._light.SetShader(new LinearGradient(from, 0, this.Width, 0,
            [Natives.Native(Palette.Accent), Natives.Native(Palette.Accent), Android.Graphics.Color.Transparent], [0f, LIGHT_SOLID, 1f], Shader.TileMode.Clamp!));
        LuxPaint.DrawGlowing(context, this._light, paint => canvas.DrawLine(from, y, this.Width, y, paint));
    }

    #endregion

    #region Properties

    /// <summary>
    /// The row is a track row, with the number in place of the cover; false for a media row
    /// </summary>
    public bool Track
    {
        set
        {
            this._track = value;
            this._cover.Visibility = value ? ViewStates.Gone : ViewStates.Visible;
            this._lead.Visibility = value ? ViewStates.Visible : ViewStates.Gone;
        }
    }

    /// <summary>
    /// The media row shows a cover; false for a media row without an image
    /// </summary>
    public bool CoverShown
    {
        set { this._cover.Visibility = value && !this._track ? ViewStates.Visible : ViewStates.Gone; }
    }

    /// <summary>
    /// The number of a track row
    /// </summary>
    public string? Number
    {
        set { this._number.Text = value; }
    }

    /// <summary>
    /// What a tap on the row does
    /// </summary>
    public Action? Tapped
    {
        set { this._tapped = value; }
    }

    /// <summary>
    /// What the bin does; null hides it
    /// </summary>
    public Action? Removed
    {
        set
        {
            this._removed = value;
            this._remove.Visibility = value is null ? ViewStates.Gone : ViewStates.Visible;
        }
    }

    /// <summary>
    /// What «…» does; null hides it
    /// </summary>
    public Action? More
    {
        set
        {
            this._moreTapped = value;
            this._more.Visibility = value is null ? ViewStates.Gone : ViewStates.Visible;
        }
    }

    #endregion
}
