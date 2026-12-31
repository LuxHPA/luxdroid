// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Output;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LuxDroid.Core;

/// <summary>
/// An output of the phone as the Android drivers of the output library list it, with the drivers that play on it
/// </summary>
/// <param name="Id">The identity of the output, which stays across connections</param>
/// <param name="Device">The device of the output, which the app names</param>
/// <param name="BuiltInDac">The built-in DAC of the phone plays on the output</param>
/// <param name="Drivers">The drivers that play on the output, or will once the user grants access to its device, the
/// most direct first</param>
public sealed record AndroidOutputInfo(string Id, OutputDevice Device, bool BuiltInDac, IReadOnlyList<AndroidDriverInfo> Drivers);

/// <summary>
/// The device of an output as the output library describes it: its kind as a code, and what tells it from the other
/// devices of the same kind
/// </summary>
/// <param name="Kind">What the device is: <c>builtInDac</c> for the built-in DAC of the phone, <c>usbDac</c> for a USB
/// DAC, the code of its Android type otherwise, as <c>speaker</c>; <c>other</c> for an Android type the library does
/// not name</param>
/// <param name="AndroidType">The Android type of a device of kind <c>other</c>, <c>AudioDeviceInfo.TYPE_*</c></param>
/// <param name="Product">The product name the device reports, or the vendor and product ids of a USB DAC that reports
/// none</param>
/// <param name="Address">The address of the device, when another device has the same kind and product name</param>
/// <param name="DeviceId">The Android id of the device, when another device has the same kind and product name and the
/// device has no address</param>
public sealed record OutputDevice(string Kind, int? AndroidType, string? Product, string? Address, int? DeviceId);

/// <summary>
/// A driver of an output
/// </summary>
/// <param name="Id">The identity of the driver, which the app names</param>
/// <param name="Backend">The backend of the output library that selects the driver</param>
/// <param name="AndroidDevice">The Android device the driver plays on, where the music volume of Android attenuates; null
/// for the USB driver, which sets the volume itself</param>
/// <param name="NeedsPermission">The driver plays once the user grants access to the device</param>
/// <param name="DsdFormats">The DSD formats the driver plays</param>
public sealed record AndroidDriverInfo(
    string Id, Backend Backend, int? AndroidDevice, bool NeedsPermission, IReadOnlyList<DsdFormat> DsdFormats);

/// <summary>
/// A titled group of specifications of an output
/// </summary>
/// <param name="Title">The title</param>
/// <param name="Items">The specifications, in order</param>
public sealed record SpecSection(string Title, IReadOnlyList<SpecItem> Items);

/// <summary>
/// A specification or a fact: a name and its value, a two-string array in JSON
/// </summary>
/// <param name="Key">The name</param>
/// <param name="Value">The value</param>
[JsonConverter(typeof(SpecItemConverter))]
public readonly record struct SpecItem(string Key, string Value);

/// <summary>
/// How certain it is that playback is bit-perfect
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<Certainty>))]
public enum Certainty
{
    /// <summary>
    /// The library drives the DAC itself
    /// </summary>
    [JsonStringEnumMemberName("bitPerfectGuaranteed")]
    BitPerfectGuaranteed,
    /// <summary>
    /// Android set the bit-perfect mixer behavior on the device and the track matches it
    /// </summary>
    [JsonStringEnumMemberName("bitPerfectByAndroid")]
    BitPerfectByAndroid,
    /// <summary>
    /// The samples reach the DAC in an exact format, in a stream with gaps
    /// </summary>
    [JsonStringEnumMemberName("bitExactWithGaps")]
    BitExactWithGaps,
    /// <summary>
    /// The stream reaches the HAL without the Android mixer
    /// </summary>
    [JsonStringEnumMemberName("directToHal")]
    DirectToHal,
    /// <summary>
    /// The samples may be mixed or resampled
    /// </summary>
    [JsonStringEnumMemberName("mixedOrResampledPossible")]
    MixedOrResampledPossible,
}

/// <summary>
/// The gaps of a stream: audio that did not reach the DAC, or reached it late
/// </summary>
/// <param name="LostPackets">Packets that failed on the bus or went out shorter than queued</param>
/// <param name="Underruns">Times the output ran dry and played silence</param>
public readonly record struct Gaps(ulong LostPackets, ulong Underruns);

/// <summary>
/// What the open driver of an output granted: how certain it is that playback is bit-perfect, why, the facts that decide
/// it and the hardware volume of a USB DAC
/// </summary>
/// <param name="Certainty">The certainty</param>
/// <param name="Gaps">The gaps of the stream</param>
/// <param name="Reasons">The facts that decide the certainty</param>
/// <param name="Facts">What Android or the DAC granted: rate, format, sharing and performance mode, routed device, live
/// statistics</param>
/// <param name="HardwareVolume">The hardware volume of the USB DAC, while the USB driver plays on one that has it</param>
public sealed record Verification(
    Certainty Certainty, Gaps Gaps, IReadOnlyList<string> Reasons, IReadOnlyList<SpecItem> Facts,
    HardwareVolume? HardwareVolume)
{
    #region Public methods

    /// <summary>
    /// Reads the verification an Android output gives as JSON
    /// </summary>
    /// <param name="json">The JSON of <c>AndroidOutput.Verify</c></param>
    /// <returns>The verification</returns>
    public static Verification Parse(string json)
    {
        return JsonSerializer.Deserialize(json, AndroidJsonContext.Default.Verification) ?? throw new JsonException("The output library verified null");
    }

    #endregion
}

/// <summary>
/// The hardware volume of a USB DAC: the Feature Unit on its playback path. The values are what the DAC reads back; null
/// when it does not report them
/// </summary>
/// <param name="HasVolume">The DAC has a volume control</param>
/// <param name="HasMute">The DAC has a mute control</param>
/// <param name="MinDb">The lowest level, in dB</param>
/// <param name="MaxDb">The highest level, in dB</param>
/// <param name="StepDb">The step between levels, in dB</param>
/// <param name="Db">The level, in dB</param>
/// <param name="Muted">The mute</param>
public sealed record HardwareVolume(
    bool HasVolume, bool HasMute, double? MinDb, double? MaxDb, double? StepDb, double? Db, bool? Muted);

/// <summary>
/// What the Android drivers apply: each member that is set
/// </summary>
/// <param name="Usb">How the USB driver streams, for the streams that start next</param>
/// <param name="BuiltInDac">How the built-in DAC plays, for the streams that open next</param>
/// <param name="Chosen">The output and the driver the app chose: the USB driver reads the DAC of the output only when it
/// is the chosen driver. <see cref="ChosenDriver.None"/> clears the choice</param>
public sealed record AndroidConfiguration(UsbOptions? Usb = null, BuiltInDacOptions? BuiltInDac = null, ChosenDriver? Chosen = null);

/// <summary>
/// The output and the driver the app chose
/// </summary>
/// <param name="Output">The identity of the output; empty for no choice</param>
/// <param name="Backend">The backend of the driver, for an output</param>
public sealed record ChosenDriver(string Output, Backend? Backend)
{
    #region Properties

    /// <summary>
    /// No output is chosen: the USB driver reads no DAC
    /// </summary>
    public static ChosenDriver None { get; } = new ChosenDriver("", null);

    #endregion
}

/// <summary>
/// How the USB driver streams
/// </summary>
/// <param name="Buffer">Audio queued in the kernel ahead of the DAC</param>
/// <param name="Packets">How the queue is cut into URBs</param>
/// <param name="BusSpeed">The bus speed of a device whose speed the kernel does not report</param>
/// <param name="WarmUpMs">Milliseconds of silence a stream plays before the audio, while the DAC locks on it</param>
public sealed record UsbOptions(UsbBuffer Buffer, UsbPackets Packets, UsbBusSpeed BusSpeed, uint WarmUpMs);

/// <summary>
/// Audio queued in the kernel ahead of the DAC: <c>{"ms": n}</c> or <c>{"frames": n}</c> in JSON
/// </summary>
/// <param name="Unit">What <paramref name="Value"/> counts</param>
/// <param name="Value">Milliseconds or frames</param>
[JsonConverter(typeof(UsbBufferConverter))]
public readonly record struct UsbBuffer(UsbBufferUnit Unit, uint Value);

/// <summary>
/// What a <see cref="UsbBuffer"/> counts
/// </summary>
public enum UsbBufferUnit
{
    /// <summary>
    /// Milliseconds
    /// </summary>
    Ms,
    /// <summary>
    /// Frames
    /// </summary>
    Frames,
}

/// <summary>
/// How the queue of a USB stream is cut into URBs
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<UsbPackets>))]
public enum UsbPackets
{
    /// <summary>
    /// URBs of up to 32 KiB at the largest packets, from 4 ms to 16 ms long
    /// </summary>
    [JsonStringEnumMemberName("default")]
    Default,
    /// <summary>
    /// Fewer URBs with more packets each
    /// </summary>
    [JsonStringEnumMemberName("large")]
    Large,
    /// <summary>
    /// One packet in each URB
    /// </summary>
    [JsonStringEnumMemberName("one")]
    One,
    /// <summary>
    /// Two packets in each URB
    /// </summary>
    [JsonStringEnumMemberName("two")]
    Two,
}

/// <summary>
/// The bus speed of a device whose speed the kernel does not report
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<UsbBusSpeed>))]
public enum UsbBusSpeed
{
    /// <summary>
    /// As the descriptors of the device suggest
    /// </summary>
    [JsonStringEnumMemberName("automatic")]
    Automatic,
    /// <summary>
    /// Full speed
    /// </summary>
    [JsonStringEnumMemberName("full")]
    Full,
    /// <summary>
    /// High speed
    /// </summary>
    [JsonStringEnumMemberName("high")]
    High,
}

/// <summary>
/// How the built-in DAC plays
/// </summary>
/// <param name="DriverFlags">The <c>audio_output_flags_t</c> the user chose, 0 for those of the model</param>
/// <param name="AudioFormat">The <c>audio_format_t</c> the user chose, 0 for the one of the model</param>
/// <param name="Buffer">Milliseconds when negative, frames otherwise</param>
/// <param name="NativeDsd">Native DSD on the players that take it</param>
public sealed record BuiltInDacOptions(uint DriverFlags, uint AudioFormat, int Buffer, bool NativeDsd);

/// <summary>
/// Reads and writes a <see cref="SpecItem"/> as a two-string array
/// </summary>
internal sealed class SpecItemConverter : JsonConverter<SpecItem>
{
    #region Constants

    /// <summary>
    /// The error of JSON that is not a specification
    /// </summary>
    private const string MALFORMED = "a specification is an array of two strings";

    #endregion

    #region Public methods

    /// <inheritdoc/>
    public override SpecItem Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        string? key;
        string? value;

        if (reader.TokenType != JsonTokenType.StartArray || !reader.Read())
            throw new JsonException(MALFORMED);
        key = reader.GetString();
        reader.Read();
        value = reader.GetString();
        if (key is null || value is null || !reader.Read() || reader.TokenType != JsonTokenType.EndArray)
            throw new JsonException(MALFORMED);
        return new SpecItem(key, value);
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, SpecItem value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteStringValue(value.Key);
        writer.WriteStringValue(value.Value);
        writer.WriteEndArray();
    }

    #endregion
}

/// <summary>
/// Reads and writes a <see cref="UsbBuffer"/> as an object of one member, <c>ms</c> or <c>frames</c>
/// </summary>
internal sealed class UsbBufferConverter : JsonConverter<UsbBuffer>
{
    #region Constants

    /// <summary>
    /// The error of JSON that is not a USB buffer
    /// </summary>
    private const string MALFORMED = "a USB buffer is {\"ms\": n} or {\"frames\": n}";

    #endregion

    #region Public methods

    /// <inheritdoc/>
    public override UsbBuffer Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        string? name;
        UsbBufferUnit unit;
        uint value;

        if (reader.TokenType != JsonTokenType.StartObject || !reader.Read() || reader.TokenType != JsonTokenType.PropertyName)
            throw new JsonException(MALFORMED);
        name = reader.GetString();
        switch (name)
        {
            case "ms":
                unit = UsbBufferUnit.Ms;
                break;
            case "frames":
                unit = UsbBufferUnit.Frames;
                break;
            default:
                throw new JsonException($"unknown USB buffer unit {name}");
        }
        reader.Read();
        value = reader.GetUInt32();
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndObject)
            throw new JsonException(MALFORMED);
        return new UsbBuffer(unit, value);
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, UsbBuffer value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber(value.Unit == UsbBufferUnit.Ms ? "ms" : "frames", value.Value);
        writer.WriteEndObject();
    }

    #endregion
}

/// <summary>
/// The JSON of the Android drivers of the output library: camelCase names, nulls left out of what the app writes
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(IReadOnlyList<AndroidOutputInfo>))]
[JsonSerializable(typeof(IReadOnlyList<SpecSection>))]
[JsonSerializable(typeof(Verification))]
[JsonSerializable(typeof(AndroidConfiguration))]
internal sealed partial class AndroidJsonContext : JsonSerializerContext;
