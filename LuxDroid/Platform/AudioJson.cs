// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Hardware.Usb;
using Android.Media;
using System.Collections;
using System.Text.Json;

namespace LuxDroid.Platform;

/// <summary>
/// The JSON of the public audio APIs of Android in the shapes of <c>src/android/platform.rs</c> of luxoutput: the
/// outputs, the USB audio devices, the profiles, the mixers and the tables of the settings
/// </summary>
internal static class AudioJson
{
    #region Internal methods

    /// <summary>
    /// The JSON <paramref name="write"/> produces
    /// </summary>
    /// <param name="write">Writes the JSON</param>
    /// <returns>The JSON</returns>
    internal static string Json(Action<Utf8JsonWriter> write)
    {
        return Json(write, static (writer, write) => write(writer));
    }

    /// <summary>
    /// The JSON <paramref name="write"/> produces from <paramref name="value"/>
    /// </summary>
    /// <param name="value">The value written</param>
    /// <param name="write">Writes the JSON of the value</param>
    /// <returns>The JSON</returns>
    internal static string Json<T>(T value, Action<Utf8JsonWriter, T> write)
    {
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
            write(writer, value);
        return System.Text.Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    /// <summary>
    /// Writes an audio profile
    /// </summary>
    /// <param name="writer">The JSON</param>
    /// <param name="profile">The profile</param>
    [System.Runtime.Versioning.SupportedOSPlatform("android31.0")]
    internal static void WriteProfile(Utf8JsonWriter writer, AudioProfile profile)
    {
        writer.WriteStartObject();
        writer.WriteNumber("format", (int)profile.Format);
        WriteNumbers(writer, "sampleRates", profile.GetSampleRates()!);
        WriteNumbers(writer, "channelMasks", profile.GetChannelMasks()!);
        WriteNumbers(writer, "channelIndexMasks", profile.GetChannelIndexMasks()!);
        writer.WriteNumber("encapsulationType", (int)profile.EncapsulationType);
        writer.WriteEndObject();
    }

    /// <summary>
    /// Writes the attributes of a mixer
    /// </summary>
    /// <param name="writer">The JSON</param>
    /// <param name="mixer">The attributes</param>
    [System.Runtime.Versioning.SupportedOSPlatform("android34.0")]
    internal static void WriteMixer(Utf8JsonWriter writer, AudioMixerAttributes mixer)
    {
        writer.WriteStartObject();
        writer.WriteNumber("sampleRate", mixer.Format.SampleRate);
        writer.WriteNumber("encoding", (int)mixer.Format.Encoding);
        writer.WriteNumber("channelMask", (int)mixer.Format.ChannelMask);
        writer.WriteNumber("behavior", (int)mixer.MixerBehavior);
        writer.WriteEndObject();
    }

    /// <summary>
    /// Writes an audio output of Android with its specifications
    /// </summary>
    /// <param name="writer">The writer</param>
    /// <param name="device">The output</param>
    /// <param name="audioManager">The audio manager</param>
    internal static void WriteAndroidDevice(Utf8JsonWriter writer, AudioDeviceInfo device, AudioManager audioManager)
    {
        writer.WriteStartObject();
        writer.WriteNumber("id", device.Id);
        writer.WriteNumber("type", (int)device.Type);
        writer.WriteString("productName", device.ProductNameFormatted?.ToString() ?? "");
        if (OperatingSystem.IsAndroidVersionAtLeast(28))
        {
            writer.WriteString("address", device.Address);
        }
        else
        {
            writer.WriteNull("address");
        }
        WriteNumbers(writer, "sampleRates", device.GetSampleRates()!);
        WriteNumbers(writer, "channelCounts", device.GetChannelCounts()!);
        WriteNumbers(writer, "channelMasks", device.GetChannelMasks()!);
        WriteNumbers(writer, "channelIndexMasks", device.GetChannelIndexMasks()!);
        WriteNumbers(writer, "encodings", device.GetEncodings()!);
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            writer.WriteStartArray("profiles");
            foreach (AudioProfile profile in device.AudioProfiles)
                WriteProfile(writer, profile);
            writer.WriteEndArray();
        }
        else
        {
            writer.WriteNull("profiles");
        }
        if (OperatingSystem.IsAndroidVersionAtLeast(34))
        {
            writer.WriteStartArray("mixerAttributes");
            foreach (AudioMixerAttributes mixer in audioManager.GetSupportedMixerAttributes(device))
                WriteMixer(writer, mixer);
            writer.WriteEndArray();
        }
        else
        {
            writer.WriteNull("mixerAttributes");
        }
        writer.WriteEndObject();
    }

    /// <summary>
    /// Writes a USB audio device
    /// </summary>
    /// <param name="writer">The writer</param>
    /// <param name="device">The device</param>
    /// <param name="interfaces">Its audio interfaces</param>
    /// <param name="usbManager">The USB manager</param>
    internal static void WriteUsbDevice(Utf8JsonWriter writer, UsbDevice device, int interfaces, UsbManager usbManager)
    {
        writer.WriteStartObject();
        writer.WriteString("name", device.DeviceName);
        writer.WriteNumber("vendorId", device.VendorId);
        writer.WriteNumber("productId", device.ProductId);
        writer.WriteString("manufacturer", device.ManufacturerName);
        writer.WriteString("product", device.ProductName);
        writer.WriteString("version", device.Version);
        writer.WriteNumber("audioInterfaces", interfaces);
        writer.WriteBoolean("hasPermission", usbManager.HasPermission(device));
        writer.WriteEndObject();
    }

    /// <summary>
    /// Writes the rows of a table of the settings the app can read
    /// </summary>
    /// <param name="writer">The writer</param>
    /// <param name="resolver">The content resolver</param>
    /// <param name="table">The name of the table</param>
    /// <param name="uri">The content URI of the table</param>
    internal static void WriteSettingsTable(Utf8JsonWriter writer, ContentResolver resolver, string table, Android.Net.Uri? uri)
    {
        using Android.Database.ICursor? cursor = resolver.Query(uri!, ["name", "value"], null, null, null);
        while (cursor?.MoveToNext() == true)
        {
            writer.WriteStartObject();
            writer.WriteString("table", table);
            writer.WriteString("name", cursor.GetString(0) ?? "");
            writer.WriteString("value", cursor.GetString(1) ?? "");
            writer.WriteEndObject();
        }
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Writes the numbers of <paramref name="values"/> as the array <paramref name="name"/>
    /// </summary>
    /// <param name="writer">The JSON</param>
    /// <param name="name">The name of the array</param>
    /// <param name="values">The numbers</param>
    private static void WriteNumbers(Utf8JsonWriter writer, string name, IEnumerable values)
    {
        writer.WriteStartArray(name);
        foreach (object value in values)
            writer.WriteNumberValue(Convert.ToInt64(value));
        writer.WriteEndArray();
    }

    #endregion
}
