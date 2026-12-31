// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using LuxDroid.Settings;
using LuxHPA.Output;

namespace LuxDroid.Playback;

/// <summary>
/// What the player runs with: LuxDSP, the output and its driver, the volume, the buffers, DSD and the
/// log
/// </summary>
/// <param name="Server">The root of LuxDSP, where the players connect</param>
/// <param name="Name">The name LuxDSP and the music server show</param>
/// <param name="Output">The output the player plays on</param>
/// <param name="Driver">The driver of <paramref name="Output"/> the player plays with</param>
/// <param name="VolumeSteps">The steps of the volume keys above the minimum</param>
/// <param name="VolumeMin">The neutral volume of the lowest step, 0 to 100</param>
/// <param name="VolumeMax">The neutral volume of the top step, 0 to 100</param>
/// <param name="HardwareVolume">On a USB DAC with a volume control of its own, the DAC sets the volume; the player
/// sets it on the samples otherwise</param>
/// <param name="AlignVolume">The steps align to the volume of the music server</param>
/// <param name="RateDelayMs">Silence at a change of sample rate, half before the change and half after it</param>
/// <param name="OutputBufferBytes">Decoded audio the player holds before the output</param>
/// <param name="Dsd">The DSD format the player sends, when the driver carries DSD; null plays PCM only</param>
/// <param name="DsdDelayMs">Silence at a switch between PCM and DSD, half before the switch and half after it</param>
/// <param name="MaxRate">The highest PCM rate the player offers, the server resampling above it; null for no
/// limit</param>
/// <param name="IdleSeconds">Seconds of idle playback before the output closes; 0 keeps it open</param>
public sealed record PlayerSetup(
    Uri Server,
    string Name,
    AndroidOutputInfo Output,
    AndroidDriverInfo Driver,
    uint VolumeSteps,
    int VolumeMin,
    int VolumeMax,
    bool HardwareVolume,
    bool AlignVolume,
    uint RateDelayMs,
    ulong OutputBufferBytes,
    DsdFormat? Dsd,
    uint DsdDelayMs,
    uint? MaxRate,
    ulong IdleSeconds)
{
    #region Public methods

    /// <summary>
    /// What the player runs with from the settings: null without LuxDSP, or while the output or its driver is not among
    /// the outputs, or the driver waits for the access to its DAC
    /// </summary>
    /// <param name="store">The settings of the app</param>
    /// <param name="outputs">The outputs of the phone</param>
    /// <returns>The setup of the player, or null</returns>
    public static PlayerSetup? Of(AppSettingsStore store, PhoneOutputList outputs)
    {
        SourceSettings source = store.Source;
        OutputChoice? chosen;
        AndroidDriverInfo driver;
        VolumeSettings volume;
        AdvancedSettings advanced;

        if (!source.Chosen)
            return null;
        chosen = outputs.ChosenOutput();
        if (chosen is null || chosen.Value.Driver.NeedsPermission)
            return null;
        driver = chosen.Value.Driver;
        volume = store.Volume;
        advanced = store.Advanced;
        return new PlayerSetup(
            source.Server!,
            advanced.PlayerName,
            chosen.Value.Output,
            driver,
            (uint)volume.Steps,
            volume.MinVolume,
            volume.MaxVolume,
            volume.HardwareVolume,
            volume.AlignVolume,
            (uint)store.Output.RateDelayMs,
            (ulong)(advanced.OutputBufferKb * AdvancedSettings.KB),
            DsdChoice.Pick(driver.DsdFormats, store.Output.DsdMode == DsdMode.Dop),
            (uint)store.Output.DsdDelayMs,
            (uint?)store.Output.MaxRate,
            (ulong)store.Output.IdleSeconds);
    }

    /// <summary>
    /// Whether the player of <paramref name="other"/> plays the same way: the outputs and drivers
    /// match by identity, whatever else the catalog reports of them
    /// </summary>
    /// <param name="other">The other setup</param>
    /// <returns>Whether nothing that the player runs with differs</returns>
    public bool SameAs(PlayerSetup other) =>
        this with { Output = other.Output, Driver = other.Driver } == other
        && this.Output.Id == other.Output.Id && this.Driver.Id == other.Driver.Id;

    #endregion
}
