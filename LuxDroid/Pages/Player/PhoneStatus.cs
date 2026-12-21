// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Playback;
using LuxDroid.Server;
using LuxDroid.Settings;
using LuxHPA.Output;
using LuxHPA.Player.App;
using LuxHPA.Protocol;
using LuxHPA.Api;
using LuxHPA.Api.Json;
using PlayerState = LuxDroid.Playback.PlayerState;
using LuxDroid.Design;

namespace LuxDroid.Pages.Player;

/// <summary>
/// What the native pages say of the phone and of LuxDSP: the state of the player the app controls, the format of the
/// source in the indicator, why the music tabs cannot work, the position of the current track, and the step «This
/// phone» of the signal path with the device, the driver, the access, the format, the volume and the underruns. While
/// the app controls another player in place of the phone, the state, the indicator and the output are those of that
/// player, and the state of the player of the phone does not keep the music tabs from working.
/// </summary>
public sealed class PhoneStatus
{
    #region Class fields

    /// <summary>
    /// The player of the phone and its outputs
    /// </summary>
    private readonly LuxDroidHost _host;

    /// <summary>
    /// The running player, with its open output
    /// </summary>
    private readonly LuxDroidPlayer _player;

    /// <summary>
    /// LuxDSP as the phone sees it
    /// </summary>
    private readonly PhoneServer _server;

    /// <summary>
    /// The settings, with the player the app controls in place of the phone
    /// </summary>
    private readonly AppSettingsStore _settings;

    /// <summary>
    /// The labels of numbers and rates
    /// </summary>
    private readonly Formats _formats;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The envelope of the state of the player taken last, the one <see cref="_envelope"/> is decoded from
    /// </summary>
    private Waveform? _waveform;

    /// <summary>
    /// The envelope of the current track, decoded from <see cref="_waveform"/>
    /// </summary>
    private TrackEnvelope? _envelope;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the status
    /// </summary>
    /// <param name="host">The player of the phone and its outputs</param>
    /// <param name="player">The running player, with its open output</param>
    /// <param name="server">LuxDSP as the phone sees it</param>
    /// <param name="settings">The settings, with the player the app controls in place of the phone</param>
    /// <param name="formats">The labels of numbers and rates</param>
    /// <param name="texts">The texts of the app</param>
    public PhoneStatus(LuxDroidHost host, LuxDroidPlayer player, PhoneServer server, AppSettingsStore settings, Formats formats, IStringLocalizer<AppTexts> texts)
    {
        this._host = host;
        this._player = player;
        this._server = server;
        this._settings = settings;
        this._formats = formats;
        this._texts = texts;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// How the phone plays now: the access, the format granted, as «requested X → granted Y» when it is not the one
    /// asked, and the volume: on a driver of Android the music volume of Android as the volume bar shows it, with
    /// «muted» while the app muted it, otherwise fixed, hardware or software; null while no output is open
    /// </summary>
    /// <param name="volume">The volume of the phone</param>
    /// <returns>The line of the step of the phone</returns>
    public string? Playing(PhoneVolume volume)
    {
        PlayerStream? stream = this._player.Stream;
        OpenedOutput? opened = this._player.Output;
        string asked;
        string granted;
        string volumeText;

        if (stream is null || opened is null)
            return null;

        asked = this.Format(stream.Encoding, stream.Rate, stream.Pcm, stream.DsdBitRate);
        granted = opened.Kind == SampleKind.Pcm
            ? this.Format(StreamEncoding.Pcm, opened.PhysicalRate > 0 ? opened.PhysicalRate : stream.Rate, (PcmFormat)opened.Format, null)
            : asked;

        if (this._player.Volume?.Fixed == true)
        {
            volumeText = this._texts["signalPath.phoneFixedVolume"];
        }
        else if (this.AndroidVolume)
        {
            string level = this._texts["signalPath.phoneAndroidVolume", volume.Level(volume.Volume?.Value, this._formats)];
            volumeText = volume.Volume?.Muted == true ? $"{level} · {this._texts["signalPath.muted"]}" : level;
        }
        else
        {
            volumeText = opened.HardwareVolume ? this._texts["signalPath.phoneHardwareVolume"] : this._texts["signalPath.phoneSoftwareVolume"];
        }

        return string.Join(" · ",
            opened.Access == Access.Exclusive ? this._texts["signalPath.exclusive"] : this._texts["signalPath.shared"],
            granted == asked ? granted : this._texts["signalPath.phoneFormats", asked, granted],
            volumeText);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// A format of the phone: the rate and the bits of PCM, or the DSD rate
    /// </summary>
    /// <param name="encoding">How the output carries the stream</param>
    /// <param name="rate">The PCM rate</param>
    /// <param name="pcm">The PCM sample; null when unknown</param>
    /// <param name="dsdBitRate">The DSD bit rate</param>
    /// <returns>The label of the format</returns>
    private string Format(StreamEncoding encoding, uint rate, PcmFormat? pcm, uint? dsdBitRate)
    {
        uint dsdRate = dsdBitRate ?? 0;

        switch (encoding)
        {
            case StreamEncoding.Pcm:
                if (pcm is null)
                    return this._formats.Rate(rate);
                return $"{this._formats.Rate(rate)} · {this._texts["formats.bits", pcm.Value.Bits()]}";
            case StreamEncoding.Dop:
                return $"DoP {Formats.DsdName(dsdRate) ?? this._formats.Rate(dsdRate)}";
            default:
                return Formats.DsdName(dsdRate) ?? this._formats.Rate(dsdRate);
        }
    }

    #endregion

    #region Properties

    /// <summary>
    /// The state of the player the app controls, as the player and the signal path show it
    /// </summary>
    public string State => this._server.Remote
        ? this._server.Current?.Player.State switch
        {
            PlayState.Playing or PlayState.Loading => this._texts["status.playing"],
            PlayState.Paused => this._texts["status.paused"],
            _ => this._texts["status.idle"],
        }
        : this._host.State.State switch
        {
            PlayerState.NoSource => this._texts["status.noSource"],
            PlayerState.WaitingForOutput => this._texts["status.waitingOutput"],
            PlayerState.WaitingForAccess => this._texts["status.waitingAccess"],
            PlayerState.WaitingForLocalNetwork => this._texts["status.waitingLocalNetwork"],
            PlayerState.Starting => this._texts["status.starting"],
            PlayerState.Stopped => this._texts["status.stopped"],
            PlayerState.NotReaching => this._texts["server.unreachable"],
            PlayerState.Playing => this._texts["status.playing"],
            PlayerState.Paused => this._texts["status.paused"],
            _ => this._texts["status.idle"],
        };

    /// <summary>
    /// The colour of the dot of <see cref="State"/>
    /// </summary>
    public StatusTone StateTone => this._server.Remote
        ? this._server.Current?.Player.State is PlayState.Playing or PlayState.Loading ? StatusTone.Good : StatusTone.On
        : this._host.State.State switch
        {
            PlayerState.Playing => StatusTone.Good,
            PlayerState.Paused or PlayerState.Idle or PlayerState.Starting => StatusTone.On,
            PlayerState.NotReaching or PlayerState.NoSource => StatusTone.Error,
            _ => StatusTone.Warning,
        };

    /// <summary>
    /// The hub dropped and is opening again
    /// </summary>
    public bool Reconnecting => this._server.Link == ServerLink.Reconnecting;

    /// <summary>
    /// The text of the indicator: the format of the source, as «FLAC 24/96» or «DSF · DSD64»; the state of the player
    /// without a signal path; «Reconnecting…» while the hub is down
    /// </summary>
    public string Indicator
    {
        get
        {
            SignalStep? source;
            string container;

            if (this.Reconnecting)
                return this._texts["signalPath.reconnecting"];

            source = this._server.TargetStatus?.SignalPath?.Steps.FirstOrDefault(step => step.Kind == StepKind.Source);
            if (source is null)
                return this.State;

            container = source.Params["container"]?.ToString().ToUpperInvariant() ?? string.Empty;
            if (source.Output is StepFormat.Dsd dsd)
                return this._formats.Source(container, dsd.BitRateHz, 0, true);
            if (source.Output is StepFormat.Pcm pcm)
                return this._formats.Source(container, pcm.SampleRateHz, pcm.Bits, false);
            return container;
        }
    }

    /// <summary>
    /// The format the player the app controls receives, the device it plays on and the short name of its driver, as
    /// «32/192», «DAC name» and «USB LuxDroid»: for a player other than the phone, the device and the backend LuxDSP
    /// knows of it; null without a signal path or while the hub is down
    /// </summary>
    public SignalOutput? SignalOutput
    {
        get
        {
            PlayerStatus? status;
            SignalStep? transport;
            OutputChoice? chosen;
            string format;

            if (this.Reconnecting)
                return null;
            status = this._server.TargetStatus;
            transport = status?.SignalPath?.Steps.FirstOrDefault(step => step.Kind == StepKind.Transport);
            if (transport is null)
                return null;

            format = transport.Output switch
            {
                StepFormat.Dsd dsd => this._formats.Source(string.Empty, dsd.BitRateHz, 0, true),
                StepFormat.Pcm pcm => this._formats.Source(string.Empty, pcm.SampleRateHz, pcm.Bits, false),
                _ => string.Empty,
            };
            // A player LuxDSP configures has no device until its configuration applies
            if (this._server.Remote)
                return status!.Info.Device is { } device
                    ? new SignalOutput(format.Length > 0 ? format : null, device.Name, this._formats.Backend(device.Backend))
                    : new SignalOutput(format.Length > 0 ? format : null, "—", null);
            chosen = this._host.OutputList.ChosenOutput();
            return new SignalOutput(format.Length > 0 ? format : null, chosen is null ? null : this._texts.DeviceName(chosen.Value.Output),
                chosen is null ? null : this._texts.ShortDriver(chosen.Value.Driver));
        }
    }

    /// <summary>
    /// Why the music tabs cannot work, for the player without a server, with the side to update when LuxDSP refused the
    /// player of the phone for its protocol version; null when it can
    /// </summary>
    public string? Cause
    {
        get
        {
            RejectedPlayer rejected;

            switch (this.Problem)
            {
                case PhoneProblem.None:
                    return null;
                case PhoneProblem.Unreachable:
                    return this._texts["server.unreachable"];
                case PhoneProblem.SignIn:
                    return this._texts["signIn.title"];
                case PhoneProblem.Rejected:
                    rejected = this._server.Control!.RejectedPlayers.Find(player => player.Id == this._player.PlayerId)!;
                    return this._texts[rejected.Update == ProtocolUpdate.Server ? "server.updateServer" : "server.updateApp", ProtocolVersion.Current,
                        rejected.ServerProtocolVersion];
                case PhoneProblem.NoControl:
                    return this._texts["server.noControl"];
                case PhoneProblem.ControlRejected:
                case PhoneProblem.ControlUnreachable:
                    return this._texts["control.state." + SnakeCaseEnumConverter<ControlState>.Name(this._server.Control!.Control)];
                case PhoneProblem.NoSource:
                    return this._texts["status.noSource"];
                case PhoneProblem.WaitingForLocalNetwork:
                    return this._texts["status.waitingLocalNetwork"];
                case PhoneProblem.PlayerStopped:
                case PhoneProblem.WaitingForOutput:
                case PhoneProblem.WaitingForAccess:
                case PhoneProblem.PlayerStarting:
                    return this.State;
                case PhoneProblem.PhoneMissing:
                    return this._texts["server.phoneMissing", this._server.Info!.MusicServerName];
                case PhoneProblem.TargetMissing:
                    return this._texts["server.targetMissing", this._settings.Remote.PlayerName!, this._server.Info!.MusicServerName];
                default:
                    return this._texts["server.connecting"];
            }
        }
    }

    /// <summary>
    /// Why the music tabs cannot work, as <see cref="Cause"/> words it; while the app controls another player, the
    /// state of the player of the phone does not count
    /// </summary>
    public PhoneProblem Problem
    {
        get
        {
            ControlSnapshot? control;
            bool remote = this._server.Remote;

            if (this._server.Ready)
                return PhoneProblem.None;
            // Without the permission of the local network, where LuxDSP is, the app reaches neither LuxDSP nor its player
            if (!remote && this._host.State.State == PlayerState.WaitingForLocalNetwork)
                return PhoneProblem.WaitingForLocalNetwork;

            switch (this._server.Link)
            {
                case ServerLink.Unreachable:
                    return PhoneProblem.Unreachable;
                case ServerLink.LocalNetworkNeeded:
                    return PhoneProblem.WaitingForLocalNetwork;
                case ServerLink.LoginNeeded:
                    return PhoneProblem.SignIn;
                case ServerLink.NoSource:
                    return PhoneProblem.NoSource;
                case ServerLink.Connecting:
                    return PhoneProblem.Connecting;
            }

            control = this._server.Control;
            if (control is null)
                return PhoneProblem.Connecting;
            if (!remote && control.RejectedPlayers.Exists(player => player.Id == this._player.PlayerId))
                return PhoneProblem.Rejected;
            if (control.Control == ControlState.None)
                return PhoneProblem.NoControl;
            if (control.Control == ControlState.CredentialsRejected)
                return PhoneProblem.ControlRejected;
            if (control.Control != ControlState.Connected)
                return PhoneProblem.ControlUnreachable;

            if (!remote)
            {
                switch (this._host.State.State)
                {
                    case PlayerState.Stopped:
                        return PhoneProblem.PlayerStopped;
                    case PlayerState.WaitingForOutput:
                        return PhoneProblem.WaitingForOutput;
                    case PlayerState.WaitingForAccess:
                        return PhoneProblem.WaitingForAccess;
                    case PlayerState.NoSource:
                        return PhoneProblem.NoSource;
                    case PlayerState.Starting:
                        return PhoneProblem.PlayerStarting;
                }
            }

            if (this._server.MusicServerPlayerId is null && this._server.Info is not null)
                return remote ? PhoneProblem.TargetMissing : PhoneProblem.PhoneMissing;
            return PhoneProblem.Connecting;
        }
    }

    /// <summary>
    /// The output and the driver of the phone, as «DAC name · LuxDroid USB driver»
    /// </summary>
    public string Output
    {
        get
        {
            OutputChoice? chosen = this._host.OutputList.ChosenOutput();
            return chosen.HasValue ? $"{this._texts.Device(chosen.Value.Output)} · {this._texts.Driver(chosen.Value.Driver)}" : this._texts["signalPath.phoneNoOutput"];
        }
    }

    /// <summary>
    /// The app controls the player of the phone, which plays on a driver of Android: the music volume of Android
    /// attenuates, and LuxDSP and the player stay at full scale
    /// </summary>
    public bool AndroidVolume => !this._server.Remote && this._player.Setup?.Driver.AndroidDevice is not null;

    /// <summary>
    /// The underruns of the open output; null while none is open
    /// </summary>
    public ulong? Underruns => this._player.Stream?.Underruns;

    /// <summary>
    /// The state of the current track as the foot and the player show it: out of reach while LuxDSP is, no track
    /// without one, playing, loading or paused otherwise
    /// </summary>
    public FootState Playback
    {
        get
        {
            Followed? current = this._server.Current;

            if (this.Problem == PhoneProblem.Unreachable)
                return FootState.Unreachable;
            if (current?.NowPlaying is null)
                return FootState.NoTrack;
            return current.Player.State switch
            {
                PlayState.Playing => FootState.Playing,
                PlayState.Loading => FootState.Loading,
                _ => FootState.Paused,
            };
        }
    }

    /// <summary>
    /// The envelope of the current track as LuxDSP measured it so far, decoded once for each state of the player, with
    /// its step as a share of the duration of the track; null for a track without a duration or while LuxDSP measures
    /// none
    /// </summary>
    public TrackEnvelope? Envelope
    {
        get
        {
            Followed? current = this._server.Current;
            double length = current?.NowPlaying?.Duration ?? 0;

            if (current?.Waveform is not { } waveform || length <= 0)
                return null;
            if (!ReferenceEquals(waveform, this._waveform))
            {
                this._waveform = waveform;
                this._envelope = new TrackEnvelope(Convert.FromBase64String(waveform.Left), Convert.FromBase64String(waveform.Right), waveform.Step / length);
            }
            return this._envelope;
        }
    }

    /// <summary>
    /// The position of the current track in seconds, moved on from the one of the last state while the track plays;
    /// 0 without a track
    /// </summary>
    public double TrackPosition
    {
        get
        {
            Followed? current = this._server.Current;
            double at;

            if (current?.NowPlaying is null)
                return 0;

            at = current.NowPlaying.Position ?? 0;
            if (current.Player.State == PlayState.Playing)
                at += (Android.OS.SystemClock.ElapsedRealtime() - this._server.ReceivedAt) / 1000.0;
            return at;
        }
    }

    #endregion
}
