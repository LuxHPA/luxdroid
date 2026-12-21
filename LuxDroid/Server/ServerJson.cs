// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Api;
using LuxHPA.Api.Json;
using System.Text.Json.Serialization;

namespace LuxDroid.Server;

/// <summary>
/// A LuxDSP player as the music server lists it: an LMS player or a Roon zone
/// </summary>
/// <param name="Id">The id of the player on the music server</param>
/// <param name="Name">The name of the player</param>
/// <param name="Playing">Whether the player plays</param>
/// <param name="LuxDspPlayerId">The LuxDSP player this player of the music server is</param>
public sealed record MusicServerPlayer(string Id, string Name, bool Playing, [property: JsonPropertyName("luxdsp_player_id")] string LuxDspPlayerId);

/// <summary>
/// The state of the control of a control plane, read alone from a message of the hub
/// </summary>
/// <param name="Control">The state of the control</param>
public sealed record ControlHeader(ControlState Control);

/// <summary>
/// The players of the music server with their revision, as the hub sends them
/// </summary>
/// <param name="Players">The players</param>
/// <param name="Revision">The revision of the players</param>
public sealed record MusicServerPlayersLive(List<MusicServerPlayer> Players, ulong Revision);

/// <summary>
/// The followed player with its revision, as the hub returns it
/// </summary>
/// <param name="Snapshot">What the player shows; null when no player is followed</param>
/// <param name="Revision">The revision of the players</param>
public sealed record FollowedLive(Followed? Snapshot, ulong Revision);

/// <summary>
/// What the followed player shows: its state, the current track, the summary of its queue and the envelope of the track
/// </summary>
/// <param name="Player">The state of the player</param>
/// <param name="NowPlaying">The current track; null when none</param>
/// <param name="Queue">The summary of the queue</param>
/// <param name="Waveform">The envelope of the current track, while LuxDSP measures it; null otherwise</param>
public sealed record Followed(ControlPlayer Player, CurrentTrack? NowPlaying, QueueSummary Queue, Waveform? Waveform = null);

/// <summary>
/// A track of the player: the current one or an item of the queue
/// </summary>
/// <param name="Line1">The title</param>
/// <param name="Line2">The artist</param>
/// <param name="Line3">The album</param>
/// <param name="Duration">The duration in seconds</param>
/// <param name="ImageKey">The key of the cover</param>
/// <param name="Ref">The reference of the track for the actions, where the music server tells it</param>
/// <param name="AlbumRef">The reference of the album in the library, where the music server tells it</param>
/// <param name="ArtistRef">The reference of the artist in the library, where the music server tells it</param>
/// <param name="StartsRadio">The track starts a radio with <paramref name="Ref"/></param>
public abstract record PlayerTrack(
    string Line1, string? Line2, string? Line3, double? Duration, string? ImageKey, string? Ref, string? AlbumRef,
    string? ArtistRef, bool StartsRadio);

/// <summary>
/// The current track of a player
/// </summary>
/// <param name="Position">The position in seconds when the snapshot was taken</param>
/// <param name="Favorite">Whether the track is among the favorites; null when it cannot be one</param>
public sealed record CurrentTrack(
    string Line1, string? Line2, string? Line3, double? Duration, double? Position, string? ImageKey, bool? Favorite,
    string? Ref = null, string? AlbumRef = null, string? ArtistRef = null, bool StartsRadio = false)
    : PlayerTrack(Line1, Line2, Line3, Duration, ImageKey, Ref, AlbumRef, ArtistRef, StartsRadio);

/// <summary>
/// An item of the queue
/// </summary>
/// <param name="Id">The id that plays the queue from the item</param>
public sealed record QueueEntry(
    string Id, string Line1, string? Line2, string? Line3, double? Duration, string? ImageKey,
    string? Ref = null, string? AlbumRef = null, string? ArtistRef = null, bool StartsRadio = false)
    : PlayerTrack(Line1, Line2, Line3, Duration, ImageKey, Ref, AlbumRef, ArtistRef, StartsRadio);

/// <summary>
/// A page of the queue
/// </summary>
/// <param name="Offset">The position in the queue of the first item</param>
/// <param name="Items">The items</param>
public sealed record QueueEntries(int Offset, List<QueueEntry> Items);

/// <summary>
/// The JSON of LuxDSP as the app reads it: the models of LuxHPA.Api with the members the app does not know skipped, so
/// that a newer server stays readable, and the records of the app for the shapes that grew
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
[JsonSerializable(typeof(List<MusicServerPlayer>))]
[JsonSerializable(typeof(MusicServerPlayersLive))]
[JsonSerializable(typeof(FollowedLive))]
[JsonSerializable(typeof(Followed))]
[JsonSerializable(typeof(QueueEntries))]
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
