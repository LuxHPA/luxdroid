// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Api;
using LuxHPA.Api.Json;
using System.Text.Json.Serialization;

namespace LuxDroid.Server;

/// <summary>
/// The state of the control of a control plane, read alone from a message of the hub
/// </summary>
/// <param name="Control">The state of the control</param>
public sealed record ControlHeader(ControlState Control);

/// <summary>
/// The JSON of LuxDSP as the app reads it: the models of LuxHPA.Api with the members the app does not know skipped, so
/// that a newer server stays readable
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    Converters = [typeof(SocketAddressConverter), typeof(SnakeCaseEnumConverter<VulkanProfile>)])]
[JsonSerializable(typeof(SetupState))]
[JsonSerializable(typeof(AuthSession))]
[JsonSerializable(typeof(LoginRequest))]
[JsonSerializable(typeof(RefreshRequest))]
[JsonSerializable(typeof(ErrorEnvelope))]
[JsonSerializable(typeof(LiveSnapshot))]
[JsonSerializable(typeof(ControlSnapshot))]
[JsonSerializable(typeof(ControlHeader))]
[JsonSerializable(typeof(ControlInfo))]
[JsonSerializable(typeof(ConversionSection.Pcm), TypeInfoPropertyName = "ConversionSectionPcm")]
[JsonSerializable(typeof(ConversionSection.Dsd), TypeInfoPropertyName = "ConversionSectionDsd")]
[JsonSerializable(typeof(AudioFormat.Pcm), TypeInfoPropertyName = "AudioFormatPcm")]
[JsonSerializable(typeof(AudioFormat.Dsd), TypeInfoPropertyName = "AudioFormatDsd")]
[JsonSerializable(typeof(AudioFormat.Opus), TypeInfoPropertyName = "AudioFormatOpus")]
[JsonSerializable(typeof(DeviceFormat.Pcm), TypeInfoPropertyName = "DeviceFormatPcm")]
[JsonSerializable(typeof(DeviceFormat.Dsd), TypeInfoPropertyName = "DeviceFormatDsd")]
[JsonSerializable(typeof(StepFormat.Pcm), TypeInfoPropertyName = "StepFormatPcm")]
[JsonSerializable(typeof(StepFormat.Dsd), TypeInfoPropertyName = "StepFormatDsd")]
[JsonSerializable(typeof(StepFormat.Opus), TypeInfoPropertyName = "StepFormatOpus")]
[JsonSerializable(typeof(ConversionMode.Automatic), TypeInfoPropertyName = "ConversionModeAutomatic")]
[JsonSerializable(typeof(ConversionMode.Opus), TypeInfoPropertyName = "ConversionModeOpus")]
[JsonSerializable(typeof(Depth.Automatic), TypeInfoPropertyName = "DepthAutomatic")]
[JsonSerializable(typeof(Depth.Fixed), TypeInfoPropertyName = "DepthFixed")]
[JsonSerializable(typeof(PcmRate.Source), TypeInfoPropertyName = "PcmRateSource")]
[JsonSerializable(typeof(PcmRate.DacMaximum), TypeInfoPropertyName = "PcmRateDacMaximum")]
[JsonSerializable(typeof(PcmRate.Fixed), TypeInfoPropertyName = "PcmRateFixed")]
[JsonSerializable(typeof(DsdRate.Source), TypeInfoPropertyName = "DsdRateSource")]
[JsonSerializable(typeof(DsdRate.DacMaximum), TypeInfoPropertyName = "DsdRateDacMaximum")]
[JsonSerializable(typeof(DsdRate.Fixed), TypeInfoPropertyName = "DsdRateFixed")]
[JsonSerializable(typeof(SourceSettings.Lms), TypeInfoPropertyName = "SourceSettingsLms")]
[JsonSerializable(typeof(SourceSettings.Roon), TypeInfoPropertyName = "SourceSettingsRoon")]
[JsonSerializable(typeof(TransportSettings.SlimProto), TypeInfoPropertyName = "TransportSettingsSlimProto")]
[JsonSerializable(typeof(List<PlayerEntry>))]
[JsonSerializable(typeof(PlayerListLive))]
[JsonSerializable(typeof(PlayerLive))]
[JsonSerializable(typeof(PlayerSnapshot))]
[JsonSerializable(typeof(QueuePage))]
[JsonSerializable(typeof(PlayerCommand))]
[JsonSerializable(typeof(PlaylistEdit))]
[JsonSerializable(typeof(NewPlaylist))]
[JsonSerializable(typeof(Playlist))]
[JsonSerializable(typeof(ItemPlay))]
[JsonSerializable(typeof(ItemPlayResult))]
[JsonSerializable(typeof(Page<Artist>))]
[JsonSerializable(typeof(Page<Album>))]
[JsonSerializable(typeof(Page<Track>))]
[JsonSerializable(typeof(Page<Genre>))]
[JsonSerializable(typeof(Page<Playlist>))]
[JsonSerializable(typeof(Page<CatalogItem>))]
[JsonSerializable(typeof(Page<Service>))]
[JsonSerializable(typeof(List<IndexLetter>))]
[JsonSerializable(typeof(CatalogDetail))]
[JsonSerializable(typeof(CatalogFolder))]
[JsonSerializable(typeof(ArtistDetail))]
[JsonSerializable(typeof(AlbumDetail))]
[JsonSerializable(typeof(AlbumInfo))]
[JsonSerializable(typeof(List<AlbumFormat>))]
[JsonSerializable(typeof(GenreDetail))]
[JsonSerializable(typeof(PlaylistDetail))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(ulong))]
public sealed partial class ServerJsonContext : JsonSerializerContext;
