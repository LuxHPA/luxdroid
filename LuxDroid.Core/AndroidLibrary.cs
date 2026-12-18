// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Output;
using System.Text.Json;

namespace LuxDroid.Core;

/// <summary>
/// The Android drivers of the output library, once the app has started them with <see cref="AndroidNative.Init"/>:
/// the outputs and their specifications, the configuration, the USB permission, the dump and the version.
/// Each call fails with an <see cref="OutputException"/> carrying the status and the reason the library gives
/// </summary>
public static class AndroidLibrary
{
    #region Public methods

    /// <summary>
    /// The outputs and the drivers that play on each
    /// </summary>
    /// <returns>The outputs</returns>
    public static IReadOnlyList<AndroidOutputInfo> Outputs()
    {
        return JsonSerializer.Deserialize(AndroidNative.Outputs(), AndroidJsonContext.Default.IReadOnlyListAndroidOutputInfo)
               ?? Array.Empty<AndroidOutputInfo>();
    }

    /// <summary>
    /// The specifications of the output <paramref name="outputId"/>
    /// </summary>
    /// <param name="outputId">The identity of the output</param>
    /// <returns>The specifications</returns>
    public static IReadOnlyList<SpecSection> Specs(string outputId)
    {
        return JsonSerializer.Deserialize(AndroidNative.Specs(outputId), AndroidJsonContext.Default.IReadOnlyListSpecSection)
               ?? Array.Empty<SpecSection>();
    }

    /// <summary>
    /// The git commit and the build of the library
    /// </summary>
    /// <returns>The description</returns>
    public static string Version()
    {
        return AndroidNative.Version();
    }

    /// <summary>
    /// Applies each member of <paramref name="configuration"/> that is set
    /// </summary>
    /// <param name="configuration">The configuration</param>
    public static void Configure(AndroidConfiguration configuration)
    {
        AndroidNative.Configure(JsonSerializer.Serialize(configuration, AndroidJsonContext.Default.AndroidConfiguration));
    }

    /// <summary>
    /// Asks the user for the permission the USB output <paramref name="outputId"/> needs
    /// </summary>
    /// <param name="outputId">The identity of the output</param>
    public static void RequestPermission(string outputId)
    {
        AndroidNative.RequestPermission(outputId);
    }

    /// <summary>
    /// The whole state of the drivers as text, a line each
    /// </summary>
    /// <returns>The text</returns>
    public static string Dump()
    {
        return AndroidNative.Dump();
    }

    #endregion
}
