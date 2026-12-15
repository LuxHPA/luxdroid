using System.Globalization;
using Android.Content;
using Android.Database;
using Android.Media;
using Android.Media.Session;
using Android.OS;
using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxDroid.Playback;
using AndroidSettings = Android.Provider.Settings;
using Stream = Android.Media.Stream;

namespace LuxDroid.Platform;

/// <summary>
/// Who follows the volume keys of the phone while the player runs. The keys act on the output the player plays on and
/// the phone owns the volume; a player aligned to the music server also takes the volume the music server sets.
/// On a driver of Android the player plays where Android plays media and its music volume follows the keys, from the
/// minimum the app lowers it to. On the USB driver the keys, of the phone or of the DAC, move the steps of the player
/// from the lowest one, which the DAC or the samples apply at once, while a DAC with a fixed volume shows Android a
/// fixed volume, which the keys do not move. Android gives the keys to the session only while it plays: while a USB
/// DAC plays, a silent track on the speaker keeps the app playing for Android, and the volume fix moves the player at
/// each change of the music volume, which the keys move on the phones that keep them from the session.
/// Aligned to the music server, on the USB driver the session shows the step the player follows and the keys go on
/// from it; on a driver of Android the music volume goes both ways as a neutral volume, through
/// <see cref="MusicScale"/>: linear in dB where Android gives credible levels, otherwise in proportion to the
/// positions, as before Android 9, which gives no level; never above the volume the music server asks for and never to
/// the maximum. Main thread.
/// </summary>
internal sealed class VolumeKeys
{
    #region Static fields

    /// <summary>
    /// The outputs the default route of MediaRouter stands for, in the order Android names it
    /// </summary>
    private static readonly AudioDeviceType[][] s_defaultRoute =
    [
        [AudioDeviceType.WiredHeadset, AudioDeviceType.WiredHeadphones, AudioDeviceType.LineAnalog],
        [AudioDeviceType.Dock],
        [AudioDeviceType.Hdmi],
        [AudioDeviceType.UsbHeadset, AudioDeviceType.UsbDevice],
        [AudioDeviceType.BuiltinSpeaker],
    ];

    /// <summary>
    /// The phone is a Xiaomi, where the silence plays only with the volume fix
    /// </summary>
    private static readonly bool s_isXiaomi = Build.Brand?.ToLowerInvariant() == "xiaomi";

    #endregion

    #region Class fields

    /// <summary>
    /// The context of the service
    /// </summary>
    private readonly Context _context;

    /// <summary>
    /// The media session of the player
    /// </summary>
    private readonly MediaSession _session;

    /// <summary>
    /// The volume of the player
    /// </summary>
    private readonly PlayerVolume _volume;

    /// <summary>
    /// The log
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The audio manager
    /// </summary>
    private readonly AudioManager _audio;

    /// <summary>
    /// The output of the Android driver the player plays on; null on the USB driver
    /// </summary>
    private readonly int? _device;

    /// <summary>
    /// The steps of the player as the volume of the session, on the USB driver
    /// </summary>
    private readonly StepProvider _provider;

    /// <summary>
    /// Follows the music volume for the volume fix
    /// </summary>
    private readonly MusicObserver _fixObserver;

    /// <summary>
    /// Follows the music volume while it goes both ways with the music server
    /// </summary>
    private readonly MusicObserver _alignObserver;

    /// <summary>
    /// The silent track, while it plays
    /// </summary>
    private SilentTrack? _silence;

    /// <summary>
    /// The music volume of Android before the volume fix, while it runs
    /// </summary>
    private int? _foundMusic;

    /// <summary>
    /// The index of the music volume the volume fix saw last
    /// </summary>
    private int _lastMusic;

    /// <summary>
    /// The index of the music volume last seen while it goes both ways with the music server
    /// </summary>
    private int? _alignedIndex;

    /// <summary>
    /// The index set for the music server until the music volume takes it
    /// </summary>
    private int? _askedIndex;

    /// <summary>
    /// The scale of the music volume on <see cref="_device"/>, once read: it stays the same while the player plays
    /// there
    /// </summary>
    private MusicScale? _scale;

    #endregion

    #region Constructor

    /// <summary>
    /// Gives the volume keys to the player of <paramref name="volume"/>, which sets the volume itself on the USB
    /// driver, while the music volume of Android attenuates on <paramref name="device"/>, the output of an Android
    /// driver
    /// </summary>
    /// <param name="context">The context of the service</param>
    /// <param name="session">The media session of the player</param>
    /// <param name="volume">The volume of the player</param>
    /// <param name="device">The output of the Android driver; null on the USB driver</param>
    /// <param name="logger">The log</param>
    public VolumeKeys(Context context, MediaSession session, PlayerVolume volume, int? device, ILogger logger)
    {
        this._context = context;
        this._session = session;
        this._volume = volume;
        this._device = device;
        this._logger = logger;
        this._audio = (AudioManager)context.GetSystemService(Context.AudioService)!;
        this._provider = new StepProvider(volume);
        this._fixObserver = new MusicObserver(this.FixMusicChanged);
        this._alignObserver = new MusicObserver(_ => this.AlignMusicChanged());
        if (device is null)
        {
            session.SetPlaybackToRemote(this._provider);
            return;
        }
        session.SetPlaybackToLocal(OutputCallbacks.Media);
        this.StartAligning();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// The player stopped: the keys go back to Android
    /// </summary>
    public void Release()
    {
        this.StopAligning();
        this.Silence(false);
        this.VolumeFix(false);
        this._session.SetPlaybackToLocal(OutputCallbacks.Media);
    }

    /// <summary>
    /// With a volume that is not fixed, as the settings ask: the silent track of <paramref name="playSilence"/> plays
    /// while a USB stream of the player runs and the session shows the player <paramref name="playing"/>: Android gives
    /// the keys to the session only then, and a music stream left playing in pause would take them to the music volume.
    /// The volume fix of <paramref name="volumeFix"/> runs in every state of the player on the USB driver, from Android
    /// 11. On Xiaomi phones the silence plays only with the volume fix.
    /// </summary>
    /// <param name="usbStreaming">The player streams to a USB DAC</param>
    /// <param name="playing">The session shows the player playing</param>
    /// <param name="playSilence">The setting of the silent track</param>
    /// <param name="volumeFix">The setting of the volume fix</param>
    public void Refresh(bool usbStreaming, bool playing, bool playSilence, bool volumeFix)
    {
        bool usb = usbStreaming && this._device is null && !this._volume.Fixed;

        this.Silence(usb && playing && playSilence && (!s_isXiaomi || volumeFix));
        this.VolumeFix(this._device is null && !this._volume.Fixed && volumeFix && OperatingSystem.IsAndroidVersionAtLeast(30) && !this._audio.IsVolumeFixed);
    }

    /// <summary>
    /// The player follows the volume the music server asked for at <paramref name="step"/>, which the session shows
    /// </summary>
    /// <param name="step">The step of the player</param>
    public void Follow(uint step)
    {
        int shown = (int)Math.Min(step, (uint)this._provider.MaxVolume);
        if (shown != this._provider.CurrentVolume)
            this._provider.CurrentVolume = shown;
    }

    /// <summary>
    /// The music server asks for the neutral <paramref name="volume"/> while the music volume goes both ways with it:
    /// the music volume takes the highest index whose neutral volume is not above it, below the maximum, or its minimum
    /// when the music server mutes, which does not go back to the music server
    /// </summary>
    /// <param name="volume">The neutral volume the music server asks for, 0 to 100; null when it mutes</param>
    public void Music(int? volume)
    {
        int index;

        if (!this._alignedIndex.HasValue)
            return;
        index = this.Scale().IndexOf(volume);
        this._logger.LogInformation("music server volume {Volume}: music volume of Android at index {Index}", volume?.ToString() ?? "muted", index);
        if (index == this._alignedIndex.Value)
            return;
        this._askedIndex = index;
        this.SetMusic(index);
    }

    /// <summary>
    /// The music volume of Android on the output <paramref name="device"/>, the speaker when none, with the levels
    /// Android gives; by position before Android 9, which gives neither levels nor a minimum other than 0
    /// </summary>
    /// <param name="audio">The audio manager</param>
    /// <param name="device">The output; null for the speaker</param>
    /// <param name="logger">The log, which gets the levels Android gives and whether they are credible</param>
    /// <returns>The scale of the music volume</returns>
    public static MusicScale ReadMusicScale(AudioManager audio, int? device, ILogger logger)
    {
        int maximum = audio.GetStreamMaxVolume(Stream.Music);
        AudioDeviceType type = AudioDeviceType.BuiltinSpeaker;
        int first;
        List<double?> levels;
        MusicScale scale;

        if (!OperatingSystem.IsAndroidVersionAtLeast(28))
        {
            logger.LogInformation("music volume of Android: indexes 0 to {Maximum}, no levels before Android 9, by position", maximum);
            return MusicScale.ByPosition(maximum + 1);
        }
        if (device is not null)
        {
            foreach (AudioDeviceInfo output in audio.GetDevices(GetDevicesTargets.Outputs) ?? [])
            {
                if (output.Id == device.Value)
                {
                    type = output.Type;
                    break;
                }
            }
        }
        first = audio.GetStreamMinVolume(Stream.Music);
        levels = new List<double?>(maximum - first + 1);
        for (int index = first; index <= maximum; index++)
        {
            float db = audio.GetStreamVolumeDb(Stream.Music, index, (int)type);
            levels.Add(float.IsFinite(db) ? db : null);
        }
        scale = MusicScale.OfLevels(first, levels);
        logger.LogInformation("music volume of Android on {Type}: indexes {First} to {Maximum}, levels {Levels}, {Use}",
            type, first, maximum, string.Join(' ', levels.Select(level => level?.ToString("R", CultureInfo.InvariantCulture) ?? "-inf")),
            scale.Credible ? "in dB" : "not credible, by position");
        return scale;
    }

    /// <summary>
    /// Whether Android plays media on the output <paramref name="id"/>, where its music volume and the volume keys act.
    /// From Android 13 Android tells the devices of media; before, the selected route of MediaRouter tells whether
    /// media goes to Bluetooth A2DP or to the default route, which stands for the first output present among wired
    /// headsets and headphones, dock, HDMI, USB and the speaker.
    /// </summary>
    /// <param name="context">The context of the app</param>
    /// <param name="id">The id of the output</param>
    /// <returns>True when Android plays media there</returns>
    public static bool IsMediaDevice(Context context, int id)
    {
        AudioManager audio = (AudioManager)context.GetSystemService(Context.AudioService)!;
        AudioDeviceInfo[] outputs;
        AudioDeviceInfo? device;
        MediaRouter router;
        MediaRouter.RouteInfo route;

        if (OperatingSystem.IsAndroidVersionAtLeast(33))
            return audio.GetAudioDevicesForAttributes(OutputCallbacks.Media).Any(media => media.Id == id);
        outputs = audio.GetDevices(GetDevicesTargets.Outputs) ?? [];
        device = outputs.FirstOrDefault(output => output.Id == id);
        if (device is null)
            return false;
        router = (MediaRouter)context.GetSystemService(Context.MediaRouterService)!;
        route = router.GetSelectedRoute(MediaRouteType.LiveAudio)!;
        if (route.DeviceType == MediaRouterDeviceType.Bluetooth)
        {
            List<AudioDeviceInfo> a2dp = outputs.Where(output => output.Type == AudioDeviceType.BluetoothA2dp).ToList();
            return a2dp.Any(output => output.Id == id) && (a2dp.Count == 1 || device.ProductName?.ToString() == route.GetName(context)?.ToString());
        }
        if (route != router.DefaultRoute)
            return false;
        // The default route stands for the first group of outputs that has one present
        foreach (AudioDeviceType[] types in s_defaultRoute)
        {
            foreach (AudioDeviceInfo output in outputs)
            {
                if (types.Contains(output.Type))
                    return types.Contains(device.Type);
            }
        }
        return false;
    }

    /// <summary>
    /// Lowers the music volume of Android, where it plays media, to its minimum; a device with a fixed volume has none
    /// to lower
    /// </summary>
    /// <param name="context">The context of the app</param>
    /// <param name="logger">The log</param>
    /// <returns>Whether it read back at the minimum, or the volume is fixed</returns>
    public static bool LowerMusic(Context context, ILogger logger)
    {
        AudioManager audio = (AudioManager)context.GetSystemService(Context.AudioService)!;
        int minimum;
        bool lowered;

        if (audio.IsVolumeFixed)
            return true;
        minimum = OperatingSystem.IsAndroidVersionAtLeast(28) ? audio.GetStreamMinVolume(Stream.Music) : 0;
        try
        {
            audio.SetStreamVolume(Stream.Music, minimum, 0);
        }
        catch (Java.Lang.SecurityException error)
        {
            logger.LogWarning("music volume not lowered: {Error}", error.Message);
            return false;
        }
        lowered = audio.GetStreamVolume(Stream.Music) == minimum;
        logger.LogInformation("music volume of Android {Where}", lowered ? $"at its minimum, {minimum}" : "not at its minimum");
        return lowered;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Starts the silent track when <paramref name="silent"/> and none plays, stops the one that plays otherwise
    /// </summary>
    /// <param name="silent">Whether the silent track plays</param>
    private void Silence(bool silent)
    {
        if (silent && this._silence is null)
        {
            this._silence = new SilentTrack(this._audio, this._logger);
        }
        else if (!silent)
        {
            this._silence?.Stop();
            this._silence = null;
        }
    }

    /// <summary>
    /// Starts the volume fix when <paramref name="fixing"/> and it does not run, from the music volume found, which
    /// goes to the middle at its ends; stops it otherwise, back to the music volume found when that lowers it
    /// </summary>
    /// <param name="fixing">Whether the volume fix runs</param>
    private void VolumeFix(bool fixing)
    {
        if (fixing && this._foundMusic is null)
        {
            int found = this._audio.GetStreamVolume(Stream.Music);
            this._foundMusic = found;
            this._lastMusic = found;
            this._context.ContentResolver!.RegisterContentObserver(AndroidSettings.System.ContentUri!, true, this._fixObserver);
            this._logger.LogInformation("volume fix on: the music volume of Android at {Found}", found);
            this.CenterMusic();
        }
        else if (!fixing && this._foundMusic is not null)
        {
            int found = this._foundMusic.Value;
            this._foundMusic = null;
            this._context.ContentResolver!.UnregisterContentObserver(this._fixObserver);
            // Back to the level found, only when it lowers the music volume
            if (found < this._audio.GetStreamVolume(Stream.Music))
                this.SetMusic(found);
            this._logger.LogInformation("volume fix off");
        }
    }

    /// <summary>
    /// The scale of the music volume on the output of the player, read once
    /// </summary>
    /// <returns>The scale of the music volume</returns>
    private MusicScale Scale()
    {
        this._scale ??= ReadMusicScale(this._audio, this._device, this._logger);
        return this._scale.Value;
    }

    /// <summary>
    /// Sets the music volume of Android; a refusal goes to the log
    /// </summary>
    /// <param name="level">The index of the music volume</param>
    private void SetMusic(int level)
    {
        try
        {
            this._audio.SetStreamVolume(Stream.Music, level, 0);
        }
        catch (Java.Lang.SecurityException error)
        {
            this._logger.LogWarning("music volume not set to {Level}: {Error}", level, error.Message);
        }
    }

    /// <summary>
    /// Every change of the music volume moves the player, and the music volume stays where the keys took it
    /// until <see cref="CenterMusic"/> takes it back. A change up is one step at most, since the music volume of
    /// another route, such as headphones plugged in, can be far above it.
    /// </summary>
    /// <param name="selfChange">The change comes from the observer itself</param>
    private void FixMusicChanged(bool selfChange)
    {
        int index = this._audio.GetStreamVolume(Stream.Music);
        int moved = index - this._lastMusic;
        int steps;

        if (selfChange || moved == 0)
            return;
        steps = moved > 0 ? 1 : -moved;
        for (int step = 0; step < steps; step++)
            this._provider.CurrentVolume = (int)this._volume.Adjust(Math.Sign(moved));
        this._lastMusic = index;
        this.CenterMusic();
    }

    /// <summary>
    /// The music volume at its minimum or maximum, where a key cannot move it further, goes to the middle, so that the
    /// next key press moves it again. The fix runs only from Android 11, which gives the minimum.
    /// </summary>
    private void CenterMusic()
    {
#pragma warning disable CA1416
        int minimum = this._audio.GetStreamMinVolume(Stream.Music);
#pragma warning restore CA1416
        int maximum = this._audio.GetStreamMaxVolume(Stream.Music);

        if (this._lastMusic != minimum && this._lastMusic != maximum)
            return;
        this._lastMusic = (minimum + maximum) / 2;
        this.SetMusic(this._lastMusic);
    }

    /// <summary>
    /// The music volume of Android, on the output of an Android driver, starts going both ways with the music server
    /// when the player aligns to it, and reports its level at once
    /// </summary>
    private void StartAligning()
    {
        if (this._alignedIndex is not null || this._device is null || !this._volume.Aligned)
            return;
        this._context.ContentResolver!.RegisterContentObserver(AndroidSettings.System.ContentUri!, true, this._alignObserver);
        // No index seen yet: the current one goes to the music server
        this._alignedIndex = -1;
        this._askedIndex = null;
        this.AlignMusicChanged();
    }

    /// <summary>
    /// The music volume of Android stops going both ways with the music server
    /// </summary>
    private void StopAligning()
    {
        if (this._alignedIndex is null)
            return;
        this._context.ContentResolver!.UnregisterContentObserver(this._alignObserver);
        this._alignedIndex = null;
        this._askedIndex = null;
    }

    /// <summary>
    /// A new index of the music volume goes to the music server, unless it is the one set for the music server, at its
    /// neutral volume, which takes the same index back
    /// </summary>
    private void AlignMusicChanged()
    {
        int index;
        bool asked;

        if (this._alignedIndex is null)
            return;
        index = this._audio.GetStreamVolume(Stream.Music);
        if (index == this._alignedIndex)
            return;
        this._alignedIndex = index;
        asked = this._askedIndex == index;
        this._askedIndex = null;
        if (asked)
            return;
        this._volume.Music(this.Scale().VolumeOf(index));
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// The steps of the player as an absolute volume of the session; a fixed volume as a fixed one
    /// </summary>
    private sealed class StepProvider : VolumeProvider
    {
        /// <summary>
        /// The volume of the player
        /// </summary>
        private readonly PlayerVolume _volume;

        /// <summary>
        /// Shows the steps of <paramref name="volume"/>
        /// </summary>
        /// <param name="volume">The volume of the player</param>
        public StepProvider(PlayerVolume volume)
            : base(volume.Fixed ? VolumeControl.Fixed : VolumeControl.Absolute, volume.Fixed ? 0 : (int)volume.Count, 0)
        {
            this._volume = volume;
        }

        /// <inheritdoc />
        public override void OnSetVolumeTo(int target)
        {
            int step = Math.Clamp(target, 0, this.MaxVolume);
            if (step == this.CurrentVolume)
                return;
            this.CurrentVolume = step;
            this._volume.Key((uint)step);
        }

        /// <inheritdoc />
        public override void OnAdjustVolume(Adjust direction)
        {
            if (direction != 0)
                this.CurrentVolume = (int)this._volume.Adjust((int)direction);
        }
    }

    /// <summary>
    /// Follows the settings of the system, the music volume among them, on the main thread
    /// </summary>
    private sealed class MusicObserver : ContentObserver
    {
        /// <summary>
        /// Called at each change, with whether it comes from the observer itself
        /// </summary>
        private readonly Action<bool> _changed;

        /// <summary>
        /// Calls <paramref name="changed"/> at each change
        /// </summary>
        /// <param name="changed">Called with whether the change comes from the observer itself</param>
        public MusicObserver(Action<bool> changed) : base(new Handler(Looper.MainLooper!))
        {
            this._changed = changed;
        }

        /// <inheritdoc />
        public override void OnChange(bool selfChange)
        {
            this._changed(selfChange);
        }
    }

    #endregion
}
