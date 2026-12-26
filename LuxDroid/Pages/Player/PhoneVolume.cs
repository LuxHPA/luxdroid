// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Database;
using Android.Media;
using Android.OS;
using LuxDroid.Core;
using LuxDroid.Platform;
using LuxDroid.Playback;
using LuxDroid.Server;
using LuxHPA.Api;
using Microsoft.Extensions.Logging;
using System.Globalization;
using AndroidSettings = Android.Provider.Settings;
using ServerVolume = LuxHPA.Api.PlayerVolume;
using Stream = Android.Media.Stream;

namespace LuxDroid.Pages.Player;

/// <summary>
/// The volume of the player page. While the player of the phone runs on a driver of Android it is the music volume
/// of Android, with the volume aligned to the music server or not, by position from its minimum, as the volume bar of
/// the system shows it. While it runs on the USB driver without the volume aligned to the music server it is the steps
/// of the player in dB, as the volume keys move them, where neighbouring steps with the same level are one position of
/// the scale. The page sets the music volume at most one index below its maximum, and shows it muted only when the app
/// muted it. Otherwise it is the volume of the player on the music server. A USB DAC with a fixed volume has a fixed
/// volume, with no bar. Everything runs on the main thread.
/// </summary>
public sealed class PhoneVolume : IDisposable
{
    #region Class fields

    /// <summary>
    /// The player of the phone
    /// </summary>
    private readonly LuxDroidPlayer _player;

    /// <summary>
    /// The host of the player, which tells when it starts and stops
    /// </summary>
    private readonly LuxDroidHost _host;

    /// <summary>
    /// LuxDSP, with the volume of the player on the music server
    /// </summary>
    private readonly PhoneServer _server;

    /// <summary>
    /// The audio service of Android, with the music volume
    /// </summary>
    private readonly AudioManager _audio;

    /// <summary>
    /// The handler of the main thread, where the changes of the player are shown
    /// </summary>
    private readonly Handler _main = new Handler(Looper.MainLooper!);

    /// <summary>
    /// The observer of the settings of the system, the music volume among them
    /// </summary>
    private readonly MusicObserver _music;

    /// <summary>
    /// The log, which gets the scale of the music volume read
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The callback of the volume of the route of media
    /// </summary>
    private readonly RouteVolume _route;

    /// <summary>
    /// The volume of the running player the page follows, if any
    /// </summary>
    private Playback.PlayerVolume? _followed;

    /// <summary>
    /// The volume of the phone shown, null while the volume of the player on the music server is shown
    /// </summary>
    private Phone? _phone;

    /// <summary>
    /// How many positions the music volume of Android has above its minimum, while the levels of <see cref="Volume"/>
    /// are its positions; null otherwise
    /// </summary>
    private int? _positions;

    /// <summary>
    /// The scale of the music volume, once read for the volume followed
    /// </summary>
    private MusicScale? _scale;

    #endregion

    #region Constructor

    /// <summary>
    /// Follows the volume of the phone or of the player on the music server
    /// </summary>
    /// <param name="player">The player of the phone</param>
    /// <param name="host">The host of the player, which tells when it starts and stops</param>
    /// <param name="server">LuxDSP, with the volume of the player on the music server</param>
    /// <param name="logger">The log, which gets the scale of the music volume read</param>
    public PhoneVolume(LuxDroidPlayer player, LuxDroidHost host, PhoneServer server, ILogger<PhoneVolume> logger)
    {
        Context context = Android.App.Application.Context;

        this._player = player;
        this._host = host;
        this._server = server;
        this._logger = logger;
        this._audio = (AudioManager)context.GetSystemService(Context.AudioService)!;
        this._music = new MusicObserver(this.Refresh, this._main);
        this._route = new RouteVolume(this.Refresh);
        server.Changed += this.Refresh;
        host.StateChanged += this.Follow;
        context.ContentResolver!.RegisterContentObserver(AndroidSettings.System.ContentUri!, true, this._music);
        Router.AddCallback(MediaRouteType.LiveAudio, this._route);
        this.Follow();
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised when <see cref="Volume"/> changed
    /// </summary>
    public event Action? Changed;

    #endregion

    #region Public methods

    /// <summary>
    /// The text of <paramref name="value"/>, a level of <see cref="Volume"/>: «7/15» for a position of the music
    /// volume of Android, a level in dB with one decimal for a step of the player or the volume of the music server,
    /// minus infinity for silence
    /// </summary>
    /// <param name="value">The level</param>
    /// <returns>The text of the level</returns>
    public string Level(double? value)
    {
        if (this._positions is not null)
            return $"{value:0}/{this._positions}";
        return (value?.ToString("0.0", CultureInfo.CurrentCulture) ?? CultureInfo.CurrentCulture.NumberFormat.NegativeInfinitySymbol) + " dB";
    }

    /// <summary>
    /// Sets the volume to one of the levels of its scale
    /// </summary>
    /// <param name="level">The level; null for silence</param>
    /// <returns>A task that fails when the server did not take it</returns>
    public Task SetLevelAsync(double? level)
    {
        Phone? target = this._phone;
        int position;

        if (target is null)
            return this._server.SendAsync(new PlayerCommand.SetVolume(level));

        position = this.Volume?.Scale?.IndexOf(level) ?? -1;
        if (position >= 0)
        {
            if (target.Steps)
            {
                target.Player.Set((uint)target.Indices[position]);
            }
            else
            {
                this._audio.SetStreamVolume(Stream.Music, Math.Min(target.Indices[position], this._audio.GetStreamMaxVolume(Stream.Music) - 1), 0);
            }
        }
        this.Refresh();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Mutes the volume, or takes the mute away
    /// </summary>
    /// <param name="muted">Whether the volume is muted</param>
    /// <returns>A task that fails when the server did not take it</returns>
    public Task SetMutedAsync(bool muted)
    {
        Phone? target = this._phone;

        if (target is null)
            return this._server.SendAsync(new PlayerCommand.SetMute(muted));

        target.Player.Mute(muted);
        if (!target.Steps)
            this._audio.AdjustStreamVolume(Stream.Music, muted ? Adjust.Mute : Adjust.Unmute, 0);
        this.Refresh();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        this._followed?.Changed -= this.OnPlayerVolume;
        this._followed = null;
        this._server.Changed -= this.Refresh;
        this._host.StateChanged -= this.Follow;
        this.Changed = null;
        Router.RemoveCallback(this._route);
        Android.App.Application.Context.ContentResolver!.UnregisterContentObserver(this._music);
        this._main.RemoveCallbacksAndMessages(null);
        this._route.Dispose();
        this._music.Dispose();
        this._main.Dispose();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Shows a change of the volume of the player, which the player raises on its own threads
    /// </summary>
    private void OnPlayerVolume()
    {
        this._main.Post(this.Refresh);
    }

    /// <summary>
    /// Follows the volume of the player that runs, which a new start of the player replaces: on a driver of Android
    /// always, on the USB driver while it is not aligned to the music server or its volume is fixed
    /// </summary>
    private void Follow()
    {
        PlayerSetup? setup = this._player.Setup;
        Playback.PlayerVolume? running = null;

        if (this._player.Running && setup is not null
            && (setup.Driver.AndroidDevice is not null || !setup.AlignVolume || this._player.Volume?.Fixed == true))
            running = this._player.Volume;

        if (!ReferenceEquals(running, this._followed))
        {
            this._followed?.Changed -= this.OnPlayerVolume;
            this._followed = running;
            this._followed?.Changed += this.OnPlayerVolume;
            this._scale = null;
        }
        this.Refresh();
    }

    /// <summary>
    /// Reads the volume shown: a fixed volume; the steps of the player, each at its level; the music volume of
    /// Android, each index at its position from the minimum; or the volume of the player on the music server
    /// </summary>
    private void Refresh()
    {
        Playback.PlayerVolume? volume = this._followed;

        this._positions = null;
        if (volume is null)
        {
            this._phone = null;
            this.Volume = this._server.Current?.Player.Volume;
        }
        else if (volume.Fixed)
        {
            this._phone = null;
            this.Volume = new ServerVolume(VolumeKind.Fixed, null, null, false);
        }
        else
        {
            uint? step = volume.Step;
            Control control = step is not null ? StepLevels(volume, step.Value) : this.MusicLevels(volume);

            this._phone = new Phone(volume, control.Steps, control.Indices);
            this.Volume = new ServerVolume(VolumeKind.Absolute, control.Level, control.Scale, control.Muted);
        }
        this.Changed?.Invoke();
    }

    /// <summary>
    /// The steps of the player, each at its level in dB, neighbouring steps with the same level one position of the bar
    /// </summary>
    /// <param name="volume">The volume of the running player</param>
    /// <param name="step">The step set</param>
    /// <returns>The control</returns>
    private static Control StepLevels(Playback.PlayerVolume volume, uint step)
    {
        List<double?> levels = new List<double?>((int)volume.Count + 1);
        VolumeBar bar;

        for (int index = 0; index <= (int)volume.Count; index++)
            levels.Add(volume.Db((uint)index));
        bar = VolumeBar.Of(levels, 0, (int)step);
        return new Control(bar.Indices, bar.Scale, bar.Level, volume.Muted, true);
    }

    /// <summary>
    /// The music volume of Android, each index at its position from the minimum, its scale read once for the volume
    /// followed; it sets <see cref="_positions"/>. The mute of the app holds while the music volume is still muted: an
    /// unmute given outside the app ends it.
    /// </summary>
    /// <param name="volume">The volume of the running player</param>
    /// <returns>The control</returns>
    private Control MusicLevels(Playback.PlayerVolume volume)
    {
        MusicScale scale;
        int[] indices;
        List<double?> positions;
        int current;
        bool muted = false;

        this._scale ??= VolumeKeys.ReadMusicScale(this._audio, this._player.Setup?.Driver.AndroidDevice, this._logger);
        scale = this._scale.Value;
        this._positions = scale.Positions;
        indices = new int[scale.Positions + 1];
        positions = new List<double?>(scale.Positions + 1);
        for (int position = 0; position <= scale.Positions; position++)
        {
            indices[position] = scale.First + position;
            positions.Add(position);
        }
        current = Math.Clamp(this._audio.GetStreamVolume(Stream.Music) - scale.First, 0, scale.Positions);
        if (this._audio.IsStreamMute(Stream.Music))
        {
            muted = volume.Muted;
        }
        else if (volume.Muted)
        {
            volume.Mute(false);
        }
        return new Control(indices, positions, current, muted, false);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The volume shown; null without one
    /// </summary>
    public ServerVolume? Volume { get; private set; }

    /// <summary>
    /// The media router of Android, which tells the changes of the volume of the route of media
    /// </summary>
    private static MediaRouter Router => (MediaRouter)Android.App.Application.Context.GetSystemService(Context.MediaRouterService)!;

    #endregion

    #region Nested classes

    /// <summary>
    /// The volume of the phone shown
    /// </summary>
    /// <param name="Player">The volume of the running player</param>
    /// <param name="Steps">Whether the levels are the steps of the player; otherwise they are the music volume of Android</param>
    /// <param name="Indices">The step, or the index of the music volume of Android, of each level of the scale</param>
    private sealed record Phone(Playback.PlayerVolume Player, bool Steps, int[] Indices);

    /// <summary>
    /// The control of the volume of the phone
    /// </summary>
    /// <param name="Indices">The step, or the index of the music volume of Android, of each position of the bar</param>
    /// <param name="Scale">The level of each position of the bar</param>
    /// <param name="Level">The level of the position set</param>
    /// <param name="Muted">Whether the app muted the volume</param>
    /// <param name="Steps">Whether the positions are the steps of the player; otherwise they are the music volume of Android</param>
    private sealed record Control(int[] Indices, List<double?> Scale, double? Level, bool Muted, bool Steps);

    /// <summary>
    /// The volume of the route of media changed: Android tells it as soon as the music volume changes on the
    /// speaker, wired outputs and Bluetooth
    /// </summary>
    private sealed class RouteVolume : MediaRouter.SimpleCallback
    {
        /// <summary>
        /// Reads the change
        /// </summary>
        private readonly Action _changed;

        /// <summary>
        /// Creates the callback
        /// </summary>
        /// <param name="changed">Reads the change</param>
        public RouteVolume(Action changed)
        {
            this._changed = changed;
        }

        /// <inheritdoc />
        public override void OnRouteVolumeChanged(MediaRouter? router, MediaRouter.RouteInfo? info)
        {
            this._changed();
        }
    }

    /// <summary>
    /// A setting of the system changed, the music volume among them, which Android writes there half a second after
    /// a change on any output
    /// </summary>
    private sealed class MusicObserver : ContentObserver
    {
        /// <summary>
        /// Reads the change
        /// </summary>
        private readonly Action _changed;

        /// <summary>
        /// Creates the observer
        /// </summary>
        /// <param name="changed">Reads the change</param>
        /// <param name="handler">The handler of the main thread</param>
        public MusicObserver(Action changed, Handler handler) : base(handler)
        {
            this._changed = changed;
        }

        /// <inheritdoc />
        public override void OnChange(bool selfChange)
        {
            this._changed();
        }
    }

    #endregion
}
