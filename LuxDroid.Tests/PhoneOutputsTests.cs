// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using LuxHPA.Output;

namespace LuxDroid.Tests;

/// <summary>
/// The outputs of the phone as the app offers them
/// </summary>
public class PhoneOutputsTests
{
    #region Public methods

    /// <summary>
    /// The output of Android comes first with the drivers of Android of the output of media; each output follows with
    /// its other drivers
    /// </summary>
    [Fact]
    public void TheOutputOfAndroidComesFirstWithTheDriversOfMedia()
    {
        AndroidOutputInfo speaker = Output("speaker", Driver("track", 2));
        AndroidOutputInfo dac = Output("usb:dac", Driver("aaudio", 7), Driver("usb", null));

        PhoneOutputs arranged = PhoneOutputs.Arrange([speaker, dac], device => device == 7);

        Assert.Same(dac, arranged.Media);
        Assert.Equal(2, arranged.Outputs.Count);
        Assert.Equal(PhoneOutputs.ANDROID_OUTPUT, arranged.Outputs[0].Id);
        Assert.Equal("usb:dac", arranged.Outputs[0].Device.Kind);
        Assert.Equal(["aaudio"], arranged.Outputs[0].Drivers.Select(driver => driver.Id));
        Assert.Equal("usb:dac", arranged.Outputs[1].Id);
        Assert.Equal(["usb"], arranged.Outputs[1].Drivers.Select(driver => driver.Id));
    }

    /// <summary>
    /// The first output with a driver on the device of media is the output of media
    /// </summary>
    [Fact]
    public void TheFirstOutputOnTheDeviceOfMediaIsTheOne()
    {
        AndroidOutputInfo first = Output("first", Driver("a", 3));
        AndroidOutputInfo second = Output("second", Driver("b", 3));

        PhoneOutputs arranged = PhoneOutputs.Arrange([first, second], device => device == 3);

        Assert.Same(first, arranged.Media);
        Assert.Single(arranged.Outputs);
    }

    /// <summary>
    /// Without an output of media there is no output of Android, and the outputs without other drivers are left out
    /// </summary>
    [Fact]
    public void WithoutMediaThereIsNoOutputOfAndroid()
    {
        AndroidOutputInfo speaker = Output("speaker", Driver("track", 2));
        AndroidOutputInfo dac = Output("usb:dac", Driver("usb", null));

        PhoneOutputs arranged = PhoneOutputs.Arrange([speaker, dac], _ => false);

        Assert.Null(arranged.Media);
        Assert.Equal(["usb:dac"], arranged.Outputs.Select(output => output.Id));
    }

    #endregion

    #region Private methods

    /// <summary>
    /// An output with <paramref name="drivers"/>
    /// </summary>
    /// <param name="id">The identity and the name of the output</param>
    /// <param name="drivers">Its drivers</param>
    /// <returns>The output</returns>
    private static AndroidOutputInfo Output(string id, params AndroidDriverInfo[] drivers)
    {
        return new AndroidOutputInfo(id, new OutputDevice(id, null, null, null, null), false, drivers);
    }

    /// <summary>
    /// A driver on <paramref name="device"/>
    /// </summary>
    /// <param name="id">The identity of the driver</param>
    /// <param name="device">The Android device it plays on; null for the USB driver</param>
    /// <returns>The driver</returns>
    private static AndroidDriverInfo Driver(string id, int? device)
    {
        return new AndroidDriverInfo(id, device is null ? Backend.AndroidUsb : Backend.AndroidAudioTrack, device, false, []);
    }

    #endregion
}
