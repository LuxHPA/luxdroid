// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using LuxDroid.Playback;
using LuxDroid.Settings;
using LuxHPA.Api.Presentation;
using Microsoft.Extensions.Localization;
using System.Globalization;
using System.Text.RegularExpressions;

namespace LuxDroid.Localization;

/// <summary>
/// The outputs of the phone, their drivers and the state of its player named in the language of the app: the output
/// library gives the kind of each device and each driver as a code, the names the devices report as they are, and the
/// verification of a playback in English
/// </summary>
public static partial class OutputTexts
{
    #region Public methods

    /// <summary>
    /// The name of the device of <paramref name="output"/>: its kind, the product it reports and, when another device
    /// has the same kind and product, its address or its Android id, as «Speaker» or «USB DAC · DAC name»
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="output">The output</param>
    /// <returns>The name</returns>
    public static string Device(this IStringLocalizer<AppTexts> texts, AndroidOutputInfo output)
    {
        OutputDevice device = output.Device;
        string name = Kind(texts, device);

        if (device.Product is not null)
            name = $"{name} · {device.Product}";
        if (device.Address is not null)
            return $"{name} ({device.Address})";
        return device.DeviceId is int id ? $"{name} (id {id})" : name;
    }

    /// <summary>
    /// The short name of the device of <paramref name="output"/>: the product it reports, or its kind when it reports
    /// none, as «DAC name» or «Speaker»
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="output">The output</param>
    /// <returns>The name</returns>
    public static string DeviceName(this IStringLocalizer<AppTexts> texts, AndroidOutputInfo output)
    {
        return output.Device.Product ?? Kind(texts, output.Device);
    }

    /// <summary>
    /// The name of <paramref name="output"/> as the pages list it: the output of Android with the device where Android
    /// plays media
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="output">The output</param>
    /// <returns>The name</returns>
    public static string Output(this IStringLocalizer<AppTexts> texts, AndroidOutputInfo output)
    {
        return output.Id == OutputSettings.ANDROID_OUTPUT ? texts["output.android", texts.Device(output)] : texts.Device(output);
    }

    /// <summary>
    /// The name of <paramref name="driver"/>
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="driver">The driver</param>
    /// <returns>The name</returns>
    public static string Driver(this IStringLocalizer<AppTexts> texts, AndroidDriverInfo driver)
    {
        return texts[$"output.drivers.{driver.Id}"];
    }

    /// <summary>
    /// The short name of <paramref name="driver"/>, as «AAudio MMAP»
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="driver">The driver</param>
    /// <returns>The name</returns>
    public static string ShortDriver(this IStringLocalizer<AppTexts> texts, AndroidDriverInfo driver)
    {
        return texts[$"output.shortDrivers.{driver.Id}"];
    }

    /// <summary>
    /// The name of the state of the player of the phone
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="state">The state</param>
    /// <returns>The name</returns>
    public static string State(this IStringLocalizer<AppTexts> texts, PlayerState state)
    {
        return state switch
        {
            PlayerState.NoSource => texts["status.noSource"],
            PlayerState.WaitingForOutput => texts["status.waitingOutput"],
            PlayerState.WaitingForAccess => texts["status.waitingAccess"],
            PlayerState.WaitingForLocalNetwork => texts["status.waitingLocalNetwork"],
            PlayerState.Starting => texts["status.starting"],
            PlayerState.Stopped => texts["status.stopped"],
            PlayerState.NotReaching => texts["server.unreachable"],
            PlayerState.Playing => texts["status.playing"],
            PlayerState.Paused => texts["status.paused"],
            _ => texts["status.idle"],
        };
    }

    /// <summary>
    /// The label of the verification of the output library: the certainty, then the gaps of the stream as the library
    /// counts them, as «bit-exact path, 3 underruns»
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="formats">The labels of numbers</param>
    /// <param name="label">The label of the library</param>
    /// <returns>The label</returns>
    public static string Verification(this IStringLocalizer<AppTexts> texts, Formats formats, string label)
    {
        string[] parts = label.Split(", ");

        parts[0] = texts.Labelled("verification.", parts[0]);
        for (int index = 1; index < parts.Length; index++)
        {
            Match gap = GapCount().Match(parts[index]);
            if (gap.Success)
                parts[index] = texts["verification.gap." + gap.Groups[2].Value, formats.NumberLabel(ulong.Parse(gap.Groups[1].Value, CultureInfo.InvariantCulture))];
        }
        return string.Join(", ", parts);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// A gap the output library counts, as «3 underruns»
    /// </summary>
    [GeneratedRegex(@"^(\d+) (packets lost|underruns|frames of silence)$")]
    private static partial Regex GapCount();

    /// <summary>
    /// The kind of <paramref name="device"/>, as «USB DAC»; a type of Android without a kind of its own by its number
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="device">The device</param>
    /// <returns>The kind</returns>
    private static string Kind(IStringLocalizer<AppTexts> texts, OutputDevice device)
    {
        return device.AndroidType is int type ? texts["output.kinds.other", type] : texts[$"output.kinds.{device.Kind}"];
    }

    #endregion
}
