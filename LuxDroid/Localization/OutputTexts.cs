// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using LuxDroid.Settings;
using Microsoft.Extensions.Localization;

namespace LuxDroid.Localization;

/// <summary>
/// The outputs of the phone and their drivers named in the language of the app: the output library gives the kind of
/// each device and each driver as a code, and the names the devices report as they are
/// </summary>
public static class OutputTexts
{
    #region Public methods

    /// <summary>
    /// The name of the device of <paramref name="output"/>: its kind, the product it reports and, when another device
    /// has the same kind and product, its address or its Android id, as «Speaker» or «USB DAC · Topping G5»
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
    /// none, as «Topping G5» or «Speaker»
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

    #endregion

    #region Private methods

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
