using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics.Drawables;
using Android.Media;
using Android.Media.Session;
using Android.Net.Wifi;
using Android.OS;
using Microsoft.Extensions.Logging;
using LuxDroid.Playback;
using LuxDroid.Settings;
using LuxHPA.Player.Configuration;
using LuxHPA.Api;
using MediaPlaybackState = Android.Media.Session.PlaybackState;
using PlayState = LuxHPA.Api.PlayState;

namespace LuxDroid.Platform;

/// <summary>
/// A running player, as the media session and the notification show it
/// </summary>
/// <param name="Name">The name of the player</param>
/// <param name="Output">The output and the driver it plays on, as the app names them</param>
/// <param name="AndroidDevice">The Android device the player plays on, where Android plays media and its music volume
/// attenuates; null on the USB driver, where the player sets the volume in the steps of the volume keys</param>
/// <param name="Volume">The volume of the player</param>
public sealed record RunningPlayer(string Name, string Output, int? AndroidDevice, Playback.PlayerVolume Volume);

/// <summary>
/// Foreground service of type mediaPlayback that keeps playback running in the background: it enters the
/// foreground while the app is visible, when the player is turned on or a test file starts, and stays there
/// while the player is on, also while the player waits for its DAC or for LuxDSP, so that the player starts
/// with the app in the background or the screen off. It holds a partial wake lock that keeps the CPU running
/// while the screen is off and a Wi-Fi lock that keeps the stream from LuxDSP out of the power saving of the
/// Wi-Fi. While the player runs, the service holds its media session: with the player in the control of
/// LuxDSP, which <see cref="NowPlayingFeed"/> follows, the notification shows the track the player plays, with its
/// cover, and the commands of the notification, the headset and Bluetooth go to LuxDSP; otherwise it shows the player
/// and its output. The session and the notification are published again only when what they show changed.
/// <see cref="VolumeKeys"/> decides who follows the volume keys. The service holds the audio focus of media while
/// the player runs, and asks for it again when the player plays without it: as the Behavior settings say, a call
/// pauses LMS with the pause button of the remote of the player and resumes it when the call ends, another app that
/// takes the audio pauses it, either may release the USB DAC, and removing the app from the recent apps stops the
/// player. The static members run on the main thread; the service stops only after it has entered the foreground, as
/// Android requires of a service started with <c>startForegroundService</c>.
/// </summary>
[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
public sealed class PlaybackService : Android.App.Service
{
    #region Constants

    /// <summary>
    /// The tag of the wake lock and of the Wi-Fi lock
    /// </summary>
    private const string WAKE_LOCK_TAG = "LuxDroid:playback";

    /// <summary>
    /// The tag of the media session
    /// </summary>
    private const string SESSION_TAG = "LuxDroid";

    #endregion

    #region Static fields

    /// <summary>
    /// The player is on; main thread
    /// </summary>
    private static bool s_playerOn;

    /// <summary>
    /// A test file plays; main thread
    /// </summary>
    private static bool s_testing;

    /// <summary>
    /// The service was started and not stopped since; main thread
    /// </summary>
    private static bool s_started;

    /// <summary>
    /// The player that runs, if any; main thread
    /// </summary>
    private static RunningPlayer? s_player;

    /// <summary>
    /// The service once it is in the foreground; main thread
    /// </summary>
    private static PlaybackService? s_running;

    #endregion

    #region Class fields

    /// <summary>
    /// The handler of the main thread, where the events of the player and of the session are handled
    /// </summary>
    private readonly Handler _main = new Handler(Looper.MainLooper!);

    /// <summary>
    /// Keeps the CPU running with the screen off, while the service lives
    /// </summary>
    private PowerManager.WakeLock _wakeLock = null!;

    /// <summary>
    /// Keeps the Wi-Fi out of power saving, while the service lives
    /// </summary>
    private WifiManager.WifiLock _wifiLock = null!;

    /// <summary>
    /// The media session of the player that runs
    /// </summary>
    private MediaSession _session = null!;

    /// <summary>
    /// Publishes the player to the session
    /// </summary>
    private SessionPublisher _sessionState = null!;

    /// <summary>
    /// The notification of the service
    /// </summary>
    private PlaybackNotification _notification = null!;

    /// <summary>
    /// The audio focus of media
    /// </summary>
    private PlaybackFocus _focus = null!;

    /// <summary>
    /// Where the service logs
    /// </summary>
    private ILogger _logger = null!;

    /// <summary>
    /// The player of the phone
    /// </summary>
    private LuxDroidPlayer _luxDroidPlayer = null!;

    /// <summary>
    /// The settings of the app
    /// </summary>
    private AppSettingsStore _settings = null!;

    /// <summary>
    /// The player the session belongs to, while it runs
    /// </summary>
    private RunningPlayer? _attached;

    /// <summary>
    /// The player of the phone in the control of LuxDSP, while the session belongs to a player
    /// </summary>
    private NowPlayingFeed? _feed;

    /// <summary>
    /// Who follows the volume keys, while the session belongs to a player
    /// </summary>
    private VolumeKeys? _volume;

    /// <summary>
    /// The player of the session streams to a USB DAC, from the open of its output to its close
    /// </summary>
    private bool _usbStreaming;

    #endregion

    #region Public methods

    /// <inheritdoc />
    public override void OnCreate()
    {
        PackageManager packages;
        Intent? launch;
        AudioManager audio;
        NotificationManager notifications;

        base.OnCreate();
        this._logger = Services.GetRequiredService<ILogger<PlaybackService>>();
        this._luxDroidPlayer = Services.GetRequiredService<LuxDroidPlayer>();
        this._settings = Services.GetRequiredService<AppSettingsStore>();
        this._settings.Changed += this.Refresh;
        this._luxDroidPlayer.OutputOpenChanged += this.OnOutputOpenChanged;
        audio = (AudioManager)this.GetSystemService(AudioService)!;
        notifications = (NotificationManager)this.GetSystemService(NotificationService)!;
        this._wakeLock = ((PowerManager)this.GetSystemService(PowerService)!).NewWakeLock(WakeLockFlags.Partial, WAKE_LOCK_TAG)!;
        this._wakeLock.SetReferenceCounted(false);
        // Held for the whole playback, which ends only when it is stopped
        this._wakeLock.Acquire();
        // The only mode that holds with the screen off; from Android 14 it becomes the low latency one, which holds
        // only with the screen on
#pragma warning disable CA1422
        this._wifiLock = ((WifiManager)this.ApplicationContext!.GetSystemService(WifiService)!).CreateWifiLock(Android.Net.WifiMode.FullHighPerf, WAKE_LOCK_TAG)!;
#pragma warning restore CA1422
        this._wifiLock.SetReferenceCounted(false);
        this._wifiLock.Acquire();
        this._logger.LogInformation("partial wake lock and Wi-Fi lock held");
        notifications.CreateNotificationChannel(
            new NotificationChannel(PlaybackNotification.CHANNEL_ID, this.GetString(Resource.String.luxdroid_playback_channel), NotificationImportance.Low));
        this._session = new MediaSession(this, SESSION_TAG);
        this._session.SetCallback(new Commands(this), this._main);
        packages = this.PackageManager!;
        launch = packages.GetLaunchIntentForPackage(this.PackageName!);
        if (launch is not null)
            this._session.SetSessionActivity(PendingIntent.GetActivity(this, 0, launch, PendingIntentFlags.Immutable));
        this._focus = new PlaybackFocus(
            audio, this._main, this._luxDroidPlayer, this._settings, this._logger, () => this._feed?.Snapshot?.Player.State == PlayState.Playing);
        this._notification = new PlaybackNotification(this, this._session, notifications);
        this._sessionState = new SessionPublisher(this, this._session);
        this._logger.LogInformation("playback service created");
    }

    /// <inheritdoc />
    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        Notification notification = this._notification.Foreground(this._attached, this._feed);
        MediaController.TransportControls transport;

        if (OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            this.StartForeground(PlaybackNotification.NOTIFICATION_ID, notification, ForegroundService.TypeMediaPlayback);
        }
        else
        {
            this.StartForeground(PlaybackNotification.NOTIFICATION_ID, notification);
        }
        if (s_running != this)
        {
            this._logger.LogInformation("playback service in foreground");
            s_running = this;
        }
        if (!s_started)
        {
            this._logger.LogInformation("player off and playback ended before the service reached the foreground");
            this.StopSelf();
            return StartCommandResult.NotSticky;
        }
        if (this._attached != s_player)
            this.Attach(s_player);
        transport = this._session.Controller.GetTransportControls();
        switch (intent?.Action)
        {
            case PlaybackNotification.ACTION_PLAY:
                transport.Play();
                break;
            case PlaybackNotification.ACTION_PAUSE:
                transport.Pause();
                break;
            case PlaybackNotification.ACTION_NEXT:
                transport.SkipToNext();
                break;
            case PlaybackNotification.ACTION_PREVIOUS:
                transport.SkipToPrevious();
                break;
        }
        return StartCommandResult.NotSticky;
    }

    /// <inheritdoc />
    public override void OnDestroy()
    {
        if (s_running == this)
            s_running = null;
        this.Attach(null);
        this._settings.Changed -= this.Refresh;
        this._luxDroidPlayer.OutputOpenChanged -= this.OnOutputOpenChanged;
        this._session.Release();
        this._wifiLock.Release();
        this._wakeLock.Release();
        this._logger.LogInformation("playback service destroyed, wake lock and Wi-Fi lock released");
        base.OnDestroy();
    }

    /// <inheritdoc />
    public override IBinder? OnBind(Intent? intent)
    {
        return null;
    }

    /// <summary>
    /// The app was removed from the recent apps: with the Behavior setting the player and any test file stop
    /// </summary>
    /// <param name="rootIntent">The intent of the task removed</param>
    public override void OnTaskRemoved(Intent? rootIntent)
    {
        if (!this._settings.Behavior.StopOnTaskRemoval)
            return;
        this._logger.LogInformation("app removed from the recent apps: the player stops");
        Services.GetRequiredService<LuxDroidHost>().ShutDown();
    }

    /// <summary>
    /// The player is turned on, with the app visible: the service runs until <see cref="PlayerOff"/>. Main thread
    /// </summary>
    /// <param name="context">The context the service starts from</param>
    public static void PlayerOn(Context context)
    {
        s_playerOn = true;
        Hold(context);
    }

    /// <summary>
    /// The player is turned off: the service stops unless a test file plays. Main thread
    /// </summary>
    public static void PlayerOff()
    {
        s_playerOn = false;
        Release();
    }

    /// <summary>
    /// A test file started, which the app plays while visible: it starts the service. Main thread
    /// </summary>
    /// <param name="context">The context the service starts from</param>
    public static void TestStarted(Context context)
    {
        s_testing = true;
        Hold(context);
    }

    /// <summary>
    /// A test file ended: the service stops unless the player is on. Main thread
    /// </summary>
    public static void TestEnded()
    {
        s_testing = false;
        Release();
    }

    /// <summary>
    /// The volume keys of <paramref name="activity"/>, and of the pages open over it in windows of their own, go to the
    /// session of the player on the USB driver while it runs, paused as while it plays: a media controller takes them
    /// from any stream, while the session gets them from Android only while it plays. Otherwise they go to the music
    /// volume the activity suggests. Main thread
    /// </summary>
    /// <param name="activity">The activity of the app</param>
    public static void HandKeys(Activity activity)
    {
        PlaybackService? service = s_running;
        MediaController? controller = service is not null && service._attached is not null && service._attached.AndroidDevice is null
            ? new MediaController(activity, service._session.SessionToken!)
            : null;

        activity.MediaController = controller;
        // A modal page, the player among them, is a dialog: its window takes the music volume of the activity, which
        // bypasses its controller, and the silent track playing on the music stream would have Android move that volume
        if (activity is AndroidX.Fragment.App.FragmentActivity owner)
        {
            foreach (AndroidX.Fragment.App.Fragment fragment in owner.SupportFragmentManager.Fragments)
            {
                if (fragment is AndroidX.Fragment.App.DialogFragment { Dialog.Window: Android.Views.Window window })
                    window.MediaController = controller;
            }
        }
    }

    /// <summary>
    /// The player of <paramref name="started"/> runs. Main thread
    /// </summary>
    /// <param name="started">The player</param>
    public static void PlayerStarted(RunningPlayer started)
    {
        s_player = started;
        s_running?.Attach(started);
    }

    /// <summary>
    /// The player stopped. Main thread
    /// </summary>
    public static void PlayerStopped()
    {
        s_player = null;
        s_running?.Attach(null);
    }

    /// <summary>
    /// Called when the user leaves the app, as with Home, and the Behavior setting «Release the DAC on Home» is on: LMS
    /// pauses where it plays, with the pause button of the remote of the player, and the player on the USB driver
    /// closes its output, which gives its DAC to Android, until the app is visible again. Main thread
    /// </summary>
    public static void ReleaseDac()
    {
        PlaybackService? service = s_running;

        if (service is null || service._attached is null || service._luxDroidPlayer.Setup?.Driver.Backend != LuxHPA.Output.Backend.AndroidUsb)
            return;
        if (service._luxDroidPlayer.Playback == RemotePlayback.Playing)
            service._luxDroidPlayer.PressPause();
        service._luxDroidPlayer.ReleaseDac(DacRelease.Home);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Starts the service, once: Android allows it only while the app is visible
    /// </summary>
    /// <param name="context">The context the service starts from</param>
    private static void Hold(Context context)
    {
        if (s_started)
            return;
        s_started = true;
        context.StartForegroundService(new Intent(context, typeof(PlaybackService)));
    }

    /// <summary>
    /// Stops the service, or lets it stop once it is in the foreground, when nothing holds it
    /// </summary>
    private static void Release()
    {
        if (!s_started || s_playerOn || s_testing)
            return;
        s_started = false;
        s_running?.StopSelf();
        s_running = null;
    }

    /// <summary>
    /// Gives the session to <paramref name="target"/>, or takes it back with null
    /// </summary>
    /// <param name="target">The player that runs; null for none</param>
    private void Attach(RunningPlayer? target)
    {
        Activity? activity;

        if (this._attached is not null)
        {
            this._attached.Volume.Followed -= this.OnVolumeFollowed;
            this._attached.Volume.MusicAsked -= this.OnMusicAsked;
        }
        this._volume?.Release();
        this._volume = null;
        this._feed?.Dispose();
        this._feed = null;
        this._focus.Abandon();
        this._usbStreaming = false;
        this._attached = target;
        this._sessionState.Reset();
        activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity;
        if (activity is not null)
            HandKeys(activity);
        if (target is null)
        {
            this._session.Active = false;
            return;
        }
        this._volume = new VolumeKeys(this, this._session, target.Volume, target.AndroidDevice, this._logger);
        target.Volume.Followed += this.OnVolumeFollowed;
        target.Volume.MusicAsked += this.OnMusicAsked;
        this._session.Active = true;
        this._focus.Request();
        this._logger.LogInformation("media session of {Name}", target.Name);
        this._feed = new NowPlayingFeed(Services, this.FeedChanged);
        this.Update();
        this.Refresh();
        this.FollowStream();
    }

    /// <summary>
    /// The player took the volume LMS asked for, at <paramref name="step"/>: the session shows it. A thread of the
    /// player
    /// </summary>
    /// <param name="step">The step of the player</param>
    private void OnVolumeFollowed(uint step)
    {
        this._main.Post(() => this._volume?.Follow(step));
    }

    /// <summary>
    /// The music server asked for the neutral <paramref name="volume"/> while Android attenuates: the music volume of
    /// Android takes it. A thread of the player
    /// </summary>
    /// <param name="volume">The neutral volume asked for, 0 to 100; null when the music server mutes</param>
    private void OnMusicAsked(int? volume)
    {
        this._main.Post(() => this._volume?.Music(volume));
    }

    /// <summary>
    /// The output of the player opened or closed: whether it streams to a USB DAC is read again. A thread of the player
    /// </summary>
    private void OnOutputOpenChanged()
    {
        this._main.Post(this.FollowStream);
    }

    /// <summary>
    /// Follows whether the player of the session streams to a USB DAC, from the open of its output to its close: the
    /// silent track and the volume fix run meanwhile. Main thread
    /// </summary>
    private void FollowStream()
    {
        bool streaming = this._attached is not null && this._attached.AndroidDevice is null && this._luxDroidPlayer.Stream is not null;

        if (streaming == this._usbStreaming)
            return;
        this._usbStreaming = streaming;
        this.RefreshVolume();
    }

    /// <summary>
    /// The settings or the state of the player changed: the silent track and the volume fix follow them
    /// </summary>
    private void Refresh()
    {
        this._main.Post(this.RefreshVolume);
    }

    /// <summary>
    /// Has the silent track and the volume fix follow the USB stream, the state the session shows and the settings.
    /// Main thread
    /// </summary>
    private void RefreshVolume()
    {
        this._volume?.Refresh(this._usbStreaming, this._sessionState.Playing, this._settings.Volume.PlaySilence, this._settings.Volume.VolumeFix);
    }

    /// <summary>
    /// The player of the phone in the control of LuxDSP may have changed: the focus is asked again when it plays
    /// without it, and the session and the notification follow it
    /// </summary>
    private void FeedChanged()
    {
        if (this._feed?.Snapshot?.Player.State == PlayState.Playing && !this._focus.Held)
            this._focus.Request();
        this.Update();
    }

    /// <summary>
    /// Publishes the player, and its state in the control of LuxDSP, to the session and the notification, when they
    /// changed since the last time: the silent track and the volume fix follow a new state the session shows
    /// </summary>
    private void Update()
    {
        bool wasPlaying = this._sessionState.Playing;

        if (!this._sessionState.Publish(this._attached, this._feed))
            return;
        if (this._sessionState.Playing != wasPlaying)
            this.Refresh();
        if (s_running == this)
            this._notification.Show(this._attached, this._feed);
    }

    /// <summary>
    /// Sends <paramref name="command"/> to the player of the phone in the control of LuxDSP, when the player takes
    /// <paramref name="kind"/> now
    /// </summary>
    /// <param name="kind">The command as the player lists it</param>
    /// <param name="command">The command</param>
    private void Send(TransportCommand kind, PlayerCommand command)
    {
        if (this._feed?.Snapshot?.Player.Commands.Contains(kind) == true)
            this._feed.Send(command);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The services of the app
    /// </summary>
    private static IServiceProvider Services => IPlatformApplication.Current!.Services;

    #endregion

    #region Nested classes

    /// <summary>
    /// The commands of the notification, the headset and Bluetooth, sent to LuxDSP when the player takes them now:
    /// play also takes back a USB DAC the player gave to Android, and the audio focus
    /// </summary>
    private sealed class Commands : MediaSession.Callback
    {
        /// <summary>
        /// The service
        /// </summary>
        private readonly PlaybackService _owner;

        /// <summary>
        /// Sends the commands of the session of <paramref name="owner"/>
        /// </summary>
        /// <param name="owner">The service</param>
        public Commands(PlaybackService owner)
        {
            this._owner = owner;
        }

        /// <inheritdoc />
        public override void OnPlay()
        {
            this._owner._luxDroidPlayer.ReacquireDac(Enum.GetValues<DacRelease>());
            if (this._owner._feed?.Snapshot is null)
                return;
            if (!this._owner._focus.Held)
                this._owner._focus.Request();
            this._owner.Send(TransportCommand.Play, new PlayerCommand.Play());
        }

        /// <inheritdoc />
        public override void OnPause()
        {
            this._owner.Send(TransportCommand.Pause, new PlayerCommand.Pause());
        }

        /// <inheritdoc />
        public override void OnSkipToNext()
        {
            this._owner.Send(TransportCommand.Next, new PlayerCommand.Next());
        }

        /// <inheritdoc />
        public override void OnSkipToPrevious()
        {
            this._owner.Send(TransportCommand.Previous, new PlayerCommand.Previous());
        }
    }

    #endregion
}
