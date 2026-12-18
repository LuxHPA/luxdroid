// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using LuxHPA.Output;

namespace LuxDroid.Tests;

/// <summary>
/// The output and the driver the player takes in the automatic mode
/// </summary>
public class AutomaticOutputTests
{
    #region Public methods

    /// <summary>
    /// A connected DAC the app has access to plays on the USB driver
    /// </summary>
    [Fact]
    public void AConnectedDacWithAccessPlaysOnTheUsbDriver()
    {
        AndroidOutputInfo phone = Output("android", Driver(Backend.AndroidBuiltInDac), Driver(Backend.AndroidAudioTrack));
        AndroidOutputInfo dac = Output("usb:dac", Driver(Backend.AndroidUsb));

        OutputChoice? picked = AutomaticOutput.Pick([phone, dac]);

        Assert.NotNull(picked);
        Assert.Same(dac, picked.Value.Output);
        Assert.Equal(Backend.AndroidUsb, picked.Value.Driver.Backend);
    }

    /// <summary>
    /// A DAC that waits for the access leaves the output of the phone
    /// </summary>
    [Fact]
    public void ADacWaitingForAccessLeavesThePhone()
    {
        AndroidOutputInfo phone = Output("android", Driver(Backend.AndroidAudioTrack));
        AndroidOutputInfo dac = Output("usb:dac", Driver(Backend.AndroidUsb, needsPermission: true));

        OutputChoice? picked = AutomaticOutput.Pick([phone, dac]);

        Assert.NotNull(picked);
        Assert.Same(phone, picked.Value.Output);
        Assert.Equal(Backend.AndroidAudioTrack, picked.Value.Driver.Backend);
    }

    /// <summary>
    /// The phone plays on its built-in DAC when the model has it
    /// </summary>
    [Fact]
    public void ThePhonePlaysOnTheBuiltInDacWhenTheModelHasIt()
    {
        AndroidOutputInfo phone = Output("android", Driver(Backend.AndroidBuiltInDac), Driver(Backend.AndroidAAudioShared), Driver(Backend.AndroidAudioTrack));

        Assert.Equal(Backend.AndroidBuiltInDac, AutomaticOutput.Pick([phone])!.Value.Driver.Backend);
    }

    /// <summary>
    /// Without the built-in DAC the phone plays on the first driver of Android
    /// </summary>
    [Fact]
    public void WithoutTheBuiltInDacThePhonePlaysOnTheFirstDriverOfAndroid()
    {
        AndroidOutputInfo phone = Output("android", Driver(Backend.AndroidAAudioShared), Driver(Backend.AndroidAudioTrack));

        Assert.Equal(Backend.AndroidAAudioShared, AutomaticOutput.Pick([phone])!.Value.Driver.Backend);
    }

    /// <summary>
    /// Without an output that plays, nothing is taken
    /// </summary>
    [Fact]
    public void NoOutputsTakeNothing()
    {
        Assert.Null(AutomaticOutput.Pick([]));
        Assert.Null(AutomaticOutput.Pick([Output("usb:dac", Driver(Backend.AndroidUsb, needsPermission: true))]));
    }

    #endregion

    #region Private methods

    /// <summary>
    /// An output with <paramref name="drivers"/>
    /// </summary>
    /// <param name="id">The identity of the output</param>
    /// <param name="drivers">Its drivers</param>
    /// <returns>The output</returns>
    private static AndroidOutputInfo Output(string id, params AndroidDriverInfo[] drivers)
    {
        return new AndroidOutputInfo(id, new OutputDevice(id, null, null, null, null), false, drivers);
    }

    /// <summary>
    /// A driver of <paramref name="backend"/>
    /// </summary>
    /// <param name="backend">The backend</param>
    /// <param name="needsPermission">Whether it waits for the access to its device</param>
    /// <returns>The driver</returns>
    private static AndroidDriverInfo Driver(Backend backend, bool needsPermission = false)
    {
        return new AndroidDriverInfo(backend.ToString(), backend, backend == Backend.AndroidUsb ? null : 1, needsPermission, []);
    }

    #endregion
}
