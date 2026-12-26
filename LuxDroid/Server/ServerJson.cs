// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Api;
using LuxHPA.Api.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LuxDroid.Server;

/// <summary>
/// The state of the control of a control plane, read alone from a message of the hub
/// </summary>
/// <param name="Control">The state of the control</param>
public sealed record ControlHeader(ControlState Control);

/// <summary>
/// The JSON of the messages of the hub: the models of LuxHPA.Api and <see cref="ControlHeader"/>
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(ControlHeader))]
public sealed partial class ServerJsonContext : JsonSerializerContext
{
    #region Properties

    /// <summary>
    /// The options of <see cref="ApiJsonContext.Tolerant"/> with <see cref="ControlHeader"/>
    /// </summary>
    public static JsonSerializerOptions Messages =>
        field ??= new JsonSerializerOptions(ApiJsonContext.Tolerant.Options) { TypeInfoResolverChain = { Default } };

    #endregion
}
