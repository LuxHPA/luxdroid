// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

namespace LuxDroid.Core;

/// <summary>
/// The outputs of the phone as the app offers them: first the output of Android, <see cref="ANDROID_OUTPUT"/>, with
/// the drivers of Android of the output where Android plays media, then each output with its other drivers
/// </summary>
/// <param name="Outputs">The outputs, each with the drivers that play on it</param>
/// <param name="Media">The output where Android plays media, as the output library lists it; null while none is
/// listed</param>
public sealed record PhoneOutputs(List<AndroidOutputInfo> Outputs, AndroidOutputInfo? Media)
{
    #region Constants

    /// <summary>
    /// The identity of the output where Android plays media, whatever device that is: the drivers of Android play
    /// there and follow it
    /// </summary>
    public const string ANDROID_OUTPUT = "android";

    #endregion

    #region Public methods

    /// <summary>
    /// The outputs of <paramref name="listed"/> as the app offers them. The output where Android plays media is the
    /// first one with a driver of Android on a device that <paramref name="isMediaDevice"/> tells of media.
    /// </summary>
    /// <param name="listed">The outputs as the output library lists them</param>
    /// <param name="isMediaDevice">Whether Android plays media on an Android device</param>
    /// <returns>The outputs</returns>
    public static PhoneOutputs Arrange(IReadOnlyList<AndroidOutputInfo> listed, Func<int, bool> isMediaDevice)
    {
        List<AndroidOutputInfo> shown = new List<AndroidOutputInfo>(listed.Count + 1);
        AndroidOutputInfo? media = null;

        foreach (AndroidOutputInfo output in listed)
        {
            foreach (AndroidDriverInfo driver in output.Drivers)
            {
                if (driver.AndroidDevice is not null && isMediaDevice(driver.AndroidDevice.Value))
                {
                    media = output;
                    break;
                }
            }
            if (media is not null)
                break;
        }

        if (media is not null)
        {
            List<AndroidDriverInfo> androidDrivers = new List<AndroidDriverInfo>(media.Drivers.Count);
            foreach (AndroidDriverInfo driver in media.Drivers)
            {
                if (driver.AndroidDevice is not null)
                    androidDrivers.Add(driver);
            }
            shown.Add(media with { Id = ANDROID_OUTPUT, Drivers = androidDrivers });
        }
        foreach (AndroidOutputInfo output in listed)
        {
            List<AndroidDriverInfo> otherDrivers = new List<AndroidDriverInfo>(output.Drivers.Count);
            foreach (AndroidDriverInfo driver in output.Drivers)
            {
                if (driver.AndroidDevice is null)
                    otherDrivers.Add(driver);
            }
            if (otherDrivers.Count > 0)
                shown.Add(output with { Drivers = otherDrivers });
        }
        return new PhoneOutputs(shown, media);
    }

    #endregion
}
