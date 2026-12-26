// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Api;
using LuxHPA.Api.Json;
using LuxHPA.Api.Presentation;
using Microsoft.Extensions.Localization;

namespace LuxDroid.Pages.Player;

/// <summary>
/// The signal path as the app words it. The phone shows its device in a step of its own, which ends the path, in place
/// of the device step of LuxDSP; another player ends the path with the device step. While the phone plays on a driver of
/// Android the music volume of Android attenuates, and the step of the phone shows it in place of the volume step of
/// LuxDSP.
/// </summary>
public sealed class PhoneSignalPath : SignalPathDescriber
{
    #region Class fields

    /// <summary>
    /// The texts of the path
    /// </summary>
    private readonly IStringLocalizer<PresentationTexts> _texts;

    /// <summary>
    /// The labels of numbers and rates
    /// </summary>
    private readonly Formats _formats;

    /// <summary>
    /// The path is the one of the phone, whose own step takes the place of the device step
    /// </summary>
    private readonly bool _phone;

    /// <summary>
    /// The phone plays on a driver of Android, whose music volume attenuates
    /// </summary>
    private readonly bool _androidVolume;

    #endregion

    #region Constructor

    /// <summary>
    /// Prepares the description of a path
    /// </summary>
    /// <param name="texts">The texts of the path</param>
    /// <param name="formats">The labels of numbers and rates</param>
    /// <param name="phone">The path is the one of the phone, whose own step takes the place of the device step</param>
    /// <param name="androidVolume">The phone plays on a driver of Android, whose music volume attenuates</param>
    public PhoneSignalPath(IStringLocalizer<PresentationTexts> texts, Formats formats, bool phone, bool androidVolume)
        : base(texts, formats)
    {
        this._texts = texts;
        this._formats = formats;
        this._phone = phone;
        this._androidVolume = androidVolume;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override bool Shows(SignalStep step) =>
        !(this._phone && step.Kind == StepKind.Device) && !(this._androidVolume && step.Kind == StepKind.Volume);

    /// <inheritdoc />
    protected override string EngineName(EngineBackend engine) =>
        engine is EngineBackend.CpuReference ? this._texts["signalPath.cpu"] : base.EngineName(engine);

    /// <inheritdoc />
    protected override string ElementTitle(string kindName, string name) => $"{kindName} · {name}";

    /// <inheritdoc />
    protected override string PlainTitle(SignalStep step) => SnakeCaseEnumConverter<StepKind>.Name(step.Kind);

    /// <inheritdoc />
    protected override string SignedLabel(double db, int digits)
    {
        string sign = db > 0 ? "+" : db < 0 ? "−" : string.Empty;

        return $"{sign}{this._formats.NumberLabel(Math.Abs(db), digits)} dB";
    }

    /// <inheritdoc />
    protected override string CrossfeedLabel(double feedDb) => $"{this._formats.NumberLabel(feedDb, 1)} dB";

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override string? UnknownVolume => "—";

    #endregion
}
