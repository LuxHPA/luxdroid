using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using AndroidX.Core.Widget;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;
using Paint = Android.Graphics.Paint;

namespace LuxDroid.Design;

/// <summary>
/// An entry of the action sheet of an item
/// </summary>
/// <param name="Text">What it says</param>
/// <param name="Run">What it does</param>
/// <param name="Group">The group: a new group starts 12 dp below the one before</param>
/// <param name="Checked">For an entry with a checkbox, whether it is checked</param>
/// <param name="Icon">The icon at the end; the first entry with <see cref="LuxIcons.Play"/> is the main action</param>
/// <param name="Danger">The entry destroys something: its text and its node are in <c>error</c></param>
public sealed record RowAction(string Text, Func<Task> Run, int Group = 0, bool? Checked = null, LuxIcon? Icon = null, bool Danger = false);

/// <summary>
/// The head of an action sheet: the item the actions act on
/// </summary>
/// <param name="Title">The title of the item</param>
/// <param name="Subtitle">The line under the title; null for none</param>
/// <param name="ImageKey">The key of its image; null for none</param>
/// <param name="Icon">The icon of the placeholder of its cover</param>
/// <param name="Person">The image is of a person, a squircle</param>
public sealed record ActionHead(string Title, string? Subtitle, string? ImageKey, LuxIcon Icon, bool Person = false);

/// <summary>
/// The action sheet of an item, in place of a menu: the head with the cover of 56 dp, the tapered title and the line
/// under it; from the cover a ribbon of 3 dp comes down and feeds each entry with a node of 11. The first entry, when it
/// plays the item now, is the main action: a row of 66 dp with the action chip of 42 on the ribbon, its label in
/// <c>type.title</c> and the thread of light under it. The other entries are rows of 50 dp: the node, the label, the icon
/// at the end, or the checkbox of an entry that is checked or not; a destructive entry has its text and its node in
/// <c>error</c>. Groups stand 12 dp apart. A tap closes the sheet and then runs the entry; the sheet scrolls when it is
/// taller than its room.
/// </summary>
public sealed class ActionSheet : NativeView
{
    #region Constants

    /// <summary>
    /// The side of the cover of the head
    /// </summary>
    private const double COVER = 56;

    /// <summary>
    /// The room between the cover and the texts of the head
    /// </summary>
    private const double HEAD_GAP = 16;

    /// <summary>
    /// The room between the head and the first entry
    /// </summary>
    private const double LIST_TOP = 6;

    /// <summary>
    /// Where the label of an entry starts
    /// </summary>
    private const double LABEL_START = 64;

    /// <summary>
    /// The height of the row of the main action
    /// </summary>
    private const double MAIN_ROW = 66;

    /// <summary>
    /// The width of the ribbon
    /// </summary>
    private const double RIBBON = 3;

    /// <summary>
    /// How far above the bottom of the entries the ribbon fades out
    /// </summary>
    private const double RIBBON_END = 22;

    /// <summary>
    /// The share of the ribbon in its second colour, before it fades out
    /// </summary>
    private const float RIBBON_FADE = 0.6f;

    /// <summary>
    /// The distance of the light of the main action from the bottom of its row
    /// </summary>
    private const double LIGHT_RISE = 8;

    /// <summary>
    /// The share of the light at full strength before it fades out at the end
    /// </summary>
    private const float LIGHT_SOLID = 0.7f;

    #endregion

    #region Class fields

    /// <summary>
    /// Where the cover comes from
    /// </summary>
    private readonly ICoverSource _covers;

    /// <summary>
    /// The item
    /// </summary>
    private readonly ActionHead _head;

    /// <summary>
    /// The entries
    /// </summary>
    private readonly IReadOnlyList<RowAction> _actions;

    /// <summary>
    /// Closes the sheet
    /// </summary>
    private Action _close = () => { };

    /// <summary>
    /// An entry was tapped and the sheet is closing
    /// </summary>
    private bool _closing;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the sheet
    /// </summary>
    /// <param name="covers">Where the cover comes from</param>
    /// <param name="head">The item</param>
    /// <param name="actions">The entries</param>
    private ActionSheet(ICoverSource covers, ActionHead head, IReadOnlyList<RowAction> actions)
    {
        this._covers = covers;
        this._head = head;
        this._actions = actions;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Opens the actions of an item; nothing opens without actions
    /// </summary>
    /// <param name="covers">Where the cover comes from</param>
    /// <param name="head">The item</param>
    /// <param name="actions">The entries, in their order</param>
    public static void Show(ICoverSource covers, ActionHead head, IReadOnlyList<RowAction> actions)
    {
        ActionSheet sheet;

        if (actions.Count == 0)
            return;
        sheet = new ActionSheet(covers, head, actions);
        sheet._close = Sheet.Show(sheet, null, () => { });
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Context android = context.Context!;
        NestedScrollView scroll = new NestedScrollView(android) { VerticalScrollBarEnabled = false };
        ActionList list = new ActionList(android);
        LinearLayout head = new LinearLayout(android) { Orientation = Orientation.Horizontal };
        LinearLayout texts = new LinearLayout(android) { Orientation = Orientation.Vertical };
        CoverView cover = new CoverView(android, this._covers, COVER) { Person = this._head.Person };
        TaperTitleView title = new TaperTitleView(android, LuxType.DisplaySm) { Text = this._head.Title };
        int start = 0;

        head.SetGravity(GravityFlags.CenterVertical);
        cover.Show(this._head.ImageKey, this._head.Icon);
        head.AddView(cover, new LinearLayout.LayoutParams(android.Px(COVER), android.Px(COVER)) { MarginEnd = android.Px(HEAD_GAP) });
        texts.AddView(title, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        if (!string.IsNullOrEmpty(this._head.Subtitle))
        {
            TextView subtitle = android.Text(LuxType.Secondary);
            subtitle.Text = this._head.Subtitle;
            subtitle.SetTextColor(Natives.Native(Palette.Text2));
            texts.AddView(subtitle);
        }
        head.AddView(texts, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        list.AddView(head, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = android.Px(LIST_TOP) });
        list.Cover = cover;

        if (this._actions[0].Icon == LuxIcons.Play)
        {
            list.Main = this.MainRow(android, this._actions[0]);
            list.AddView(list.Main, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, android.Px(MAIN_ROW)));
            start = 1;
        }
        for (int index = start; index < this._actions.Count; index++)
        {
            RowAction action = this._actions[index];
            Android.Views.View row = this.Row(android, action);
            bool newGroup = index > 0 && action.Group != this._actions[index - 1].Group;

            list.AddView(row, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, android.Px(LuxSizes.RowAction))
            {
                TopMargin = newGroup ? android.Px(LuxSpace.Space12) : 0,
            });
            list.Nodes.Add((row, action.Danger));
        }
        scroll.AddView(list, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        return scroll;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The row of the main action: the action chip with its icon on the ribbon, the label in <c>type.title</c>
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="action">The entry</param>
    /// <returns>The row</returns>
    private FrameLayout MainRow(Context context, RowAction action)
    {
        FrameLayout row = new FrameLayout(context) { Clickable = true, Focusable = true };
        ChipView chip = new ChipView(context, LuxChips.ActionSheet, ChipState.On) { Icon = action.Icon };
        TextView label = context.Text(LuxType.Title);
        int reach = context.Px(ChipView.Reach(LuxChips.ActionSheet));

        row.SetClipChildren(false);
        row.ContentDescription = action.Text;
        chip.ImportantForAccessibility = ImportantForAccessibility.No;
        // The chip is centred on the ribbon, and its glow stands out of the row
        row.AddView(chip, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent, GravityFlags.CenterVertical | GravityFlags.Start)
        {
            LeftMargin = context.Px(COVER / 2 - LuxChips.ActionSheet / 2) - reach,
            TopMargin = -reach,
            BottomMargin = -reach,
        });
        label.Text = action.Text;
        label.SetTextColor(Natives.Native(Palette.Text1));
        label.ImportantForAccessibility = ImportantForAccessibility.No;
        row.AddView(label, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, GravityFlags.CenterVertical)
        {
            LeftMargin = context.Px(LABEL_START),
        });
        LuxStates.Row(row);
        row.Click += (_, _) => this.Run(action);
        return row;
    }

    /// <summary>
    /// The row of an entry: the label, then the icon or the checkbox at the end
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="action">The entry</param>
    /// <returns>The row</returns>
    private LinearLayout Row(Context context, RowAction action)
    {
        WideLayout row = new WideLayout(context) { Clickable = true, Focusable = true };
        TextView label = context.Text(LuxType.Body);
        ThemeColor color = action.Danger ? Palette.Error : Palette.Text1;

        row.SetPaddingRelative(context.Px(LABEL_START), 0, 0, 0);
        label.Text = action.Text;
        label.SetTextColor(Natives.Native(color));
        row.AddView(label, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        if (action.Checked is bool on)
        {
            Checkbox.CheckboxView check = new Checkbox.CheckboxView(context) { Checked = on, Clickable = false, Focusable = false };
            row.AddView(check, new LinearLayout.LayoutParams(context.Px(LuxSizes.TouchMin), context.Px(LuxSizes.TouchMin)));
            row.ContentDescription = action.Text;
        }
        else if (action.Icon is not null)
        {
            ImageView icon = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
            icon.Show(action.Icon, action.Danger ? Palette.Error : Palette.Text2);
            row.AddView(icon, new LinearLayout.LayoutParams(context.Px(LuxSizes.Icon), context.Px(LuxSizes.Icon)));
        }
        LuxStates.Row(row);
        row.Click += (_, _) => this.Run(action);
        return row;
    }

    /// <summary>
    /// Closes the sheet and runs the entry, once
    /// </summary>
    /// <param name="action">The entry</param>
    private void Run(RowAction action)
    {
        if (this._closing)
            return;
        this._closing = true;
        this._close();
        _ = action.Run();
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The head and the entries, over the ribbon that comes down from the cover with the nodes of the entries, and the
    /// light under the main action
    /// </summary>
    private sealed class ActionList : LinearLayout
    {
        /// <summary>
        /// The paint of the ribbon
        /// </summary>
        private readonly Paint _ribbon = new Paint(PaintFlags.AntiAlias);

        /// <summary>
        /// The paint of the nodes
        /// </summary>
        private readonly Paint _node = new Paint(PaintFlags.AntiAlias);

        /// <summary>
        /// The paint of the light under the main action
        /// </summary>
        private readonly Paint _light;

        /// <summary>
        /// Creates the list
        /// </summary>
        /// <param name="context">The context of Android</param>
        public ActionList(Context context)
            : base(context)
        {
            this.Orientation = Orientation.Vertical;
            this.SetWillNotDraw(false);
            this.SetClipChildren(false);
            LuxPaint.Glowing(this);
            this._light = LuxPaint.Thread(context, Palette.Accent);
            this._light.StrokeCap = Paint.Cap.Butt;
        }

        /// <summary>
        /// The cover of the head, where the ribbon starts
        /// </summary>
        public Android.Views.View? Cover { get; set; }

        /// <summary>
        /// The row of the main action; null without one
        /// </summary>
        public Android.Views.View? Main { get; set; }

        /// <summary>
        /// The rows that have a node on the ribbon, with whether they are destructive
        /// </summary>
        public List<(Android.Views.View Row, bool Danger)> Nodes { get; } = new List<(Android.Views.View Row, bool Danger)>();

        /// <inheritdoc />
        protected override void OnDraw(Canvas canvas)
        {
            Context context = this.Context!;
            float x = context.Px(COVER / 2);
            float half = context.Px(RIBBON) / 2f;
            float top;
            float bottom = this.Height - context.Px(RIBBON_END);
            bool dark = Application.Current?.RequestedTheme == AppTheme.Dark;

            base.OnDraw(canvas);
            if (this.Cover is null || this.Cover.Parent is not Android.Views.View head)
                return;

            // In the light theme the ribbon starts from its middle colour, as the first one is near black
            top = head.Top + this.Cover.Bottom;
            this._ribbon.SetShader(new LinearGradient(0, top, 0, bottom,
                [Natives.Native(dark ? Palette.Ribbon1 : Palette.Ribbon2), Natives.Native(dark ? Palette.Ribbon2 : Palette.Ribbon3), Android.Graphics.Color.Transparent],
                [0f, RIBBON_FADE, 1f], Shader.TileMode.Clamp!));
            canvas.DrawRoundRect(x - half, top, x + half, bottom, half, half, this._ribbon);

            foreach ((Android.Views.View row, bool danger) in this.Nodes)
            {
                this._node.Color = Natives.Native(danger ? Palette.Error : Palette.Text1);
                LuxPaint.DrawNode(canvas, context, x, row.Top + row.Height / 2f, LuxSizes.NodeLarge, this._node);
            }
        }

        /// <inheritdoc />
        protected override void DispatchDraw(Canvas canvas)
        {
            Context context = this.Context!;
            float from;
            float y;

            base.DispatchDraw(canvas);
            if (this.Main is null)
                return;

            from = context.Px(LABEL_START);
            y = this.Main.Bottom - context.Px(LIGHT_RISE) - this._light.StrokeWidth / 2f;
            this._light.SetShader(new LinearGradient(from, 0, this.Width, 0,
                [Natives.Native(Palette.Accent), Natives.Native(Palette.Accent), Android.Graphics.Color.Transparent], [0f, LIGHT_SOLID, 1f], Shader.TileMode.Clamp!));
            LuxPaint.DrawGlowing(context, this._light, paint => canvas.DrawLine(from, y, this.Width, y, paint));
        }
    }

    #endregion
}
