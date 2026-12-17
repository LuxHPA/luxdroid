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
        string name = device.AndroidType is int type ? texts["output.kinds.other", type] : texts[$"output.kinds.{device.Kind}"];

        if (device.Product is not null)
            name = $"{name} · {device.Product}";
        if (device.Address is not null)
            return $"{name} ({device.Address})";
        return device.DeviceId is int id ? $"{name} (id {id})" : name;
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

    #endregion
}
