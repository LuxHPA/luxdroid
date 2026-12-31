// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Logging;
using LuxHPA.Output;
using LuxHPA.Player.Configuration;
using LuxHPA.Protocol;

namespace LuxDroid.Core;

/// <summary>
/// The volume of the running player, which the phone owns: whatever volume the music server asks for, the player keeps
/// the one of the phone
/// </summary>
/// <remarks>Every volume is a neutral volume, 0 to 100, converted to dB only at the output, on the device scale of the
/// <see cref="VolumeSteps"/>. On the drivers of Android, which play where Android plays media, the player stays at full
/// scale and the music volume of Android attenuates, from the minimum the app sets it to. On the USB driver the volume
/// keys move the <see cref="VolumeSteps"/>, which the DAC applies on its Feature Unit, the player on the samples
/// otherwise; the player starts at the lowest step, never at full scale. Aligned to the music server, the player of the
/// steps also takes the neutral volume the music server asks for, at its level and at the nearest step, and reports the
/// neutral volume of the keys and of the DAC, which LuxDSP sends the music server. Aligned to the music server on the
/// drivers of Android, the neutral volume the music server asks for goes to the music volume of Android, and the
/// neutral volume of the music volume goes to the music server; the player stays at full scale. A fixed volume stays at
/// full scale: the keys, the pages and the music server change nothing.</remarks>
public sealed class PlayerVolume
{
    #region Class fields

    /// <summary>
    /// Guards the step, the level held and the mute
    /// </summary>
    private readonly Lock _gate = new Lock();

    /// <summary>
    /// The steps of the volume keys
    /// </summary>
    private readonly VolumeSteps _steps;

    /// <summary>
    /// The steps align to the volume of the music server
    /// </summary>
    private readonly bool _align;

    /// <summary>
    /// Who sets the level
    /// </summary>
    private readonly VolumeOwner _owner;

    /// <summary>
    /// Where the changes of the volume are logged
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The step the player set, or the nearest to its level, when it sets one; none while Android attenuates
    /// </summary>
    private uint? _step;

    /// <summary>
    /// The neutral volume the player holds away from its step, as the music server asked for or a USB DAC took on its
    /// own, which the keys go on from; none at the volume of the step
    /// </summary>
    private int? _held;

    /// <summary>
    /// The player plays silence at its step, until a step is applied again, or the app muted the music volume of
    /// Android
    /// </summary>
    private bool _muted;

    #endregion

    #region Constructor

    /// <summary>
    /// The volume of the player that is about to start, which the player takes as its first: at the lowest step when
    /// the player sets the level of the <paramref name="plan"/>, at full scale otherwise. With <paramref name="align"/> the steps align
    /// to the volume of the music server, which takes the lowest step at once, or volume 0 while Android attenuates.
    /// </summary>
    /// <param name="steps">The steps of the volume keys</param>
    /// <param name="plan">How the player sets its volume, and who sets the level</param>
    /// <param name="align">Whether the steps align to the volume of the music server</param>
    /// <param name="logger">Where the changes of the volume are logged</param>
    public PlayerVolume(VolumeSteps steps, VolumePlan plan, bool align, ILogger logger)
    {
        VolumeOwner owner = plan.Owner;

        this._steps = steps;
        this._align = align;
        this._owner = owner;
        this._logger = logger;
        this.Embedder = new EmbedderVolume(this.MusicServerAsked);
        if (owner == VolumeOwner.Steps)
        {
            int volume = steps.Volume(0);
            int gain = steps.Scale.Gain(volume);
            this._step = 0;
            this.Embedder.Set(gain, gain);
            if (align)
                this.Embedder.Report(volume);
            logger.LogInformation("volume set to {Volume}, {Db:F2} dB, step 0 of {Count}", volume, steps.Scale.Db(volume), steps.Count);
        }
        else
        {
            this.Embedder.Set(ProtocolLimits.UnityGainQ16_16, ProtocolLimits.UnityGainQ16_16);
            // The music volume of Android is at its minimum as the player starts
            if (align && owner == VolumeOwner.Android)
                this.Embedder.Report(0);
            logger.LogInformation("volume at full scale: {Who}", owner == VolumeOwner.Fixed ? "the volume is fixed" : "Android attenuates");
        }
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised on a thread of the player, of the output library or of the pages, with the step the player took for the
    /// volume the music server asked for, for the level a USB DAC took on its own or as the Player page asked, which
    /// the volume keys go on from
    /// </summary>
    public event Action<uint>? Followed;

    /// <summary>
    /// Raised on the thread of the change after each change of the step, of the mute or of who sets the volume
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Raised on a thread of the player, while the player aligns to the music server and Android attenuates, with the
    /// neutral volume, 0 to 100, the music server asks for, null when it mutes, which the music volume of Android takes
    /// </summary>
    public event Action<int?>? MusicAsked;

    #endregion

    #region Public methods

    /// <summary>
    /// The level of <paramref name="step"/> in dB: the level of its neutral volume on the device scale
    /// </summary>
    /// <param name="step">The step</param>
    /// <returns>The level</returns>
    public double Db(uint step)
    {
        return this._steps.Scale.Db(this._steps.Volume(step));
    }

    /// <summary>
    /// A volume key asked for <paramref name="target"/>, which the player applies at once and reports for the music
    /// server when aligned to it; a fixed volume takes none
    /// </summary>
    /// <param name="target">The step</param>
    public void Key(uint target)
    {
        if (this.Fixed)
            return;
        lock (this._gate)
        {
            this.Apply(Math.Min(target, this._steps.Count), "volume key");
            this.Report();
        }
        this.Changed?.Invoke();
    }

    /// <summary>
    /// The Player page asked for <paramref name="target"/>, which the player applies at once, reports for the music
    /// server when aligned to it, and the volume keys go on from; a fixed volume takes none
    /// </summary>
    /// <param name="target">The step</param>
    public void Set(uint target)
    {
        uint applied;

        if (this.Fixed)
            return;
        lock (this._gate)
        {
            applied = Math.Min(target, this._steps.Count);
            this.Apply(applied, "Player page");
            this.Report();
        }
        this.Followed?.Invoke(applied);
        this.Changed?.Invoke();
    }

    /// <summary>
    /// The Player page mutes the player, which then plays silence at its step until a step is applied again, or unmutes
    /// it at the level it holds. Where Android attenuates the page mutes the music volume of Android, and the player
    /// keeps that the app did it, while the player stays at full scale.
    /// </summary>
    /// <param name="mute">Whether the player plays silence</param>
    public void Mute(bool mute)
    {
        lock (this._gate)
        {
            uint? current = this._step;
            int gain;

            this._muted = mute;
            if (current is null)
            {
                this._logger.LogInformation("Player page: music volume of Android {What}", mute ? "muted" : "unmuted");
                return;
            }
            gain = mute ? 0 : this._steps.Scale.Gain(this.Held);
            this.Embedder.Set(gain, gain);
            this._logger.LogInformation("Player page: {What} at step {Step} of {Count}", mute ? "muted" : "unmuted", current.Value, this._steps.Count);
        }
        this.Changed?.Invoke();
    }

    /// <summary>
    /// A volume key moved the volume one step in <paramref name="direction"/>, up when positive: from the neutral
    /// volume the player holds, to the first step past it in that direction. The player stays where it is when no step
    /// lies that way; a fixed volume stays at full scale.
    /// </summary>
    /// <param name="direction">Up when positive, down when negative</param>
    /// <returns>The step of the player</returns>
    public uint Adjust(int direction)
    {
        uint? next;

        if (this.Fixed)
            return 0;
        lock (this._gate)
        {
            next = this._steps.Past(this.Held, Math.Sign(direction));
            if (next is null)
                return this._step ?? this._steps.Count;
            this.Apply(next.Value, "volume key");
            this.Report();
        }
        this.Changed?.Invoke();
        return next.Value;
    }

    /// <summary>
    /// The music volume of Android, where Android attenuates, took the neutral <paramref name="volume"/>: aligned to
    /// the music server, the volume goes to the music server. Runs on the main thread.
    /// </summary>
    /// <param name="volume">The neutral volume of the music volume, 0 to 100</param>
    public void Music(int volume)
    {
        lock (this._gate)
        {
            if (!this._align || this._step is not null)
                return;
            this.Embedder.Report(volume);
        }
        this._logger.LogInformation("music volume of Android at volume {Volume}: reported for the music server", volume);
    }

    /// <summary>
    /// A hardware control of the output took <paramref name="volume"/> on its own, as with the keys of a USB DAC, whose
    /// level the output library keeps: the player holds the neutral volume of that level on the device scale, the keys
    /// go on from the step nearest to it, and, aligned to the music server, the neutral volume goes to the music
    /// server. Runs on the service thread of the output library.
    /// </summary>
    /// <param name="volume">The level the control took</param>
    public void DeviceChanged(FollowedVolume volume)
    {
        // Hundredths of a dB; none for a control that reads no level, or reads minus infinity
        int? held = volume.Level.Kind == LevelKind.Decibels && volume.Level.Left != int.MinValue
            ? this._steps.Scale.VolumeOf(volume.Level.Left / 100.0)
            : null;
        uint followed;

        lock (this._gate)
        {
            uint? nearest = held.HasValue ? this._steps.Nearest(held.Value) : this._step;
            if (nearest is null)
            {
                this._logger.LogInformation("the DAC changed its level: no step of the player follows it");
                return;
            }
            this._step = nearest;
            this._held = held;
            followed = nearest.Value;
            if (this._align && held is not null)
                this.Embedder.Report(held.Value);
        }
        this._logger.LogInformation("the DAC changed its level to volume {Volume}: the player follows at step {Step} of {Count}", held, followed, this._steps.Count);
        this.Followed?.Invoke(followed);
        this.Changed?.Invoke();
    }

    #endregion

    #region Internal methods

    /// <summary>
    /// The music server asks for the gains <paramref name="left"/> and <paramref name="right"/> and the neutral
    /// <paramref name="volume"/>, unity and 100 at a fixed output level, through the player, which calls this only
    /// while the player aligns to the music server and not for the levels reported. The player takes from the gains
    /// only gain 0, the music server muting, which mutes it at its step. Otherwise the player that sets the volume
    /// takes the level of the neutral volume on the device scale, capped within the minimum and the maximum of the
    /// steps, and the step nearest to it, and reports a capped volume back to the music server, which takes no level while
    /// it holds the output level fixed. Where Android attenuates, the neutral volume goes to the music volume of Android,
    /// and gain 0 silences it. A fixed volume takes none.
    /// </summary>
    /// <param name="left">The gain of the left channel</param>
    /// <param name="right">The gain of the right channel</param>
    /// <param name="volume">The neutral volume, 0 to 100</param>
    /// <param name="levelFixed">The music server holds the output level fixed</param>
    internal void MusicServerAsked(int left, int right, int volume, bool levelFixed)
    {
        bool silent = Math.Max(left, right) <= 0;
        uint? followed = null;

        if (this.Fixed)
            return;
        lock (this._gate)
        {
            uint? current = this._step;
            // Without a step Android attenuates, with the player at full scale
            if (current is not null && silent)
            {
                this._held = null;
                this._muted = true;
                this.Embedder.Set(0, 0);
                this._logger.LogDebug("music server gain 0: muted at step {Step} of {Count}", current.Value, this._steps.Count);
                followed = current;
            }
            else if (current is not null)
            {
                int held = this._steps.Held(volume);
                int gain = this._steps.Scale.Gain(held);
                this._step = this._steps.Nearest(held);
                this._held = held;
                this._muted = false;
                this.Embedder.Set(gain, gain);
                // The music server shows what plays: LuxDSP marks the volume reported back, which does not return here
                if (held != volume && !levelFixed)
                    this.Embedder.Report(held);
                this._logger.LogDebug("music server volume {Volume}: volume {Held}, {Db:F2} dB, at step {Step} of {Count}", volume, held, this._steps.Scale.Db(held), this._step, this._steps.Count);
                followed = this._step;
            }
        }
        if (followed is null)
        {
            this._logger.LogDebug("music server volume {Volume}, gain {Gain}: to the music volume of Android", volume, silent ? "0" : "above 0");
            this.MusicAsked?.Invoke(silent ? null : volume);
            return;
        }
        this.Followed?.Invoke(followed.Value);
        this.Changed?.Invoke();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Applies <paramref name="target"/> to the player for <paramref name="cause"/>, which leaves the level the player
    /// held away from its step and the mute; under the gate
    /// </summary>
    /// <param name="target">The step</param>
    /// <param name="cause">What asked for the step, for the log</param>
    private void Apply(uint target, string cause)
    {
        int volume = this._steps.Volume(target);
        int gain = this._steps.Scale.Gain(volume);

        this._step = target;
        this._held = null;
        this._muted = false;
        this.Embedder.Set(gain, gain);
        this._logger.LogDebug("{Cause}: step {Step} of {Count}, volume {Volume}, {Db:F2} dB", cause, target, this._steps.Count, volume, this._steps.Scale.Db(volume));
    }

    /// <summary>
    /// Reports the neutral volume of the step the player set for the music server, when the player aligns to it; under
    /// the gate
    /// </summary>
    private void Report()
    {
        uint? current = this._step;

        if (!this._align || current is null)
            return;
        this.Embedder.Report(this._steps.Volume(current.Value));
    }

    #endregion

    #region Properties

    /// <summary>
    /// Whether the player aligns to the volume of the music server
    /// </summary>
    public bool Aligned => this._align;

    /// <summary>
    /// Whether the volume is fixed at full scale
    /// </summary>
    public bool Fixed => this._owner == VolumeOwner.Fixed;

    /// <summary>
    /// The step the player sets; null while Android attenuates with its music volume
    /// </summary>
    public uint? Step
    {
        get
        {
            lock (this._gate)
                return this._step;
        }
    }

    /// <summary>
    /// Whether the player plays silence at its step, or the app muted the music volume of Android
    /// </summary>
    public bool Muted
    {
        get
        {
            lock (this._gate)
                return this._muted;
        }
    }

    /// <summary>
    /// The neutral volume the player goes on from, muted as well: the one it holds away from its step, or the one of its
    /// step. A player that never set a step plays at full scale, the top step.
    /// </summary>
    internal int Held
    {
        get
        {
            lock (this._gate)
                return this._held ?? this._steps.Volume(this._step ?? this._steps.Count);
        }
    }

    /// <summary>
    /// The volume the player applies
    /// </summary>
    public EmbedderVolume Embedder { get; }

    /// <summary>
    /// Steps above the minimum
    /// </summary>
    public uint Count => this._steps.Count;

    #endregion
}
