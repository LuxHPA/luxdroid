// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Media;
using Android.OS;
using System.Text.Json;
using Modifier = Java.Lang.Reflect.Modifier;

namespace LuxDroid.Platform;

/// <summary>
/// The hidden audio members of the framework, read by reflection where Android allows it, up to Android 8.1: the
/// ports and the patches of the audio policy, the flags of a track and the members of the framework audio classes
/// </summary>
internal static class HiddenAudio
{
    #region Static fields

    /// <summary>
    /// The framework classes whose members the dump lists
    /// </summary>
    private static readonly string[] s_frameworkClasses =
    [
        "android.media.AudioAttributes",
        "android.media.AudioFormat",
        "android.media.AudioManager",
        "android.media.AudioSystem",
        "android.media.AudioTrack",
    ];

    #endregion

    #region Internal methods

    /// <summary>
    /// The audio ports and patches of the policy, through the hidden <c>AudioManager.listAudioPorts</c> and
    /// <c>listAudioPatches</c>, as JSON
    /// </summary>
    /// <returns>The JSON; <c>null</c> from Android 9</returns>
    internal static string Routes()
    {
        Java.Util.ArrayList ports;
        Java.Util.ArrayList patches;
        Java.Lang.Class manager;
        Java.Lang.Class list;
        Java.Lang.Class mixPort;

        if (!Reflected)
            return "null";
        ports = new Java.Util.ArrayList();
        patches = new Java.Util.ArrayList();
        manager = Java.Lang.Class.FromType(typeof(AudioManager));
        list = Java.Lang.Class.FromType(typeof(Java.Util.ArrayList));
        if (((Java.Lang.Number)manager.GetMethod("listAudioPorts", list).Invoke(null, ports)!).IntValue() != 0)
            throw new InvalidOperationException("listAudioPorts failed");
        if (((Java.Lang.Number)manager.GetMethod("listAudioPatches", list).Invoke(null, patches)!).IntValue() != 0)
            throw new InvalidOperationException("listAudioPatches failed");
        mixPort = Java.Lang.Class.ForName("android.media.AudioMixPort");
        return AudioJson.Json(writer =>
        {
            writer.WriteStartObject();
            writer.WriteStartArray("mixPorts");
            foreach (Java.Lang.Object? port in ports.ToEnumerable<Java.Lang.Object>())
            {
                if (port is not null && mixPort.IsInstance(port))
                    WriteMixPort(writer, port);
            }
            writer.WriteEndArray();
            writer.WriteStartArray("patches");
            foreach (Java.Lang.Object? patch in patches.ToEnumerable<Java.Lang.Object>())
            {
                if (patch is null)
                    continue;
                writer.WriteStartObject();
                WritePatchEnds(writer, "sources", Call(patch, "sources")!, mixPort);
                WritePatchEnds(writer, "sinks", Call(patch, "sinks")!, mixPort);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
    }

    /// <summary>
    /// The static integer constants and the member names of the framework audio classes, as JSON
    /// </summary>
    /// <returns>The JSON; <c>null</c> from Android 9</returns>
    internal static string FrameworkMembers()
    {
        if (!Reflected)
            return "null";
        return AudioJson.Json(writer =>
        {
            writer.WriteStartArray();
            foreach (string name in s_frameworkClasses)
            {
                Java.Lang.Class type;
                try
                {
                    type = Java.Lang.Class.ForName(name);
                }
                catch (Java.Lang.ClassNotFoundException)
                {
                    continue;
                }
                WriteFrameworkClass(writer, name, type);
            }
            writer.WriteEndArray();
        });
    }

    /// <summary>
    /// Calls the method <paramref name="name"/> that returns an integer, as <see cref="Call"/> does
    /// </summary>
    /// <param name="target">The object</param>
    /// <param name="name">The name of the method</param>
    /// <returns>The integer</returns>
    internal static int CallInt(Java.Lang.Object target, string name)
    {
        return ((Java.Lang.Number)Call(target, name)!).IntValue();
    }

    /// <summary>
    /// The attribute flags <paramref name="track"/> was built with, from its hidden <c>mAttributes</c>
    /// </summary>
    /// <param name="track">The track</param>
    /// <returns>The flags</returns>
    /// <exception cref="Java.Lang.NoSuchFieldException">The track has no <c>mAttributes</c></exception>
    internal static int AttributeFlags(AudioTrack track)
    {
        for (Java.Lang.Class? type = track.Class; type is not null; type = type.Superclass)
        {
            foreach (Java.Lang.Reflect.Field field in type.GetDeclaredFields())
            {
                if (field.Name != "mAttributes")
                    continue;
                field.Accessible = true;
                return CallInt(field.Get(track)!, "getAllFlags");
            }
        }
        throw new Java.Lang.NoSuchFieldException("mAttributes");
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Calls the method <paramref name="name"/> without arguments on <paramref name="target"/>, declared by its class
    /// or a superclass. Hidden members are reachable this way up to Android 8.1
    /// </summary>
    /// <param name="target">The object</param>
    /// <param name="name">The name of the method</param>
    /// <returns>What the method returns</returns>
    /// <exception cref="Java.Lang.NoSuchMethodException">No class of the object declares the method</exception>
    private static Java.Lang.Object? Call(Java.Lang.Object target, string name)
    {
        for (Java.Lang.Class? type = target.Class; type is not null; type = type.Superclass)
        {
            foreach (Java.Lang.Reflect.Method method in type.GetDeclaredMethods())
            {
                if (method.Name != name || method.GetParameterTypes().Length != 0)
                    continue;
                method.Accessible = true;
                return method.Invoke(target);
            }
        }
        throw new Java.Lang.NoSuchMethodException(name);
    }

    /// <summary>
    /// The id of the <c>AudioHandle</c> of an <c>AudioPort</c>, the id of <c>AudioDeviceInfo</c> for a device
    /// </summary>
    /// <param name="port">The port</param>
    /// <returns>The id</returns>
    private static int HandleId(Java.Lang.Object port)
    {
        return CallInt(Call(port, "handle")!, "id");
    }

    /// <summary>
    /// Writes the configuration of an audio port as the object <paramref name="name"/>
    /// </summary>
    /// <param name="writer">The JSON</param>
    /// <param name="name">The name of the object</param>
    /// <param name="config">The configuration</param>
    private static void WritePortConfig(Utf8JsonWriter writer, string name, Java.Lang.Object config)
    {
        writer.WriteStartObject(name);
        writer.WriteNumber("sampleRate", CallInt(config, "samplingRate"));
        writer.WriteNumber("format", CallInt(config, "format"));
        writer.WriteNumber("channelMask", CallInt(config, "channelMask"));
        writer.WriteEndObject();
    }

    /// <summary>
    /// Writes the sources or the sinks of an audio patch as the array <paramref name="name"/>
    /// </summary>
    /// <param name="writer">The JSON</param>
    /// <param name="name">The name of the array</param>
    /// <param name="ends">The array of port configurations</param>
    /// <param name="mixPort">The class of the mix ports</param>
    private static void WritePatchEnds(Utf8JsonWriter writer, string name, Java.Lang.Object ends, Java.Lang.Class mixPort)
    {
        writer.WriteStartArray(name);
        for (int index = 0; index < Java.Lang.Reflect.Array.GetLength(ends); index++)
        {
            Java.Lang.Object? end = Java.Lang.Reflect.Array.Get(ends, index);
            if (end is null)
                continue;
            Java.Lang.Object port = Call(end, "port")!;
            writer.WriteStartObject();
            writer.WriteNumber("portId", HandleId(port));
            writer.WriteBoolean("mix", mixPort.IsInstance(port));
            WritePortConfig(writer, "config", end);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    /// <summary>
    /// Writes a mix port of the policy with its active configuration
    /// </summary>
    /// <param name="writer">The writer</param>
    /// <param name="port">The <c>AudioMixPort</c></param>
    private static void WriteMixPort(Utf8JsonWriter writer, Java.Lang.Object port)
    {
        Java.Lang.Object? active;

        writer.WriteStartObject();
        writer.WriteNumber("id", HandleId(port));
        writer.WriteNumber("ioHandle", CallInt(port, "ioHandle"));
        writer.WriteString("name", Call(port, "name")?.ToString() ?? "");
        writer.WriteNumber("role", CallInt(port, "role"));
        active = Call(port, "activeConfig");
        if (active is not null)
        {
            WritePortConfig(writer, "active", active);
        }
        else
        {
            writer.WriteNull("active");
        }
        writer.WriteEndObject();
    }

    /// <summary>
    /// Writes the static integer constants and the member names of a framework class
    /// </summary>
    /// <param name="writer">The writer</param>
    /// <param name="name">The name of the class</param>
    /// <param name="type">The class</param>
    private static void WriteFrameworkClass(Utf8JsonWriter writer, string name, Java.Lang.Class type)
    {
        Java.Lang.Reflect.Field[] fields = type.GetDeclaredFields();
        HashSet<string> members = new HashSet<string>();

        writer.WriteStartObject();
        writer.WriteString("className", name);
        writer.WriteStartArray("constants");
        foreach (Java.Lang.Reflect.Field field in fields)
        {
            long value;

            if (!Modifier.IsStatic((int)field.Modifiers) || !(field.Type == Java.Lang.Integer.Type || field.Type == Java.Lang.Long.Type))
                continue;
            try
            {
                field.Accessible = true;
                value = ((Java.Lang.Number)field.Get(null)!).LongValue();
            }
            catch (Java.Lang.ReflectiveOperationException)
            {
                continue;
            }
            writer.WriteStartArray();
            writer.WriteStringValue(field.Name);
            writer.WriteNumberValue(value);
            writer.WriteEndArray();
        }
        writer.WriteEndArray();
        // Each name once, the methods first, then the instance fields
        writer.WriteStartArray("members");
        foreach (Java.Lang.Reflect.Method method in type.GetDeclaredMethods())
        {
            if (members.Add(method.Name))
                writer.WriteStringValue(method.Name);
        }
        foreach (Java.Lang.Reflect.Field field in fields)
        {
            if (!Modifier.IsStatic((int)field.Modifiers) && members.Add(field.Name))
                writer.WriteStringValue(field.Name);
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    #endregion

    #region Properties

    /// <summary>
    /// The hidden members of the framework are reachable by reflection: up to Android 8.1
    /// </summary>
    internal static bool Reflected => Build.VERSION.SdkInt <= BuildVersionCodes.OMr1;

    #endregion
}
