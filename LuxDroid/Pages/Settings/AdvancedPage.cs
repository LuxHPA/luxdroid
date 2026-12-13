using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Localization;
using LuxDroid.Settings;
using LuxDroid.Theme;
using System.Text;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// The name of the player, its audio buffer, its log and the theme of the app
/// </summary>
public sealed class AdvancedPage : SettingsFormPage
{
    #region Class fields

    /// <summary>
    /// The name of the player
    /// </summary>
    private readonly TextField _playerName;

    /// <summary>
    /// The audio buffer of the player, in MB
    /// </summary>
    private readonly ChoiceField<long> _outputBuffer;

    /// <summary>
    /// The level of the log
    /// </summary>
    private readonly ChoiceField<LogLevel> _logLevel;

    /// <summary>
    /// The theme of the app
    /// </summary>
    private readonly ChoiceField<ThemeSetting> _theme;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="settings">The settings</param>
    public AdvancedPage(IStringLocalizer<AppTexts> texts, AppSettingsStore settings)
        : base(texts, settings, texts["settings.advanced"], null)
    {
        AdvancedSettings advanced = settings.Advanced;
        this._playerName = new TextField(texts["advanced.playerName"], advanced.PlayerName);
        List<Choice<long>> buffers = new List<Choice<long>>();
        foreach (long mb in AdvancedSettings.OutputBuffersMb)
            buffers.Add(new Choice<long>(mb, texts["common.megabytes", mb]));
        // A buffer saved outside the choices shows as the nearest one
        this._outputBuffer = new ChoiceField<long>(
            texts["advanced.outputBuffer"], buffers,
            AdvancedSettings.OutputBuffersMb.MinBy(mb => Math.Abs(mb * AdvancedSettings.KB - advanced.OutputBufferKb)));
        this._logLevel = new ChoiceField<LogLevel>(texts["advanced.logLevel"], this.Choices(AdvancedSettings.LogLevels, "advanced.log."), advanced.LogLevel);
        this._theme = new ChoiceField<ThemeSetting>(texts["advanced.theme"], this.Choices(Enum.GetValues<ThemeSetting>(), "advanced.theme."), advanced.Theme);
        this.AddFields(this._playerName, this._outputBuffer, this._logLevel, this._theme);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override bool Collect()
    {
        string name = this._playerName.Text;
        // The player takes at most MAX_NAME_BYTES bytes of UTF-8 and no control character
        bool nameValid = !string.IsNullOrEmpty(name) && Encoding.UTF8.GetByteCount(name) <= AdvancedSettings.MAX_NAME_BYTES && !name.Any(char.IsControl);
        if (string.IsNullOrEmpty(name))
        {
            this._playerName.Error = this.Texts["errors.required"].Value;
        }
        else
        {
            this._playerName.Error = nameValid ? null : this.Texts["errors.name"].Value;
        }

        if (!nameValid)
            return false;

        ThemeSetting previous = this.Settings.Advanced.Theme;
        this.Settings.Save(new AdvancedSettings(name, this._outputBuffer.Value * AdvancedSettings.KB, this._logLevel.Value, this._theme.Value));
        // Android creates the activity again in the new theme
        if (this._theme.Value != previous)
            NightMode.Apply(this._theme.Value);
        return true;
    }

    #endregion
}
