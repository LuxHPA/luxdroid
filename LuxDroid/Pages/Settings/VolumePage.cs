// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Playback;
using LuxDroid.Settings;
using LuxHPA.Protocol;
using System.Globalization;
using LuxDroid.Design;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// The volume keys and who sets the volume. On the output of Android, chosen or automatic, the music volume of Android
/// is the volume, and the page keeps only the alignment to the music server.
/// </summary>
public sealed class VolumePage : SettingsFormPage
{
    #region Class fields

    /// <summary>
    /// Whether the volume steps align to the volume of the music server
    /// </summary>
    private readonly ToggleRow _align;

    /// <summary>
    /// The steps of the volume keys above the minimum
    /// </summary>
    private readonly Select<int> _steps;

    /// <summary>
    /// The neutral volume of step 0
    /// </summary>
    private readonly TextField _minVolume;

    /// <summary>
    /// The neutral volume of the top step
    /// </summary>
    private readonly TextField _maxVolume;

    /// <summary>
    /// Whether the player sets the volume with the control of the DAC; otherwise on the samples
    /// </summary>
    private readonly Select<bool> _control;

    /// <summary>
    /// Whether a silent track on the speaker keeps the volume keys on the player
    /// </summary>
    private readonly ToggleRow _playSilence;

    /// <summary>
    /// Whether each change of the music volume of Android moves the player one step
    /// </summary>
    private readonly ToggleRow _volumeFix;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="settings">The settings</param>
    /// <param name="host">The player of the phone</param>
    public VolumePage(IStringLocalizer<AppTexts> texts, AppSettingsStore settings, LuxDroidHost host)
        : base(texts, settings, texts["settings.volume"], null)
    {
        VolumeSettings volume = settings.Volume;
        this._align = new ToggleRow(texts["volume.align"], volume.AlignVolume);
        List<Choice<int>> steps = new List<Choice<int>>();
        foreach (int count in VolumeSettings.StepCounts)
            steps.Add(new Choice<int>(count, count.ToString(CultureInfo.CurrentCulture)));
        this._steps = new Select<int>(texts["volume.steps"], steps, volume.Steps);
        this._minVolume = new TextField(texts["volume.min"], volume.MinVolume.ToString(CultureInfo.CurrentCulture), Keyboard.Numeric);
        this._maxVolume = new TextField(texts["volume.max"], volume.MaxVolume.ToString(CultureInfo.CurrentCulture), Keyboard.Numeric);
        this._control = new Select<bool>(
            texts["volume.control"],
            new List<Choice<bool>> { new Choice<bool>(true, texts["volume.hardware"]), new Choice<bool>(false, texts["volume.software"]) },
            volume.HardwareVolume);
        this._playSilence = new ToggleRow(texts["volume.playSilence"], volume.PlaySilence);
        this._volumeFix = new ToggleRow(texts["volume.fix"], volume.VolumeFix);
        // The fields left out keep their saved values
        if ((settings.Output.OutputId ?? AutomaticOutput.Pick(host.OutputList.Outputs())?.Output.Id) == OutputSettings.ANDROID_OUTPUT)
        {
            this.AddFields(this._align);
        }
        else
        {
            this.AddFields(this._align, this._steps, new FieldPair(this._minVolume, this._maxVolume), this._control, this._playSilence, this._volumeFix);
        }
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override bool Collect()
    {
        int? max = this.Integer(this._maxVolume, 0, ProtocolLimits.MaxVolume, "errors.volume");
        int? min = this.Integer(this._minVolume, 0, ProtocolLimits.MaxVolume, "errors.volume");
        if (min >= max)
        {
            this._minVolume.Error = this.Texts["errors.volumeRange"];
            min = null;
        }

        if (min is null || max is null)
            return false;

        this.Settings.Save(new VolumeSettings(this._align.On, this._steps.Value, min.Value, max.Value, this._control.Value, this._playSilence.On, this._volumeFix.On));
        return true;
    }

    #endregion
}
