using LuxHPA.Design.Icons;
using LuxHPA.Design.Tokens;
using LuxDroid.Localization;
using Microsoft.Extensions.Localization;

namespace LuxDroid.Design;

/// <summary>
/// The row of the volume of the player: the mute at the start, <c>volume-2</c> or <c>volume-x</c> while muted; the
/// slider with the level in <c>type.mono</c> at the end; − and + at the sides of the slider for a volume by steps. What
/// the volume offers shows: the row only lays the controls out.
/// </summary>
public abstract class VolumeRow : Grid
{
    #region Constants

    /// <summary>
    /// The width of the level, at the end of the row
    /// </summary>
    private const double LEVEL_WIDTH = 64;

    /// <summary>
    /// How far the touch area of the mute reaches out of the content, so its icon stands 4 dp inside
    /// </summary>
    private const double MUTE_OVERHANG = (LuxSizes.TouchMin - LuxSizes.Icon) / 2 - LuxSpace.Space4;

    #endregion

    #region Class fields

    /// <summary>
    /// The texts of the app, for the names of the controls
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts = IPlatformApplication.Current!.Services.GetRequiredService<IStringLocalizer<AppTexts>>();

    /// <summary>
    /// The mute
    /// </summary>
    private readonly IconButton _mute;

    /// <summary>
    /// A step down
    /// </summary>
    private readonly IconButton _stepDown;

    /// <summary>
    /// A step up
    /// </summary>
    private readonly IconButton _stepUp;

    /// <summary>
    /// The control of the volume, as a tag after the level
    /// </summary>
    private readonly Tag _control = new Tag(string.Empty) { IsVisible = false, VerticalTextAlignment = TextAlignment.Center, Margin = new Thickness(LuxSpace.Space12, 0, 0, 0) };

    /// <summary>
    /// The level
    /// </summary>
    private readonly Label _level = new Label { HorizontalTextAlignment = TextAlignment.End, VerticalTextAlignment = TextAlignment.Center }.Typed(LuxType.Mono);

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the row
    /// </summary>
    protected VolumeRow()
    {
        this._mute = new IconButton(LuxIcons.Volume, this._texts["player.mute"], this.ToggleMute);
        this._stepDown = new IconButton(LuxIcons.Decrease, this._texts["player.volumeDown"], () => this.Step(-1));
        this._stepUp = new IconButton(LuxIcons.Increase, this._texts["player.volumeUp"], () => this.Step(1));
        SemanticProperties.SetDescription(this.Bar, this._texts["settings.volume"]);
        this._level.Themed(Label.TextColorProperty, Palette.Text2);
        this.Margin = new Thickness(-MUTE_OVERHANG, 0, 0, 0);
        this.ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star),
            new ColumnDefinition(GridLength.Auto), new ColumnDefinition(LEVEL_WIDTH), new ColumnDefinition(GridLength.Auto)];
        this.Add(this._mute, 0);
        this.Add(this._stepDown, 1);
        this.Add(this.Bar, 2);
        this.Add(this._stepUp, 3);
        this.Add(this._level, 4);
        this.Add(this._control, 5);
    }

    #endregion

    #region Protected methods

    /// <summary>
    /// Mutes the volume or takes the mute away, at a tap on the mute
    /// </summary>
    protected abstract void ToggleMute();

    /// <summary>
    /// Takes the volume steps up or down, at a tap on + or −
    /// </summary>
    /// <param name="steps">The steps, negative down</param>
    protected abstract void Step(int steps);

    /// <summary>
    /// Shows the controls the volume offers
    /// </summary>
    /// <param name="bar">The slider with the level</param>
    /// <param name="steps">− and +</param>
    protected void Offer(bool bar, bool steps)
    {
        this.Bar.IsVisible = bar;
        this._level.IsVisible = bar;
        this._stepDown.IsVisible = steps;
        this._stepUp.IsVisible = steps;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The slider, over the levels of the scale of the volume
    /// </summary>
    protected Slider Bar { get; } = new Slider();

    /// <summary>
    /// Whether the volume is muted: the mute then takes the mute away
    /// </summary>
    protected bool Muted
    {
        set
        {
            this._mute.Icon = value ? LuxIcons.Muted : LuxIcons.Volume;
            this._mute.Name = this._texts[value ? "player.unmute" : "player.mute"];
        }
    }

    /// <summary>
    /// The control of the volume, as «Hardware», in a tag after the level; null for none
    /// </summary>
    public string? Control
    {
        set
        {
            this._control.Text = value;
            this._control.IsVisible = !string.IsNullOrEmpty(value);
        }
    }

    /// <summary>
    /// The text of the level
    /// </summary>
    protected string? Level
    {
        set { this._level.Text = value; }
    }

    #endregion
}
