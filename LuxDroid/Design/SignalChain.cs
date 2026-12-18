// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Animation;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using System.Text;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;
using Paint = Android.Graphics.Paint;

namespace LuxDroid.Design;

/// <summary>
/// A live value next to a step
/// </summary>
/// <param name="Text">The value</param>
/// <param name="Danger">Clipping or underruns, in <c>error</c></param>
/// <param name="Pulse">A chain that runs, after a node that pulses</param>
public sealed record SignalPathChip(string Text, bool Danger = false, bool Pulse = false);

/// <summary>
/// A parameter or a measurement of a step, shown in its details
/// </summary>
/// <param name="Label">What it is</param>
/// <param name="Value">Its value</param>
public sealed record SignalPathFact(string Label, string Value);

/// <summary>
/// The route of the path, as «FLAC 96 kHz 24 bit → PCM 96 kHz 24 bit»: the format at the source in <c>text.2</c> and
/// the one at the player in <c>accent</c>, as on the signal line of the player
/// </summary>
/// <param name="From">The format at the source</param>
/// <param name="To">The format at the player</param>
public sealed record SignalRoute(string From, string To);

/// <summary>
/// A row of the path: a step, or the heading of the chain of SoX with the steps it runs
/// </summary>
/// <param name="Key">What keeps the details of the row open across updates</param>
/// <param name="Title">The name of the step, or the engine of the chain</param>
/// <param name="Fact">The one-line fact of the step; empty for a heading</param>
/// <param name="Chips">The live values</param>
/// <param name="Details">The parameters and measurements shown on demand</param>
/// <param name="Code">The SoX command shown on demand; empty for none</param>
/// <param name="Problem">A live value is a problem</param>
/// <param name="Steps">The steps of the chain under a heading; empty for a step</param>
/// <param name="Second">A second line under the fact; null for none</param>
public sealed record SignalPathRow(
    string Key,
    string Title,
    string Fact,
    IReadOnlyList<SignalPathChip> Chips,
    IReadOnlyList<SignalPathFact> Details,
    string Code,
    bool Problem,
    IReadOnlyList<SignalPathRow> Steps,
    string? Second = null)
{
    /// <summary>
    /// The key of the heading of the chain of SoX
    /// </summary>
    public const string CHAIN_KEY = "chain";

    /// <summary>
    /// The row is the heading of the chain of SoX
    /// </summary>
    public bool Band => this.Key == CHAIN_KEY;
}

/// <summary>
/// A signal path as LuxDSP draws it: the state with its dot, the clipping after its warning, the route, then the stages
/// down a rail, each a node with its title and fact and the live values at the end, apart with «·», a problem after its
/// warning. Before the block of the engine the rail is the ribbon with nodes of 11 in <c>text.1</c>; the block is a chip
/// block, lit while its engine runs, with its stages on a hairline of <c>text.3</c> and nodes of 9 in <c>line</c>; after
/// it the rail and the nodes of 11 are in <c>accent</c>. A tap on a stage with details opens them under it, on
/// <c>surface.2</c>, and closes them. The views are built once and their texts change in place; they are built again
/// when the stages change in shape.
/// </summary>
public sealed class SignalChain : NativeView
{
    #region Constants

    /// <summary>
    /// The width of the column of the nodes
    /// </summary>
    private const double NODE_COLUMN = 32;

    /// <summary>
    /// The least height of the line of a stage
    /// </summary>
    private const double ROW_MIN = 40;

    /// <summary>
    /// The width of the rail outside the block
    /// </summary>
    private const double RAIL = 3;

    /// <summary>
    /// What stands between two live values
    /// </summary>
    private const string TAG_SEPARATOR = " · ";

    /// <summary>
    /// The room between the warning or the pulsing node of a live value and its text
    /// </summary>
    private const double TAG_GAP = 6;

    /// <summary>
    /// The side of the node that pulses before a live value
    /// </summary>
    private const double PULSE_NODE = 6;

    /// <summary>
    /// The time of a pulse, from on to faint
    /// </summary>
    private const long PULSE_MS = 600;

    /// <summary>
    /// The opacity of the node that pulses at its faintest
    /// </summary>
    private const float PULSE_FAINT = 0.25f;

    #endregion

    #region Class fields

    /// <summary>
    /// The stages whose details are open
    /// </summary>
    private readonly HashSet<string> _expanded = new HashSet<string>();

    /// <summary>
    /// The texts of each stage that change in place, in the order of the stages
    /// </summary>
    private readonly List<StageTexts> _texts = new List<StageTexts>();

    /// <summary>
    /// The column of Android, once built
    /// </summary>
    private LinearLayout? _column;

    /// <summary>
    /// The state
    /// </summary>
    private TextView? _state;

    /// <summary>
    /// The dot of the state
    /// </summary>
    private StatusDot.DotView? _dot;

    /// <summary>
    /// The clipping, with its warning
    /// </summary>
    private LinearLayout? _clipping;

    /// <summary>
    /// The text of the clipping
    /// </summary>
    private TextView? _clippingText;

    /// <summary>
    /// The route
    /// </summary>
    private TextView? _route;

    /// <summary>
    /// The stages, in their order
    /// </summary>
    private LinearLayout? _stages;

    /// <summary>
    /// The state shown
    /// </summary>
    private string _stateShown = string.Empty;

    /// <summary>
    /// The colour of the dot shown
    /// </summary>
    private StatusTone _toneShown;

    /// <summary>
    /// The clipping shown; null for none
    /// </summary>
    private string? _clippingShown;

    /// <summary>
    /// The route shown; null for none
    /// </summary>
    private SignalRoute? _routeShown;

    /// <summary>
    /// The stages shown
    /// </summary>
    private IReadOnlyList<SignalPathRow> _shown = Array.Empty<SignalPathRow>();

    /// <summary>
    /// The shape of the stages shown
    /// </summary>
    private string? _shape;

    #endregion

    #region Public methods

    /// <summary>
    /// Shows the path as it is now: in the views already built when only their texts changed, otherwise in new views
    /// </summary>
    /// <param name="state">The state</param>
    /// <param name="tone">The colour of the dot of the state</param>
    /// <param name="clipping">The clipping, in <c>error</c>; null for none</param>
    /// <param name="route">The route from the source to the player; null for none</param>
    /// <param name="stages">The stages</param>
    /// <returns>Whether the stages were built again</returns>
    public bool Show(string state, StatusTone tone, string? clipping, SignalRoute? route, IReadOnlyList<SignalPathRow> stages)
    {
        bool built = this.ShapeOf(stages) != this._shape;

        this._stateShown = state;
        this._toneShown = tone;
        this._clippingShown = clipping;
        this._routeShown = route;
        this._shown = stages;
        if (this._column is null)
            return built;

        if (built)
        {
            this.Build(this._column.Context!);
        }
        else
        {
            int index = 0;
            foreach (SignalPathRow stage in Flat(stages))
                this._texts[index++].Update(stage);
        }
        this.ShowState();
        return built;
    }

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        Context android = context.Context!;
        LinearLayout status = new LinearLayout(android) { Orientation = Orientation.Horizontal };
        int dot = android.Px(LuxShape.NodeSmallSide);

        this._column = new WideLayout(android, Orientation.Vertical);
        // The path ends on a line of text, without the height of a row the other sheets end on: it keeps that room
        this._column.SetPadding(0, 0, 0, android.Px(LuxSpace.Space24));
        status.SetGravity(GravityFlags.CenterVertical);
        this._dot = new StatusDot.DotView(android);
        status.AddView(this._dot, new LinearLayout.LayoutParams(dot, dot) { MarginEnd = android.Px(LuxSpace.Space8) });
        this._state = Line(android, LuxType.Secondary, Palette.Text2);
        status.AddView(this._state);
        this._column.AddView(status);
        this._clipping = new LinearLayout(android) { Orientation = Orientation.Horizontal };
        this._clipping.SetGravity(GravityFlags.CenterVertical);
        this._clippingText = AddTag(android, this._clipping, new SignalPathChip(string.Empty, Danger: true));
        this._column.AddView(this._clipping, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { TopMargin = android.Px(LuxSpace.Space4) });
        this._route = Line(android, LuxType.Caption, Palette.Text2);
        this._route.SetMaxLines(int.MaxValue);
        this._column.AddView(this._route, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { TopMargin = android.Px(LuxSpace.Space4) });
        this._stages = new LinearLayout(android) { Orientation = Orientation.Vertical };
        this._column.AddView(this._stages, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = android.Px(LuxSpace.Space16) });
        this.Build(android);
        this.ShowState();
        return this._column;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The stages in the order of their views: each stage, a block followed by its stages
    /// </summary>
    /// <param name="stages">The stages</param>
    /// <returns>The stages, flat</returns>
    private static IEnumerable<SignalPathRow> Flat(IReadOnlyList<SignalPathRow> stages)
    {
        foreach (SignalPathRow stage in stages)
        {
            yield return stage;
            foreach (SignalPathRow step in stage.Steps)
                yield return step;
        }
    }

    /// <summary>
    /// Adds a live value to a row: a problem after the warning in <c>error</c>, a value of something that runs after
    /// the node that pulses, in <c>type.caption</c>
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="row">The row</param>
    /// <param name="chip">The live value</param>
    /// <returns>The text of the value</returns>
    private static TextView AddTag(Context context, LinearLayout row, SignalPathChip chip)
    {
        TextView text = Line(context, LuxType.Caption, chip.Danger ? Palette.Error : Palette.Text2);
        int gap = context.Px(TAG_GAP);

        if (chip.Danger)
        {
            ImageView warning = new ImageView(context) { ImportantForAccessibility = ImportantForAccessibility.No };
            warning.Show(LuxIcons.Warning, Palette.Error);
            row.AddView(warning, new LinearLayout.LayoutParams(context.Px(LuxSizes.Icon), context.Px(LuxSizes.Icon)) { MarginEnd = gap });
        }
        if (chip.Pulse)
            row.AddView(new PulseView(context), new LinearLayout.LayoutParams(context.Px(PULSE_NODE), context.Px(PULSE_NODE)) { MarginEnd = gap });
        row.AddView(text);
        return text;
    }

    /// <summary>
    /// A line of text, wrapping, in a type token and a colour
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="style">The type token</param>
    /// <param name="color">The colour</param>
    /// <returns>The text</returns>
    private static TextView Line(Context context, LuxTypeStyle style, ThemeColor color)
    {
        TextView text = new TextView(context);

        Typography.Apply(text, style);
        text.SetTextColor(Natives.Native(color));
        return text;
    }

    /// <summary>
    /// Shows the state with its dot, the clipping and the route
    /// </summary>
    private void ShowState()
    {
        this._state!.Text = this._stateShown;
        this._dot!.Tone = this._toneShown;
        this._clippingText!.Text = this._clippingShown;
        this._clipping!.Visibility = this._clippingShown is null ? ViewStates.Gone : ViewStates.Visible;
        this._route!.Visibility = this._routeShown is null ? ViewStates.Gone : ViewStates.Visible;
        if (this._routeShown is not null)
        {
            Android.Text.SpannableString route = new Android.Text.SpannableString($"{this._routeShown.From} → {this._routeShown.To}");
            route.SetSpan(new Android.Text.Style.ForegroundColorSpan(Natives.Native(Palette.Accent)), route.Length() - this._routeShown.To.Length, route.Length(), Android.Text.SpanTypes.ExclusiveExclusive);
            this._route.TextFormatted = route;
        }
    }

    /// <summary>
    /// The shape of the stages: what needs new views when it changes
    /// </summary>
    /// <param name="stages">The stages</param>
    /// <returns>The shape</returns>
    private string ShapeOf(IReadOnlyList<SignalPathRow> stages)
    {
        StringBuilder shape = new StringBuilder();

        foreach (SignalPathRow stage in stages)
            shape.Append(stage.Band ? $"b{stage.Steps.Count}" : "s").Append('|');
        foreach (SignalPathRow stage in Flat(stages))
        {
            shape.Append(stage.Key).Append(';').Append(stage.Problem).Append(';').Append(stage.Fact.Length > 0).Append(';').Append(stage.Second is not null)
                .Append(';').Append(this._expanded.Contains(stage.Key)).Append(';').Append(stage.Details.Count).Append(';').Append(stage.Code.Length > 0).Append(';');
            foreach (SignalPathChip tag in stage.Chips)
                shape.Append(tag.Danger ? 'd' : '-').Append(tag.Pulse ? 'p' : '-');
            shape.Append('|');
        }
        return shape.ToString();
    }

    /// <summary>
    /// Builds the views of the stages shown
    /// </summary>
    /// <param name="context">The context of Android</param>
    private void Build(Context context)
    {
        bool after = false;

        this._shape = this.ShapeOf(this._shown);
        this._texts.Clear();
        this._stages!.RemoveAllViews();
        for (int index = 0; index < this._shown.Count; index++)
        {
            SignalPathRow stage = this._shown[index];
            if (!stage.Band)
            {
                this._stages.AddView(this.Stage(context, stage, after ? RailTone.After : RailTone.Before, index == 0, index == this._shown.Count - 1));
                continue;
            }

            ChipBlockView block = new ChipBlockView(context) { State = stage.Chips.Any(tag => tag.Pulse) ? ChipState.On : ChipState.Idle };
            block.AddView(this.Stage(context, stage, null, false, false));
            for (int step = 0; step < stage.Steps.Count; step++)
                block.AddView(this.Stage(context, stage.Steps[step], RailTone.Inside, step == 0, step == stage.Steps.Count - 1));
            this._stages.AddView(block, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
            after = true;
        }
    }

    /// <summary>
    /// The view of a stage, or of the heading of a block; a tap on one with details opens or closes them
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <param name="stage">The stage</param>
    /// <param name="tone">The stretch of the rail it is on; null for the heading of a block</param>
    /// <param name="first">The rail starts at the node, on the first stage of the path; inside the block it starts at
    /// the top</param>
    /// <param name="last">The rail ends at the node</param>
    /// <returns>The view</returns>
    private StageView Stage(Context context, SignalPathRow stage, RailTone? tone, bool first, bool last)
    {
        StageView view = new StageView(context, tone, stage.Problem, tone != RailTone.Inside && first, last);
        bool open = this._expanded.Contains(stage.Key);
        LinearLayout line = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        LinearLayout texts = new LinearLayout(context) { Orientation = Orientation.Vertical };
        LinearLayout tags = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        TextView title = Line(context, tone is null ? LuxType.Label : LuxType.BodyStrong, tone is null ? (stage.Chips.Any(tag => tag.Pulse) ? Palette.Accent : Palette.Text2) : Palette.Text1);
        TextView? fact = null;
        TextView? second = null;
        List<TextView> tagTexts = new List<TextView>();
        List<TextView> values = new List<TextView>();
        TextView? code = null;
        int row = context.Px(LuxSpace.Space2);

        line.SetGravity(GravityFlags.CenterVertical);
        line.SetMinimumHeight(context.Px(ROW_MIN));
        line.SetPadding(context.Px(tone is null ? LuxSpace.Space16 : NODE_COLUMN + LuxSpace.Space16), row, 0, row);
        texts.AddView(title);
        if (stage.Fact.Length > 0)
        {
            fact = Line(context, LuxType.Caption, Palette.Text2);
            texts.AddView(fact);
        }
        if (stage.Second is not null)
        {
            second = Line(context, LuxType.Caption, Palette.Text2);
            texts.AddView(second);
        }
        line.AddView(texts, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        tags.SetGravity(GravityFlags.CenterVertical);
        foreach (SignalPathChip tag in stage.Chips)
        {
            if (tagTexts.Count > 0)
            {
                TextView dot = Line(context, LuxType.Caption, Palette.Text2);
                dot.Text = TAG_SEPARATOR;
                tags.AddView(dot);
            }
            tagTexts.Add(AddTag(context, tags, tag));
        }
        line.AddView(tags, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { MarginStart = context.Px(LuxSpace.Space12) });
        view.AddView(line, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        view.Line = line;

        if (open && (stage.Details.Count > 0 || stage.Code.Length > 0))
        {
            LinearLayout details = new LinearLayout(context) { Orientation = Orientation.Vertical };
            GradientDrawable face = new GradientDrawable();
            int padX = context.Px(LuxSpace.Space16);
            int padY = context.Px(LuxSpace.Space12);

            face.SetColor(Natives.Native(Palette.Surface2));
            face.SetCornerRadius(context.Px(LuxShape.RadiusControl));
            details.Background = face;
            details.SetPadding(padX, padY, padX, padY);
            foreach (SignalPathFact detail in stage.Details)
            {
                LinearLayout pair = new LinearLayout(context) { Orientation = Orientation.Horizontal };
                TextView label = Line(context, LuxType.Caption, Palette.Text2);
                TextView value = Line(context, LuxType.Caption, Palette.Text1);

                label.Text = detail.Label;
                value.Gravity = GravityFlags.End;
                pair.AddView(label, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1) { MarginEnd = context.Px(LuxSpace.Space12) });
                pair.AddView(value, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
                details.AddView(pair);
                values.Add(value);
            }
            if (stage.Code.Length > 0)
            {
                code = Line(context, LuxType.Mono, Palette.Text2);
                details.AddView(code, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
                {
                    TopMargin = stage.Details.Count > 0 ? padY : 0,
                });
            }
            view.AddView(details, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            {
                MarginStart = context.Px(tone is null ? LuxSpace.Space16 : NODE_COLUMN + LuxSpace.Space16),
                MarginEnd = padY,
                BottomMargin = padY,
            });
        }

        if (stage.Details.Count > 0 || stage.Code.Length > 0)
        {
            view.Clickable = true;
            LuxStates.Row(view);
            view.Click += (_, _) =>
            {
                if (!this._expanded.Remove(stage.Key))
                    this._expanded.Add(stage.Key);
                this.Build(context);
            };
        }

        this._texts.Add(new StageTexts(title, fact, second, tagTexts, values, code));
        this._texts[^1].Update(stage);
        return view;
    }

    #endregion

    #region Nested types

    /// <summary>
    /// The stretch of the rail a stage is on
    /// </summary>
    private enum RailTone
    {
        /// <summary>
        /// Before the block: the ribbon, with nodes of 11 in <c>text.1</c>
        /// </summary>
        Before,

        /// <summary>
        /// Inside the block: a hairline of <c>text.3</c>, with nodes of 9 in <c>line</c>
        /// </summary>
        Inside,

        /// <summary>
        /// After the block: the rail and the nodes of 11 in <c>accent</c>
        /// </summary>
        After,
    }

    /// <summary>
    /// The texts of a stage that change in place
    /// </summary>
    /// <param name="Title">The title</param>
    /// <param name="Fact">The fact; null for none</param>
    /// <param name="Second">The second line; null for none</param>
    /// <param name="Chips">The live values</param>
    /// <param name="Values">The values of the open details</param>
    /// <param name="Code">The command of the open details; null for none</param>
    private sealed record StageTexts(TextView Title, TextView? Fact, TextView? Second, List<TextView> Chips, List<TextView> Values, TextView? Code)
    {
        /// <summary>
        /// Shows the texts of the stage as it is now, which has the same shape
        /// </summary>
        /// <param name="stage">The stage</param>
        public void Update(SignalPathRow stage)
        {
            this.Title.Text = stage.Title;
            this.Fact?.Text = stage.Fact;
            this.Second?.Text = stage.Second;
            for (int index = 0; index < this.Chips.Count; index++)
                this.Chips[index].Text = stage.Chips[index].Text;
            for (int index = 0; index < this.Values.Count; index++)
                this.Values[index].Text = stage.Details[index].Value;
            this.Code?.Text = stage.Code;
        }
    }

    /// <summary>
    /// A stage on the rail: draws the rail through the column of the nodes and the node at the middle of its line
    /// </summary>
    private sealed class StageView : LinearLayout
    {
        /// <summary>
        /// The stretch of the rail; null for the heading of a block, without rail and node
        /// </summary>
        private readonly RailTone? _tone;

        /// <summary>
        /// The node is in <c>error</c>
        /// </summary>
        private readonly bool _problem;

        /// <summary>
        /// The rail starts at the node
        /// </summary>
        private readonly bool _first;

        /// <summary>
        /// The rail ends at the node
        /// </summary>
        private readonly bool _last;

        /// <summary>
        /// The paint of the rail and of the node
        /// </summary>
        private readonly Paint _paint = new Paint(PaintFlags.AntiAlias);

        /// <summary>
        /// Creates the stage
        /// </summary>
        /// <param name="context">The context of Android</param>
        /// <param name="tone">The stretch of the rail; null for the heading of a block</param>
        /// <param name="problem">The node is in <c>error</c></param>
        /// <param name="first">The rail starts at the node</param>
        /// <param name="last">The rail ends at the node</param>
        public StageView(Context context, RailTone? tone, bool problem, bool first, bool last)
            : base(context)
        {
            this._tone = tone;
            this._problem = problem;
            this._first = first;
            this._last = last;
            this.Orientation = Orientation.Vertical;
            this.SetWillNotDraw(tone is null);
        }

        /// <summary>
        /// The line of the stage, where the node stands
        /// </summary>
        public Android.Views.View? Line { get; set; }

        /// <inheritdoc />
        protected override void OnDraw(Canvas canvas)
        {
            Context context = this.Context!;
            float x = context.Px(NODE_COLUMN / 2);
            float y;
            float half;
            ThemeColor rail;
            ThemeColor node;

            base.OnDraw(canvas);
            if (this._tone is not RailTone tone || this.Line is null)
                return;

            y = this.Line.Top + this.Line.Height / 2f;
            half = context.Px(tone == RailTone.Inside ? LuxShape.StrokeHair : RAIL) / 2f;
            rail = tone switch { RailTone.Before => Palette.Ribbon2, RailTone.Inside => Palette.Text3, _ => Palette.Accent };
            node = this._problem ? Palette.Error : tone switch { RailTone.Before => Palette.Text1, RailTone.Inside => Palette.Line, _ => Palette.Accent };
            this._paint.Color = Natives.Native(rail);
            canvas.DrawRect(x - half, this._first ? y : 0, x + half, this._last ? y : this.Height, this._paint);
            this._paint.Color = Natives.Native(node);
            LuxPaint.DrawNode(canvas, context, x, y, tone == RailTone.Inside ? LuxSizes.Node : LuxSizes.NodeLarge, this._paint);
        }
    }

    /// <summary>
    /// The block of the engine: a box of radius 20 outlined in its colour on <c>surface.bg</c>, glowing when lit, with
    /// its pins spread evenly along its top and its bottom
    /// </summary>
    private sealed class ChipBlockView : LinearLayout
    {
        /// <summary>
        /// The paint of the box and of the pins
        /// </summary>
        private readonly Paint _paint = new Paint(PaintFlags.AntiAlias);

        /// <summary>
        /// The state of the block
        /// </summary>
        private ChipState _state = ChipState.On;

        /// <summary>
        /// Creates the block
        /// </summary>
        /// <param name="context">The context of Android</param>
        public ChipBlockView(Context context)
            : base(context)
        {
            int pins = context.Px(LuxShape.ChipBlock.PinLength + LuxShape.ChipBlock.PinOffset);

            this.Orientation = Orientation.Vertical;
            this.SetWillNotDraw(false);
            this.SetPadding(context.Px(LuxSpace.Space8), pins + context.Px(LuxSpace.Space8), context.Px(LuxSpace.Space16), pins + context.Px(LuxSpace.Space8));
            LuxPaint.Glowing(this);
        }

        /// <summary>
        /// The state of the block: lit or idle
        /// </summary>
        public ChipState State
        {
            set
            {
                this._state = value;
                this.Invalidate();
            }
        }

        /// <inheritdoc />
        protected override void OnDraw(Canvas canvas)
        {
            Context context = this.Context!;
            float stroke = context.Px(LuxShape.StrokeControl);
            float pinRoom = context.Px(LuxShape.ChipBlock.PinLength + LuxShape.ChipBlock.PinOffset);
            float radius = context.Px(LuxShape.ChipBlock.Radius);
            float top = pinRoom;
            float bottom = this.Height - pinRoom;
            float inset = context.Px(LuxShape.ChipBlock.PinInset);
            float pinWidth = context.Px(LuxShape.ChipBlock.PinWidth);
            float pinLength = context.Px(LuxShape.ChipBlock.PinLength);
            float pinOffset = context.Px(LuxShape.ChipBlock.PinOffset);
            float span = this.Width - 2 * inset;
            int count = Math.Max(1, (int)Math.Round(span / context.Px(LuxShape.ChipBlock.PinPitch)));
            ThemeColor color = this._state == ChipState.On ? Palette.Accent : Palette.Text1;

            base.OnDraw(canvas);
            this._paint.SetStyle(Paint.Style.Fill);
            this._paint.Color = Natives.Native(Palette.SurfaceBg);
            canvas.DrawRoundRect(0, top, this.Width, bottom, radius, radius, this._paint);

            this._paint.Color = Natives.Native(color);
            for (int index = 0; index < count; index++)
            {
                float x = inset + (index + 0.5f) * span / count - pinWidth / 2f;
                canvas.DrawRoundRect(x, top - pinOffset - pinLength, x + pinWidth, top - pinOffset, pinWidth / 2f, pinWidth / 2f, this._paint);
                canvas.DrawRoundRect(x, bottom + pinOffset, x + pinWidth, bottom + pinOffset + pinLength, pinWidth / 2f, pinWidth / 2f, this._paint);
            }

            this._paint.SetStyle(Paint.Style.Stroke);
            this._paint.StrokeWidth = stroke;
            if (this._state == ChipState.On)
            {
                LuxPaint.DrawGlowing(context, this._paint, paint => canvas.DrawRoundRect(
                    stroke / 2f, top + stroke / 2f, this.Width - stroke / 2f, bottom - stroke / 2f, radius, radius, paint));
            }
            else
            {
                canvas.DrawRoundRect(stroke / 2f, top + stroke / 2f, this.Width - stroke / 2f, bottom - stroke / 2f, radius, radius, this._paint);
            }
        }
    }

    /// <summary>
    /// The node of 6 in <c>accent</c> before the live value of something that runs, pulsing
    /// </summary>
    private sealed class PulseView : Android.Views.View
    {
        /// <summary>
        /// The paint of the node
        /// </summary>
        private readonly Paint _paint = new Paint(PaintFlags.AntiAlias);

        /// <summary>
        /// The pulse
        /// </summary>
        private readonly ObjectAnimator _pulse;

        /// <summary>
        /// Creates the node
        /// </summary>
        /// <param name="context">The context of Android</param>
        public PulseView(Context context)
            : base(context)
        {
            this._pulse = ObjectAnimator.OfFloat(this, "alpha", 1f, PULSE_FAINT)!;
            this._pulse.SetDuration(PULSE_MS);
            this._pulse.RepeatMode = ValueAnimatorRepeatMode.Reverse;
            this._pulse.RepeatCount = ValueAnimator.Infinite;
        }

        /// <inheritdoc />
        protected override void OnAttachedToWindow()
        {
            base.OnAttachedToWindow();
            this._pulse.Start();
        }

        /// <inheritdoc />
        protected override void OnDetachedFromWindow()
        {
            this._pulse.Cancel();
            base.OnDetachedFromWindow();
        }

        /// <inheritdoc />
        protected override void OnDraw(Canvas canvas)
        {
            this._paint.Color = Natives.Native(Palette.Accent);
            LuxPaint.DrawNode(canvas, this.Context!, this.Width / 2f, this.Height / 2f, PULSE_NODE, this._paint);
        }
    }

    #endregion
}
