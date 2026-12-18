// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Output;

namespace LuxDroid.Core;

/// <summary>
/// An output of the phone and the driver that plays on it
/// </summary>
/// <param name="Output">The output</param>
/// <param name="Driver">The driver of the output</param>
public readonly record struct OutputChoice(AndroidOutputInfo Output, AndroidDriverInfo Driver);

/// <summary>
/// The output and the driver the player takes in the automatic mode, while the user has chosen none: a connected USB
/// DAC the app has access to on the USB driver, otherwise the output where Android plays media on its most direct driver
/// </summary>
public static class AutomaticOutput
{
    #region Public methods

    /// <summary>
    /// The output and the driver of the automatic mode among <paramref name="outputs"/>: the first USB driver that does
    /// not wait for the access to its DAC, otherwise the first driver of the output of the drivers of Android, which the
    /// output library lists the most direct first, the built-in DAC of the phone when the model has it
    /// </summary>
    /// <param name="outputs">The outputs of the phone, each with the drivers that play on it</param>
    /// <returns>The output and its driver, or null when no output plays</returns>
    public static OutputChoice? Pick(IReadOnlyList<AndroidOutputInfo> outputs)
    {
        // Indexed, so that each reading of the state allocates nothing
        for (int index = 0; index < outputs.Count; index++)
        {
            AndroidOutputInfo output = outputs[index];
            for (int at = 0; at < output.Drivers.Count; at++)
            {
                AndroidDriverInfo driver = output.Drivers[at];
                if (driver.Backend == Backend.AndroidUsb && !driver.NeedsPermission)
                    return new OutputChoice(output, driver);
            }
        }
        for (int index = 0; index < outputs.Count; index++)
        {
            AndroidOutputInfo output = outputs[index];
            if (output.Drivers.Count > 0 && output.Drivers[0].AndroidDevice is not null)
                return new OutputChoice(output, output.Drivers[0]);
        }
        return null;
    }

    #endregion
}
