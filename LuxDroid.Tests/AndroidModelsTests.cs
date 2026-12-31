// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using LuxHPA.Output;
using System.Text.Json;

namespace LuxDroid.Tests;

/// <summary>
/// The JSON the app exchanges with the Android drivers of the output library
/// </summary>
public class AndroidModelsTests
{
    #region Public methods

    /// <summary>
    /// A USB buffer is an object of one member, in milliseconds or in frames, both ways
    /// </summary>
    [Fact]
    public void AUsbBufferIsAnObjectOfOneMember()
    {
        AndroidConfiguration configuration = new AndroidConfiguration(Usb: new UsbOptions(new UsbBuffer(UsbBufferUnit.Ms, 20), UsbPackets.Large, UsbBusSpeed.High, 100));
        string json = JsonSerializer.Serialize(configuration, AndroidJsonContext.Default.AndroidConfiguration);
        AndroidConfiguration? read = JsonSerializer.Deserialize(json.Replace("\"ms\"", "\"frames\""), AndroidJsonContext.Default.AndroidConfiguration);

        Assert.Equal("{\"usb\":{\"buffer\":{\"ms\":20},\"packets\":\"large\",\"busSpeed\":\"high\",\"warmUpMs\":100}}", json);
        Assert.Equal(new UsbBuffer(UsbBufferUnit.Frames, 20), read!.Usb!.Buffer);
    }

    /// <summary>
    /// A USB buffer of another unit or of another shape does not read
    /// </summary>
    [Fact]
    public void AUsbBufferOfAnotherUnitOrShapeFails()
    {
        JsonException unknown = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize(ConfigurationJson("{\"us\":20}"), AndroidJsonContext.Default.AndroidConfiguration));
        JsonException malformed = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize(ConfigurationJson("{\"ms\":20,\"frames\":5}"), AndroidJsonContext.Default.AndroidConfiguration));

        Assert.Equal("unknown USB buffer unit us", unknown.Message);
        Assert.Equal("a USB buffer is {\"ms\": n} or {\"frames\": n}", malformed.Message);
    }

    /// <summary>
    /// The outputs read the backend and the DSD formats of their drivers as the codes of the library
    /// </summary>
    [Fact]
    public void TheDriversReadTheirCodes()
    {
        IReadOnlyList<AndroidOutputInfo>? outputs = JsonSerializer.Deserialize(
            """
            [{"id":"usb",
              "device":{"kind":"usbDac","androidType":null,"product":"DAC","address":null,"deviceId":null},
              "builtInDac":false,
              "drivers":[
                {"id":"usb","backend":6,"androidDevice":null,"needsPermission":false,"dsdFormats":[13,5]}]}]
            """,
            AndroidJsonContext.Default.IReadOnlyListAndroidOutputInfo);
        AndroidDriverInfo driver = Assert.Single(Assert.Single(outputs!).Drivers);

        Assert.Equal(Backend.AndroidUsb, driver.Backend);
        Assert.Equal([DsdFormat.DopPacked24Le, DsdFormat.U32Le], driver.DsdFormats);
    }

    /// <summary>
    /// A verification reads its certainty by name, its gaps as numbers and its facts as two-string arrays, and fails on
    /// a fact of another shape
    /// </summary>
    [Fact]
    public void AVerificationReadsItsTypedValues()
    {
        Verification verification = Verification.Parse(VerificationJson("[\"Rate\",\"44100 Hz\"]"));
        JsonException malformed = Assert.Throws<JsonException>(() => Verification.Parse(VerificationJson("[\"Rate\",\"44100 Hz\",\"48000 Hz\"]")));

        Assert.Equal([new SpecItem("Rate", "44100 Hz")], verification.Facts);
        Assert.Equal(Certainty.BitExactWithGaps, verification.Certainty);
        Assert.Equal(new Gaps(2, 3), verification.Gaps);
        Assert.Equal("a specification is an array of two strings", malformed.Message);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The JSON of a configuration of the USB driver with <paramref name="buffer"/>
    /// </summary>
    /// <param name="buffer">The JSON of the buffer</param>
    /// <returns>The configuration</returns>
    private static string ConfigurationJson(string buffer)
    {
        return "{\"usb\":{\"buffer\":" + buffer + ",\"packets\":\"default\",\"busSpeed\":\"automatic\",\"warmUpMs\":0}}";
    }

    /// <summary>
    /// The JSON of a verification with the one fact <paramref name="fact"/>
    /// </summary>
    /// <param name="fact">The JSON of the fact</param>
    /// <returns>The verification</returns>
    private static string VerificationJson(string fact)
    {
        return "{\"certainty\":\"bitExactWithGaps\",\"gaps\":{\"lostPackets\":2,\"underruns\":3},\"reasons\":[\"exclusive\"],\"facts\":[" + fact + "],\"hardwareVolume\":null}";
    }

    #endregion
}
