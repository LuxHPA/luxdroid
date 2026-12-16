using Android.Content;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Design;

/// <summary>
/// A button of the design system. Filled, the primary action: <c>accent</c> (<c>error</c> when destructive), 46 dp high,
/// as wide as its text and at least 96 dp, with an optional icon before the text; while it waits a loading thread takes
/// the place of the text and it does not react. Ghost, the secondary action: its text in <c>text.1</c> (<c>error</c>
/// when destructive) over a hairline of <c>line</c>, 34 dp high, 26 dp when small, in a touch area 48 dp high. A disabled
/// button fades.
/// </summary>
public sealed class Button : NativeView
{
    #region Constants

    /// <summary>
    /// The room of the focus ring around the face of a button: a layout that lines the face up with its edge moves the
    /// button by it
    /// </summary>
    public const double RING_ROOM = 4;

    #endregion

    #region Class fields

    /// <summary>
    /// The text
    /// </summary>
    private string _text;

    /// <summary>
    /// The button waits for what its tap started
    /// </summary>
    private bool _waiting;

    /// <summary>
    /// The view of Android, once built
    /// </summary>
    private ButtonView? _view;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the button, at the start of the room it is given
    /// </summary>
    /// <param name="text">The text</param>
    public Button(string text)
    {
        this._text = text;
        this.HorizontalOptions = LayoutOptions.Start;
        DisabledFade.Apply(this);
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised when the user taps the button
    /// </summary>
    public event EventHandler? Clicked;

    #endregion

    #region Internal methods

    /// <inheritdoc />
    protected internal override Android.Views.View Build(IMauiContext context)
    {
        return this.Native(context.Context!);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Builds the view of Android of the button, for a component drawn by views of Android; it replaces the one built
    /// before
    /// </summary>
    /// <param name="context">The context of Android</param>
    /// <returns>The view</returns>
    public Android.Views.View Native(Context context)
    {
        this._view = new ButtonView(context, this);
        this._view.Click += (_, _) => this.Clicked?.Invoke(this, EventArgs.Empty);
        this._view.Show(this._text, this._waiting);
        return this._view;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The text
    /// </summary>
    public string Text
    {
        get { return this._text; }
        set
        {
            this._text = value;
            this._view?.Show(this._text, this._waiting);
        }
    }

    /// <summary>
    /// The icon before the text of a filled button; null for none
    /// </summary>
    public LuxIcon? Icon { get; init; }

    /// <summary>
    /// Whether the button is a ghost one, for a secondary action
    /// </summary>
    public bool Ghost { get; init; }

    /// <summary>
    /// Whether a ghost button is the small one, such as «Mostra tutto»
    /// </summary>
    public bool Small { get; init; }

    /// <summary>
    /// Whether the action destroys something: a filled button in <c>error</c>, a ghost one with its text in
    /// <c>error</c>
    /// </summary>
    public bool Destructive { get; init; }

    /// <summary>
    /// Whether the button waits for what its tap started: a filled button shows the loading thread in place of its
    /// text, and does not react
    /// </summary>
    public bool Waiting
    {
        set
        {
            this._waiting = value;
            this._view?.Show(this._text, this._waiting);
        }
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The view of Android of a <see cref="Button"/>: the room of the focus ring around a face that carries the fill or
    /// the hairline, the icon, the text and the loading thread
    /// </summary>
    private sealed class ButtonView : FrameLayout
    {
        #region Constants

        /// <summary>
        /// The distance of the focus ring from the face
        /// </summary>
        private const double RING_OFFSET = 3;

        /// <summary>
        /// The padding at the sides of the text of a filled button
        /// </summary>
        private const double FILLED_PADDING = 22;

        /// <summary>
        /// The narrowest filled button
        /// </summary>
        private const double FILLED_MIN_WIDTH = 96;

        /// <summary>
        /// The distance between the icon and the text
        /// </summary>
        private const double ICON_GAP = 10;

        /// <summary>
        /// The padding at the sides of the text of a ghost button
        /// </summary>
        private const double GHOST_PADDING = 4;

        /// <summary>
        /// The padding at the sides of the text of a small ghost button
        /// </summary>
        private const double GHOST_SMALL_PADDING = 2;

        /// <summary>
        /// The size of the text of a small ghost button
        /// </summary>
        private const float GHOST_SMALL_TEXT = 13;

        /// <summary>
        /// The width of the loading thread of a waiting button
        /// </summary>
        private const double THREAD_WIDTH = 32;

        /// <summary>
        /// The opacity of the rule of the loading thread of a waiting button
        /// </summary>
        private const float THREAD_RULE_ALPHA = 0.3f;

        /// <summary>
        /// The change of brightness of a pressed filled button: lighter in the dark theme, darker in the light one
        /// </summary>
        private const float PRESSED_BRIGHTNESS = 0.16f;

        /// <summary>
        /// The scale of a pressed filled button
        /// </summary>
        private const float PRESSED_SCALE = 0.98f;

        #endregion

        #region Class fields

        /// <summary>
        /// The face, the drawing of the button
        /// </summary>
        private readonly FrameLayout _face;

        /// <summary>
        /// The icon and the text
        /// </summary>
        private readonly LinearLayout _content;

        /// <summary>
        /// The text
        /// </summary>
        private readonly TextView _label;

        /// <summary>
        /// The loading thread of a waiting filled button; null for a ghost one
        /// </summary>
        private readonly LoadingThreadView? _thread;

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the view of <paramref name="button"/>
        /// </summary>
        /// <param name="context">The context of Android</param>
        /// <param name="button">The button</param>
        public ButtonView(Context context, Button button)
            : base(context)
        {
            this.Clickable = true;
            this.Focusable = true;
            this._face = new FrameLayout(context) { DuplicateParentStateEnabled = true };
            this._content = new LinearLayout(context) { Orientation = Orientation.Horizontal, DuplicateParentStateEnabled = true };
            this._content.SetGravity(GravityFlags.Center);
            this._label = new TextView(context) { DuplicateParentStateEnabled = true };
            this._label.SetMaxLines(1);
            Typography.Apply(this._label, LuxType.BodyStrong);
            if (button.Ghost)
            {
                this.BuildGhost(context, button);
            }
            else
            {
                this._thread = new LoadingThreadView(context, Palette.OnAccent, Palette.OnAccent.Faded(THREAD_RULE_ALPHA), glow: false);
                this.BuildFilled(context, button);
            }
            this._content.AddView(this._label);
            this._face.AddView(this._content, new LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.MatchParent, GravityFlags.Center));
            if (this._thread is not null)
                this._face.AddView(this._thread, new LayoutParams(context.Px(THREAD_WIDTH), ViewGroup.LayoutParams.WrapContent, GravityFlags.Center));
        }

        #endregion

        #region Public methods

        /// <summary>
        /// Shows <paramref name="text"/>, or the loading thread while the button waits
        /// </summary>
        /// <param name="text">The text</param>
        /// <param name="waiting">Whether the button waits</param>
        public void Show(string text, bool waiting)
        {
            this._label.Text = text;
            this.ContentDescription = text;
            if (this._thread is null)
                return;

            this._content.Visibility = waiting ? ViewStates.Invisible : ViewStates.Visible;
            this._thread.Visibility = waiting ? ViewStates.Visible : ViewStates.Gone;
            this.Clickable = !waiting;
        }

        #endregion

        #region Protected methods

        /// <inheritdoc />
        protected override void DrawableStateChanged()
        {
            float scale;

            base.DrawableStateChanged();
            if (this._thread is null)
                return;
            scale = this.Pressed ? PRESSED_SCALE : 1f;
            this._face.Animate()!.ScaleX(scale).ScaleY(scale).SetDuration((long)LuxMotion.Press.Duration.TotalMilliseconds).Start();
        }

        #endregion

        #region Private methods

        /// <summary>
        /// Builds a filled button: the fill with its pressed veil, the icon, the text in the colour on the fill, the
        /// room of the focus ring around
        /// </summary>
        /// <param name="context">The context of Android</param>
        /// <param name="button">The button</param>
        private void BuildFilled(Context context, Button button)
        {
            int room = context.Px(RING_ROOM);
            float radius = context.Px(LuxShape.RadiusControl);
            ThemeColor on = button.Destructive ? Palette.OnError : Palette.OnAccent;
            GradientDrawable fill = new GradientDrawable();
            GradientDrawable veil = new GradientDrawable();
            GradientDrawable ring = new GradientDrawable();
            StateListDrawable pressed = new StateListDrawable();
            StateListDrawable focused = new StateListDrawable();
            bool dark = Application.Current?.RequestedTheme == AppTheme.Dark;

            fill.SetCornerRadius(radius);
            fill.SetColor(Natives.Native(button.Destructive ? Palette.Error : Palette.Accent));
            veil.SetCornerRadius(radius);
            veil.SetColor(dark
                ? new Android.Graphics.Color(255, 255, 255, (int)(255 * PRESSED_BRIGHTNESS))
                : new Android.Graphics.Color(0, 0, 0, (int)(255 * PRESSED_BRIGHTNESS)));
            pressed.AddState([Android.Resource.Attribute.StatePressed], veil);
            this._face.Background = fill;
            this._face.Foreground = pressed;
            this._face.SetMinimumWidth(context.Px(FILLED_MIN_WIDTH));
            this._face.SetPadding(context.Px(FILLED_PADDING), 0, context.Px(FILLED_PADDING), 0);

            ring.SetStroke(context.Px(LuxShape.StrokeLight), Natives.Native(Palette.Accent));
            ring.SetCornerRadius(context.Px(LuxShape.RadiusControl + RING_OFFSET));
            focused.AddState([Android.Resource.Attribute.StateFocused], new InsetDrawable(ring, room - context.Px(RING_OFFSET)));
            this.Foreground = focused;
            this.SetPadding(room, room, room, room);

            this._label.SetTextColor(Natives.Native(on));
            if (button.Icon is not null)
            {
                ImageView icon = new ImageView(context);
                int side = context.Px(LuxSizes.IconSmall);

                icon.Show(button.Icon, on);
                this._content.AddView(icon, new LinearLayout.LayoutParams(side, side) { MarginEnd = context.Px(ICON_GAP) });
            }
            this.AddView(this._face, new LayoutParams(ViewGroup.LayoutParams.WrapContent, context.Px(LuxSizes.ButtonHeight)));
        }

        /// <summary>
        /// Builds a ghost button: the text over the hairline, in the touch area of the design system with the common
        /// states
        /// </summary>
        /// <param name="context">The context of Android</param>
        /// <param name="button">The button</param>
        private void BuildGhost(Context context, Button button)
        {
            double height = button.Small ? LuxSizes.ButtonGhostSmallHeight : LuxSizes.ButtonGhostHeight;
            int padding = context.Px(button.Small ? GHOST_SMALL_PADDING : GHOST_PADDING);
            int room = context.Px((LuxSizes.TouchMin - height) / 2);
            LayerDrawable hairline = new LayerDrawable([new ColorDrawable(Natives.Native(Palette.Line))]);

            hairline.SetLayerHeight(0, context.Px(LuxShape.StrokeHair));
            hairline.SetLayerGravity(0, GravityFlags.Bottom | GravityFlags.FillHorizontal);
            this._face.Background = hairline;
            this._face.SetPadding(padding, 0, padding, 0);
            this._label.SetTextColor(Natives.Native(button.Destructive ? Palette.Error : Palette.Text1));
            if (button.Small)
                this._label.SetTextSize(Android.Util.ComplexUnitType.Sp, GHOST_SMALL_TEXT);
            this.SetPadding(context.Px(RING_ROOM), room, context.Px(RING_ROOM), room);
            LuxStates.Control(this);
            this.AddView(this._face, new LayoutParams(ViewGroup.LayoutParams.WrapContent, context.Px(height)));
        }

        #endregion
    }

    #endregion
}
