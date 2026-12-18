// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxDroid.Settings;
using LuxDroid.Design;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// How the built-in DAC of the phone plays. The driver flags combine: each has its checkbox.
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
    /// The checkbox of each driver flag
    /// </summary>
    private readonly List<FlagCheckbox> _flags = new List<FlagCheckbox>();

    /// <summary>
    /// The format of the track
    /// </summary>
    private readonly Select<BuiltInDacFormat> _format;

    /// <summary>
    /// The buffer of the track
    /// </summary>
    private readonly Select<BuiltInDacBuffer> _buffer;

    /// <summary>
    /// Whether the DAC plays DSD natively
    /// </summary>
    private readonly ToggleRow _nativeDsd;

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
        this._format = new Select<BuiltInDacFormat>(texts["dac.audioFormat"], this.Choices(Enum.GetValues<BuiltInDacFormat>(), "dac.format."), dac.AudioFormat);
        this._buffer = new Select<BuiltInDacBuffer>(texts["dac.buffer"], this.Choices(Enum.GetValues<BuiltInDacBuffer>(), "dac.buffer."), dac.Buffer);
        this._nativeDsd = new ToggleRow(texts["dac.nativeDsd"], dac.NativeDsd);
        // The flags come last, under their header
        this.AddFields(this._format, this._buffer, this._nativeDsd, new GroupHeader(texts["dac.driverFlags"]));
        foreach (BuiltInDacFlags flag in s_flags)
        {
            ToggleRow field = new ToggleRow(texts["dac.flag." + flag], dac.DriverFlags.HasFlag(flag), checkbox: true);
            this._flags.Add(new FlagCheckbox(flag, field));
            this.AddFields(field);
        }
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override bool Collect()
    {
        BuiltInDacFlags driverFlags = BuiltInDacFlags.None;
        foreach (FlagCheckbox flagCheckbox in this._flags)
        {
            if (flagCheckbox.Field.On)
                driverFlags |= flagCheckbox.Flag;
        }

        this.Settings.Save(new BuiltInDacSettings(driverFlags, this._format.Value, this._buffer.Value, this._nativeDsd.On));
        return true;
    }

    #endregion

    #region Nested types

    /// <summary>
    /// A driver flag with its checkbox
    /// </summary>
    /// <param name="Flag">The driver flag</param>
    /// <param name="Field">Its checkbox</param>
    private sealed record FlagCheckbox(BuiltInDacFlags Flag, ToggleRow Field);

    #endregion
}
