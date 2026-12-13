using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxDroid.Settings;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// How the built-in DAC of the phone plays. The driver flags combine: each has its switch.
/// </summary>
public sealed class BuiltInDacPage : SettingsFormPage
{
    #region Static fields

    /// <summary>
    /// The driver flags the page offers, in order
    /// </summary>
    private static readonly BuiltInDacFlags[] s_flags = new BuiltInDacFlags[] { BuiltInDacFlags.Direct, BuiltInDacFlags.DirectPcm, BuiltInDacFlags.Mqa };

    #endregion

    #region Class fields

    /// <summary>
    /// The switch of each driver flag
    /// </summary>
    private readonly List<FlagSwitch> _flags = new List<FlagSwitch>();

    /// <summary>
    /// The format of the track
    /// </summary>
    private readonly ChoiceField<BuiltInDacFormat> _format;

    /// <summary>
    /// The buffer of the track
    /// </summary>
    private readonly ChoiceField<BuiltInDacBuffer> _buffer;

    /// <summary>
    /// Whether the DAC plays DSD natively
    /// </summary>
    private readonly SwitchField _nativeDsd;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="settings">The settings</param>
    public BuiltInDacPage(IStringLocalizer<AppTexts> texts, AppSettingsStore settings)
        : base(texts, settings, texts["settings.builtInDac"], null)
    {
        BuiltInDacSettings dac = settings.BuiltInDac;
        this._format = new ChoiceField<BuiltInDacFormat>(texts["dac.audioFormat"], this.Choices(Enum.GetValues<BuiltInDacFormat>(), "dac.format."), dac.AudioFormat);
        this._buffer = new ChoiceField<BuiltInDacBuffer>(texts["dac.buffer"], this.Choices(Enum.GetValues<BuiltInDacBuffer>(), "dac.buffer."), dac.Buffer);
        this._nativeDsd = new SwitchField(texts["dac.nativeDsd"], dac.NativeDsd);
        this.AddFields(FormLook.Secondary(texts["dac.driverFlags"]));
        foreach (BuiltInDacFlags flag in s_flags)
        {
            SwitchField field = new SwitchField(texts["dac.flag." + flag], dac.DriverFlags.HasFlag(flag));
            this._flags.Add(new FlagSwitch(flag, field));
            this.AddFields(field);
        }
        this.AddFields(this._format, this._buffer, this._nativeDsd);
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override bool Collect()
    {
        BuiltInDacFlags driverFlags = BuiltInDacFlags.None;
        foreach (FlagSwitch flagSwitch in this._flags)
        {
            if (flagSwitch.Field.On)
                driverFlags |= flagSwitch.Flag;
        }

        this.Settings.Save(new BuiltInDacSettings(driverFlags, this._format.Value, this._buffer.Value, this._nativeDsd.On));
        return true;
    }

    #endregion

    #region Nested types

    /// <summary>
    /// A driver flag with its switch
    /// </summary>
    /// <param name="Flag">The driver flag</param>
    /// <param name="Field">Its switch</param>
    private sealed record FlagSwitch(BuiltInDacFlags Flag, SwitchField Field);

    #endregion
}
