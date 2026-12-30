// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Media;
using Android.Media.Session;
using Android.Net;
using Android.Net.Wifi;
using Android.OS;
using MediaSessionCompat = Android.Support.V4.Media.Session.MediaSessionCompat;
using AndroidX.Car.App.Connection;
using AndroidX.Media;
using AndroidX.Media.Utils;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Pages.Player;
using LuxDroid.Playback;
using LuxDroid.Server;
using LuxDroid.Settings;
using LuxHPA.Player.Configuration;
using LuxHPA.Api;
using LuxHPA.Api.Client;
using LuxHPA.Api.Json;
using LuxHPA.Api.Presentation;
using CarItem = Android.Support.V4.Media.MediaBrowserCompat.MediaItem;
using PlayState = LuxHPA.Api.PlayState;
using PlayerState = LuxDroid.Playback.PlayerState;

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
/// Android requires of a service started with <c>startForegroundService</c>; the locks are held only meanwhile.
/// The service is also the media browser Android Auto binds to, through <see cref="CarLibrary"/>: the token it gives is
/// the one of the media session. While Android Auto projects the phone on a car, as <see cref="CarConnection"/> tells it
/// while the service lives, whatever the clients bound, the player plays on the output of the car, the
/// session shows the player also while it is off, and a command of the car, play, an item or a search, turns the
/// player on, also when the user stopped it; the connection alone starts nothing.
/// </summary>
[Service(Exported = true, ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
[IntentFilter(new string[] { "android.media.browse.MediaBrowserService" })]
public sealed class PlaybackService : MediaBrowserServiceCompat
{
    #region Constants

    /// <summary>
    /// The package of Android Auto, the client that is the car
    /// </summary>
    private const string ANDROID_AUTO = "com.google.android.projection.gearhead";

    /// <summary>
    /// The items of the queue the car shows: the session sends the queue in several Binder transactions, which its
    /// size does not limit
    /// </summary>
    private const int CAR_QUEUE_SIZE = 500;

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

    /// <summary>
    /// The service while it lives, started or bound; main thread
    /// </summary>
    private static PlaybackService? s_created;

    /// <summary>
    /// The clients that browse the library besides the system, the app itself and the other apps of the system: Android
    /// Auto and the voice assistants of Google
    /// </summary>
    private static readonly string[] s_callers = { ANDROID_AUTO, "com.google.android.googlequicksearchbox", "com.google.android.apps.bard" };

    #endregion

    #region Class fields

    /// <summary>
    /// The handler of the main thread, where the events of the player and of the session are handled
    /// </summary>
    private readonly Handler _main = new Handler(Looper.MainLooper!);

    /// <summary>
    /// Keeps the CPU running with the screen off, while the service is in the foreground
    /// </summary>
    private PowerManager.WakeLock _wakeLock = null!;

    /// <summary>
    /// Keeps the Wi-Fi out of power saving, while the service is in the foreground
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
    /// The host of the player, which turns it on for the car and moves it to the output of the car
    /// </summary>
    private LuxDroidHost _host = null!;

    /// <summary>
    /// LuxDSP as the phone sees it, with the player of the music server that is the phone
    /// </summary>
    private PhoneServer _server = null!;

    /// <summary>
    /// The API of LuxDSP
    /// </summary>
    private LuxDspClient _client = null!;

    /// <summary>
    /// Why the music tabs cannot work, which the car shows in the same words
    /// </summary>
    private PhoneStatus _status = null!;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private IStringLocalizer<AppTexts> _texts = null!;

    /// <summary>
    /// The library as Android Auto browses it
    /// </summary>
    private CarLibrary _library = null!;

    /// <summary>
    /// Cancelled as the service is destroyed: the readings for the car on their way end
    /// </summary>
    private readonly CancellationTokenSource _closing = new CancellationTokenSource();

    /// <summary>
    /// The connection of the phone to a car, as Android Auto tells it
    /// </summary>
    private AndroidX.Lifecycle.LiveData _carConnection = null!;

    /// <summary>
    /// Follows <see cref="_carConnection"/> while the service lives
    /// </summary>
    private ProjectionWatch _projectionWatch = null!;

    /// <summary>
    /// Follows the default network of the phone for the whole life of the service
    /// </summary>
    private NetworkWatch _networkWatch = null!;

    /// <summary>
    /// Android Auto projects the phone on a car, as <see cref="_carConnection"/> tells it
    /// </summary>
    private bool _car;

    /// <summary>
    /// The commands of the car that wait for the player, from before they turn it on until the music server lists it
    /// </summary>
    private int _carCommands;

    /// <summary>
    /// The last command of the car did not play: its problem stays an error until it passes on its own, another
    /// command of the car comes, or the car connects or goes
    /// </summary>
    private bool _carFailed;

    /// <summary>
    /// <c>SystemClock.ElapsedRealtime</c> when the session took the player that runs: for <see cref="CarSession.WINDOW_SECONDS"/>
    /// after it the car sees the player on its way
    /// </summary>
    private long _attachedAt;

    /// <summary>
    /// <c>SystemClock.ElapsedRealtime</c> when the link to LuxDSP was lost, while the app reconnects: past
    /// <see cref="CarSession.WINDOW_SECONDS"/>, or after a command of the car that did not run, the car sees LuxDSP not
    /// reachable; null while the link is not lost
    /// </summary>
    private long? _lostAt;

    /// <summary>
    /// The version of the queue the session shows the car; null for none
    /// </summary>
    private string? _queueVersion;

    /// <summary>
    /// The item of the queue each item of the queue of the session stands for, by its index in the queue
    /// </summary>
    private Dictionary<long, string> _queueIds = new Dictionary<long, string>();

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
        Bundle slots = new Bundle();
        AudioManager audio;
        NotificationManager notifications;

        base.OnCreate();
        s_created = this;
        this._logger = Services.GetRequiredService<ILogger<PlaybackService>>();
        this._luxDroidPlayer = Services.GetRequiredService<LuxDroidPlayer>();
        this._settings = Services.GetRequiredService<AppSettingsStore>();
        this._host = Services.GetRequiredService<LuxDroidHost>();
        this._server = Services.GetRequiredService<PhoneServer>();
        this._client = Services.GetRequiredService<LuxDspClient>();
        this._status = Services.GetRequiredService<PhoneStatus>();
        this._texts = Services.GetRequiredService<IStringLocalizer<AppTexts>>();
        this._library = new CarLibrary(Services);
        this._settings.Changed += this.Refresh;
        this._luxDroidPlayer.OutputOpenChanged += this.OnOutputOpenChanged;
        this._server.LinkChanged += this.OnLinkChanged;
        this._host.StateChanged += this.OnPlayerStateChanged;
        audio = (AudioManager)this.GetSystemService(AudioService)!;
        notifications = (NotificationManager)this.GetSystemService(NotificationService)!;
        this._wakeLock = ((PowerManager)this.GetSystemService(PowerService)!).NewWakeLock(WakeLockFlags.Partial, WAKE_LOCK_TAG)!;
        this._wakeLock.SetReferenceCounted(false);
        // The only mode that holds with the screen off; from Android 14 it becomes the low latency one, which holds
        // only with the screen on
#pragma warning disable CA1422
        this._wifiLock = ((WifiManager)this.ApplicationContext!.GetSystemService(WifiService)!).CreateWifiLock(Android.Net.WifiMode.FullHighPerf, WAKE_LOCK_TAG)!;
#pragma warning restore CA1422
        this._wifiLock.SetReferenceCounted(false);
        notifications.CreateNotificationChannel(
            new NotificationChannel(PlaybackNotification.CHANNEL_ID, this.GetString(Resource.String.luxdroid_playback_channel), NotificationImportance.Low));
        this._session = new MediaSession(this, SESSION_TAG);
        this._session.SetCallback(new Commands(this), this._main);
        // Android Auto gives the place of previous and next to a custom action while the player does not take them
        slots.PutBoolean(MediaConstants.SessionExtrasKeySlotReservationSkipToPrev, true);
        slots.PutBoolean(MediaConstants.SessionExtrasKeySlotReservationSkipToNext, true);
        this._session.SetExtras(slots);
        // Android Auto takes the bare token of the media session of the framework, whose controllers read the state
        // and the metadata the session publishes
        this.SessionToken = MediaSessionCompat.Token.FromToken(this._session.SessionToken)!;
        packages = this.PackageManager!;
        launch = packages.GetLaunchIntentForPackage(this.PackageName!);
        if (launch is not null)
            this._session.SetSessionActivity(PendingIntent.GetActivity(this, 0, launch, PendingIntentFlags.Immutable));
        this._focus = new PlaybackFocus(
            audio, this._main, this._luxDroidPlayer, this._settings, this._logger, () => this._feed?.Snapshot?.Player.State == PlayState.Playing);
        this._notification = new PlaybackNotification(this, this._session, notifications);
        this._sessionState = new SessionPublisher(this, this._session, this._texts, this._library);
        // Told on the main thread, at once with the connection as it is now
        this._carConnection = new CarConnection(this).Type!;
        this._projectionWatch = new ProjectionWatch(this.OnCarConnection);
        this._carConnection.ObserveForever(this._projectionWatch);
        this._networkWatch = new NetworkWatch(this._luxDroidPlayer.Reconnect);
        ((ConnectivityManager)this.GetSystemService(ConnectivityService)!).RegisterDefaultNetworkCallback(this._networkWatch);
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
            // Held for the whole playback, which ends only when it is stopped
            this._wakeLock.Acquire();
            this._wifiLock.Acquire();
            this._logger.LogInformation("playback service in foreground, partial wake lock and Wi-Fi lock held");
            s_running = this;
        }
        if (!s_started)
        {
            this._logger.LogInformation("player off and playback ended before the service reached the foreground");
            s_running = null;
            this.StopForeground(StopForegroundFlags.Remove);
            this.ReleaseLocks();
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
        if (s_created == this)
            s_created = null;
        this._closing.Cancel();
        this._carConnection.RemoveObserver(this._projectionWatch);
        ((ConnectivityManager)this.GetSystemService(ConnectivityService)!).UnregisterNetworkCallback(this._networkWatch);
        if (this._car)
        {
            this._car = false;
            this._host.CarConnected(false);
        }
        this.Attach(null);
        this._settings.Changed -= this.Refresh;
        this._luxDroidPlayer.OutputOpenChanged -= this.OnOutputOpenChanged;
        this._server.LinkChanged -= this.OnLinkChanged;
        this._host.StateChanged -= this.OnPlayerStateChanged;
        this._session.Release();
        this.ReleaseLocks();
        this._logger.LogInformation("playback service destroyed");
        base.OnDestroy();
    }

    /// <summary>
    /// A client asks for the root of the library: the system, Android Auto, the voice assistants and the app itself
    /// get it, at once
    /// </summary>
    /// <param name="clientPackageName">The package of the client</param>
    /// <param name="clientUid">The user id of the client</param>
    /// <param name="rootHints">What the client asks of the tree, with the side of the images</param>
    /// <returns>The root, with the search; null for another client</returns>
    public override BrowserRoot? OnGetRoot(string clientPackageName, int clientUid, Bundle? rootHints)
    {
        PackageManager packages = this.PackageManager!;
        string[]? owned = packages.GetPackagesForUid(clientUid);
        int artPixels = rootHints?.GetInt(MediaConstants.BrowserRootHintsKeyMediaArtSizePixels, 0) ?? 0;
        ApplicationInfo client;
        Bundle extras = new Bundle();

        if (owned is null || !owned.Contains(clientPackageName))
            return null;
        if (clientUid != Process.MyUid() && clientUid != Process.SystemUid && !s_callers.Contains(clientPackageName))
        {
            client = OperatingSystem.IsAndroidVersionAtLeast(33)
                ? packages.GetApplicationInfo(clientPackageName, PackageManager.ApplicationInfoFlags.Of(0))
                : GetApplicationInfoBefore33(packages, clientPackageName);
            if ((client.Flags & ApplicationInfoFlags.System) == 0)
            {
                this._logger.LogInformation("{Package} may not browse the library", clientPackageName);
                return null;
            }
        }
        if (artPixels > 0)
            this._library.ArtPixels = artPixels;
        extras.PutBoolean(MediaConstants.BrowserServiceExtrasKeySearchSupported, true);
        return new BrowserRoot(new CarMediaId(CarNode.Root).ToString(), extras);
    }

    /// <summary>
    /// The children of an item of the tree, read and built away from the main thread with the control of the music
    /// server and the player of the phone as the main thread has them now
    /// </summary>
    /// <param name="parentId">The id of the item</param>
    /// <param name="result">Takes the children</param>
    public override void OnLoadChildren(string parentId, Result result)
    {
        CarMediaId? parent = CarMediaId.Parse(parentId);
        ControlInfo? info = this._server.Info;
        string? playerId = this._server.MusicServerPlayerId;

        if (parent is null)
        {
            this._logger.LogWarning("items for the car in {Parent} not read: not an id of the car", parentId);
            result.SendResult(null);
            return;
        }
        result.Detach();
        _ = Task.Run(() => this.SendAsync(parentId, result, this._library.ChildrenAsync(parent, info, playerId, this._closing.Token)));
    }

    /// <summary>
    /// The matches of a search of the car, read and built away from the main thread with the player of the phone as
    /// the main thread has it now
    /// </summary>
    /// <param name="query">The text searched</param>
    /// <param name="extras">What the car understood of it</param>
    /// <param name="result">Takes the matches</param>
    public override void OnSearch(string query, Bundle? extras, Result result)
    {
        string? playerId = this._server.MusicServerPlayerId;

        result.Detach();
        _ = Task.Run(() => this.SendAsync("search", result, this._library.SearchAsync(query, playerId, this._closing.Token)));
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
    /// The player of <paramref name="started"/> runs: the service takes it, in the foreground or bound by the car. Main
    /// thread
    /// </summary>
    /// <param name="started">The player</param>
    public static void PlayerStarted(RunningPlayer started)
    {
        s_player = started;
        s_created?.Attach(started);
    }

    /// <summary>
    /// The player stopped. Main thread
    /// </summary>
    public static void PlayerStopped()
    {
        s_player = null;
        s_created?.Attach(null);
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
    /// Starts the service, once: Android allows it while the app is visible, and a refusal from the background, as
    /// for a command of the car, goes to the log
    /// </summary>
    /// <param name="context">The context the service starts from</param>
    private static void Hold(Context context)
    {
        if (s_started)
            return;
        s_started = true;
        try
        {
            context.StartForegroundService(new Intent(context, typeof(PlaybackService)));
        }
        catch (Java.Lang.IllegalStateException error)
        {
            s_started = false;
            Services.GetRequiredService<ILogger<PlaybackService>>().LogWarning("playback service not started in the foreground: {Error}", error.Message);
        }
    }

    /// <summary>
    /// Takes the service out of the foreground and stops it, when nothing holds it: a client still bound, as the car,
    /// keeps it alive out of the foreground
    /// </summary>
    private static void Release()
    {
        PlaybackService? running = s_running;

        if (!s_started || s_playerOn || s_testing)
            return;
        s_started = false;
        s_running = null;
        if (running is null)
            return;
        running.StopForeground(StopForegroundFlags.Remove);
        running.ReleaseLocks();
        running.StopSelf();
    }

    /// <summary>
    /// The application info of a package, with the call Android 13 deprecates
    /// </summary>
    /// <param name="packages">The package manager</param>
    /// <param name="package">The package</param>
    /// <returns>The application info</returns>
    private static ApplicationInfo GetApplicationInfoBefore33(PackageManager packages, string package)
    {
#pragma warning disable CA1422
        return packages.GetApplicationInfo(package, 0);
#pragma warning restore CA1422
    }

    /// <summary>
    /// Releases the wake lock and the Wi-Fi lock, when held
    /// </summary>
    private void ReleaseLocks()
    {
        if (!this._wakeLock.IsHeld)
            return;
        this._wakeLock.Release();
        this._wifiLock.Release();
        this._logger.LogInformation("partial wake lock and Wi-Fi lock released");
    }

    /// <summary>
    /// Sends the items read for the car once they come, as many as fit <see cref="CarTransaction.BUDGET"/>, from the
    /// thread the reading ends on; a failure sends none, which the car shows as an error, and goes to the log with its
    /// exception
    /// </summary>
    /// <param name="parentId">The id of the item read, for the log</param>
    /// <param name="result">Takes the items</param>
    /// <param name="reading">The reading of the items</param>
    /// <returns>A task that completes once the items are sent</returns>
    private async Task SendAsync(string parentId, Result result, Task<List<CarItem>> reading)
    {
        List<CarItem>? items = null;

        try
        {
            List<CarItem> read = await reading;
            List<int> sizes = new List<int>(read.Count);
            Parcel parcel = Parcel.Obtain();
            int fit;

            // Each item as the list of the transaction writes it, with the name of its class
            try
            {
                foreach (CarItem item in read)
                {
                    int start = parcel.DataSize();
                    parcel.WriteValue(item);
                    sizes.Add(parcel.DataSize() - start);
                }
            }
            finally
            {
                parcel.Recycle();
            }
            fit = CarTransaction.Fit(sizes, CarTransaction.BUDGET);
            if (fit < read.Count)
            {
                this._logger.LogWarning("{Count} items for the car in {Parent} past {Budget} bytes: the first {Fit} sent", read.Count, parentId,
                    CarTransaction.BUDGET, fit);
                read.RemoveRange(fit, read.Count - fit);
            }
            this._logger.LogInformation("{Count} items for the car in {Parent}, {Bytes} bytes", read.Count, parentId, sizes.Take(fit).Sum());
            items = read;
        }
        catch (Exception error)
        {
            if (this._closing.IsCancellationRequested)
                throw;
            this._logger.LogError(error, "items for the car in {Parent} not read", parentId);
        }
        finally
        {
            // The car waits for an answer in any case: a failure answers none
            result.SendResult(items is null ? null : new Android.Runtime.JavaList<CarItem>(items));
        }
    }

    /// <summary>
    /// Runs a command of the car on the player of the music server that is the phone: a player that does not run is
    /// turned on first, also when the user stopped it, and the command waits for the music server to list it for at most
    /// <see cref="CarSession.WINDOW_SECONDS"/>; a player that cannot start, without an output that plays, does not wait. A
    /// failure goes to the log, and the problem of a player that did not start, was not listed in time or did not take
    /// the command stays on the car as <see cref="_carFailed"/>. Main thread
    /// </summary>
    /// <param name="command">The command, on the player of the music server</param>
    /// <returns>A task that completes once the command ran</returns>
    private async Task RunFromCarAsync(Func<string, Task> command)
    {
        TaskCompletionSource ready;
        Action listed;
        bool waiting = !this._server.Ready;

        this._carFailed = false;
        try
        {
            // The session shows the player on its way from before it starts, also when it was already starting
            if (waiting)
            {
                this._carCommands++;
                this.Update();
            }
            if (!this._luxDroidPlayer.Running && this._host.State.Action == PlayerAction.Start)
                await this._host.StartAsync();
            if (!this._server.Ready)
            {
                if (!this._luxDroidPlayer.Running && this._host.State.State != PlayerState.Starting)
                {
                    this._logger.LogWarning("command of the car not run: the player does not start, {State}", this._host.State.State);
                    this._carFailed = true;
                    return;
                }
                ready = new TaskCompletionSource();
                listed = () =>
                {
                    if (this._server.Ready)
                        ready.TrySetResult();
                };
                this._server.LinkChanged += listed;
                try
                {
                    await ready.Task.WaitAsync(TimeSpan.FromSeconds(CarSession.WINDOW_SECONDS), this._closing.Token);
                }
                finally
                {
                    this._server.LinkChanged -= listed;
                }
            }
            await command(this._server.MusicServerPlayerId!);
        }
        catch (Exception error)
        {
            if (this._closing.IsCancellationRequested)
                throw;
            this._logger.LogError(error, "command of the car not run");
            this._carFailed = true;
        }
        finally
        {
            if (waiting)
                this._carCommands--;
            this.Update();
        }
    }

    /// <summary>
    /// The connection of the phone to a car changed. With Android Auto projecting the phone the player that runs moves
    /// to the output of the car, the session shows the player also while it is off and the car sees the queue; once the
    /// projection ends the player goes back to the saved output, whatever client stays bound, and the session shows the
    /// player only while it runs. Main thread
    /// </summary>
    /// <param name="type">The type of the connection, as <see cref="CarConnection"/> names it</param>
    private void OnCarConnection(int type)
    {
        bool projected = type == CarConnection.ConnectionTypeProjection;

        if (projected == this._car)
            return;
        this._car = projected;
        this._carFailed = false;
        this._host.CarConnected(projected);
        if (projected)
        {
            this._session.Active = true;
            this.Update();
            // The car may have read the tabs before the projection was told, when the changes of the link do not reach it
            this.ReloadTabs();
            if (this._feed?.Snapshot is not null)
                this.FollowQueue(this._feed.Snapshot);
            return;
        }
        this._queueVersion = null;
        this._queueIds = new Dictionary<long, string>();
        this._session.SetQueue(null);
        this._session.Active = this._attached is not null;
        if (this._attached is not null)
            this.Update();
    }

    /// <summary>
    /// The link to LuxDSP changed: the session shows it, while it shows a player or the car, and the car reads again
    /// the tabs, whose lists depend on the control of the music server and on the player of the phone. A link lost has
    /// the session shown again once <see cref="CarSession.WINDOW_SECONDS"/> are over
    /// </summary>
    private void OnLinkChanged()
    {
        long now = SystemClock.ElapsedRealtime();

        if (this._server.Link != ServerLink.Reconnecting)
        {
            this._lostAt = null;
        }
        else if (this._lostAt is null)
        {
            this._lostAt = now;
            this._main.PostDelayed(() =>
            {
                if (!this._closing.IsCancellationRequested && this._lostAt == now)
                    this.Update();
            }, CarSession.WINDOW_SECONDS * 1000L);
        }
        if (this._attached is not null || this._car)
            this.Update();
        if (this._car)
            this.ReloadTabs();
    }

    /// <summary>
    /// Has the car read again the tabs, whose lists depend on the control of the music server and on the player of the
    /// phone
    /// </summary>
    private void ReloadTabs()
    {
        this.NotifyChildrenChanged(new CarMediaId(CarNode.Root).ToString());
        foreach (CarNode tab in CarTree.Tabs(this._server.Info))
            this.NotifyChildrenChanged(new CarMediaId(tab).ToString());
    }

    /// <summary>
    /// The state of the player of the phone changed, as its output: the car sees the problem it shows as it is now
    /// </summary>
    private void OnPlayerStateChanged()
    {
        if (this._car)
            this.Update();
    }

    /// <summary>
    /// What the session shows Android Auto while it is connected: LuxDSP asking for the sign-in, then, as
    /// <see cref="CarSession"/> decides, the player on its way, the player off, or the problem that keeps a player from
    /// being followed or kept the last command of the car from playing, also LuxDSP not reachable in place of a player
    /// followed whose link to LuxDSP is lost, as <see cref="CarSession.Seen"/> decides. A problem is in the words of the
    /// Home of the app, with the opening of the app when it is solved there.
    /// </summary>
    /// <returns>What the session shows the car; null without the car</returns>
    private CarStatus? Car()
    {
        PhoneProblem problem;
        bool starting;
        TimeSpan? lost = this._lostAt is null ? null : TimeSpan.FromMilliseconds(SystemClock.ElapsedRealtime() - this._lostAt.Value);

        if (!this._car)
            return null;
        if (this._server.Link == ServerLink.LoginNeeded)
            return new CarStatus(this._texts["signIn.title"], true, false);
        problem = CarSession.Seen(this._status.Problem, lost, this._carFailed);
        if (CarSession.Passes(problem))
            this._carFailed = false;
        starting = this._carCommands > 0 || (this._attached is not null && SystemClock.ElapsedRealtime() - this._attachedAt < CarSession.WINDOW_SECONDS * 1000L);
        return CarSession.Of(problem, starting, this._attached is not null, this._carFailed) switch
        {
            CarState.Stopped => new CarStatus(null, false, false),
            CarState.Connecting => new CarStatus(null, false, true),
            _ => new CarStatus(problem == PhoneProblem.Unreachable ? this._texts["server.unreachable"] : this._status.Cause, CarSession.OpensApp(problem), false),
        };
    }

    /// <summary>
    /// Shows the car the queue of the player, when its version changed: the items from the start, or from the current
    /// one when it is past <see cref="CAR_QUEUE_SIZE"/>, up to that many
    /// </summary>
    /// <param name="snapshot">The player followed</param>
    private void FollowQueue(PlayerSnapshot snapshot)
    {
        string version = snapshot.Queue.Version;
        string? playerId = this._server.MusicServerPlayerId;
        int current = snapshot.Queue.CurrentIndex ?? 0;
        int offset = current < CAR_QUEUE_SIZE ? 0 : current;
        CancellationToken token = this._closing.Token;

        if (!this._car || playerId is null || version == this._queueVersion)
            return;
        this._queueVersion = version;
        _ = Task.Run(async () =>
        {
            try
            {
                QueuePage page = await this._client.QueueAsync(playerId, offset, CAR_QUEUE_SIZE, ApiJsonContext.Tolerant.QueuePage, token);
                List<MediaSession.QueueItem> queue = new List<MediaSession.QueueItem>(page.Items.Count);
                Dictionary<long, string> ids = new Dictionary<long, string>(page.Items.Count);

                for (int index = 0; index < page.Items.Count; index++)
                {
                    QueueItem entry = page.Items[index];
                    long at = page.Offset + index;
                    MediaDescription.Builder description = new MediaDescription.Builder().SetMediaId(entry.Id)!.SetTitle(entry.Line1)!.SetSubtitle(entry.Line2)!;

                    if (entry.ImageKey is not null)
                        description.SetIconUri(CarArt.Address(entry.ImageKey, this._library.ArtPixels));
                    queue.Add(new MediaSession.QueueItem(description.Build()!, at));
                    ids[at] = entry.Id;
                }
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (token.IsCancellationRequested || this._queueVersion != version)
                        return;
                    this._queueIds = ids;
                    this._session.SetQueue(queue);
                });
            }
            catch (Exception error)
            {
                if (token.IsCancellationRequested)
                    return;
                if (SessionClient.IsUnanswered(error))
                    this._logger.LogWarning("queue for the car not read: {Error}", error.Message);
                else
                    this._logger.LogError(error, "queue for the car not read");
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (token.IsCancellationRequested || this._queueVersion != version)
                        return;
                    this._queueVersion = null;
                    this._queueIds = new Dictionary<long, string>();
                    this._session.SetQueue(null);
                });
            }
        }, token);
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
        // The queue belongs to the player followed until now
        this._queueVersion = null;
        this._queueIds = new Dictionary<long, string>();
        this._session.SetQueue(null);
        this._focus.Abandon();
        this._usbStreaming = false;
        this._attached = target;
        this._sessionState.Reset();
        activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity;
        if (activity is not null)
            HandKeys(activity);
        if (target is null)
        {
            this._session.Active = this._car;
            if (this._car)
                this.Update();
            return;
        }
        this._volume = new VolumeKeys(this, this._session, target.Volume, target.AndroidDevice, this._logger);
        target.Volume.Followed += this.OnVolumeFollowed;
        target.Volume.MusicAsked += this.OnMusicAsked;
        this._session.Active = true;
        this._focus.Request();
        this._logger.LogInformation("media session of {Name}", target.Name);
        this._attachedAt = SystemClock.ElapsedRealtime();
        // Once the player is no longer on its way, the car sees what still keeps it from being followed
        this._main.PostDelayed(() =>
        {
            if (!this._closing.IsCancellationRequested && this._car)
                this.Update();
        }, CarSession.WINDOW_SECONDS * 1000L);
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
        PlayerSnapshot? snapshot = this._feed?.Snapshot;

        if (snapshot?.Player.State == PlayState.Playing && !this._focus.Held)
            this._focus.Request();
        if (snapshot is not null)
            this.FollowQueue(snapshot);
        this.Update();
    }

    /// <summary>
    /// Publishes the player, and its state in the control of LuxDSP, to the session and the notification, when they
    /// changed since the last time: the silent track and the volume fix follow a new state the session shows
    /// </summary>
    private void Update()
    {
        bool wasPlaying = this._sessionState.Playing;

        if (!this._sessionState.Publish(this._attached, this._feed, this.Car()))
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
            _ = this.SendAsync(this._feed, command);
    }

    /// <summary>
    /// Sends <paramref name="command"/> to the player of the phone through <paramref name="feed"/>. With the car, a
    /// command that LuxDSP did not take keeps its problem on the car as <see cref="_carFailed"/>, as a command that did
    /// not start the player. Main thread
    /// </summary>
    /// <param name="feed">The player of the phone in the control of LuxDSP</param>
    /// <param name="command">The command</param>
    /// <returns>A task that completes once the command was sent or failed</returns>
    private async Task SendAsync(NowPlayingFeed feed, PlayerCommand command)
    {
        bool car = this._car;

        if (car)
            this._carFailed = false;
        if (await feed.SendAsync(command) || !car || this._closing.IsCancellationRequested)
            return;
        this._carFailed = true;
        this.Update();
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
    /// The commands of the notification, the headset, Bluetooth and Android Auto, sent to LuxDSP when the player takes
    /// them now: play also takes back a USB DAC the player gave to Android, and the audio focus. Play without a player
    /// followed, an item and a search of the car turn the player on first; stop pauses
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
            {
                if (this._owner._car)
                    _ = this._owner.RunFromCarAsync(playerId => this._owner._client.CommandAsync(playerId, new PlayerCommand.Play(), this._owner._closing.Token));
                return;
            }
            if (!this._owner._focus.Held)
                this._owner._focus.Request();
            this._owner.Send(TransportCommand.Play, new PlayerCommand.Play());
        }

        /// <summary>
        /// Plays an item of the car: an album or a playlist whole or from a track, any other item whole
        /// </summary>
        /// <param name="mediaId">The id of the item</param>
        /// <param name="extras">Unused by the app</param>
        public override void OnPlayFromMediaId(string? mediaId, Bundle? extras)
        {
            CarMediaId? id = CarMediaId.Parse(mediaId);
            ItemPlay play;

            if (id?.Ref is null || id.Node == CarNode.Letter)
            {
                this._owner._logger.LogWarning("the car plays {MediaId}: not an item that plays", mediaId);
                return;
            }
            this._owner._logger.LogInformation("the car plays {MediaId}", mediaId);
            play = new ItemPlay(id.Ref, ItemAction.PlayNow, id.Node == CarNode.Album || id.Node == CarNode.Playlist ? id.Index : null);
            _ = this._owner.RunFromCarAsync(playerId => this._owner._client.PlayAsync(playerId, play, this._owner._closing.Token));
        }

        /// <summary>
        /// Plays what the user asked for, by voice or from the search of the car: the first match of the group the car
        /// understood; an empty search goes on with the queue
        /// </summary>
        /// <param name="query">The words of the user; empty for any music</param>
        /// <param name="extras">What the car understood of them</param>
        public override void OnPlayFromSearch(string? query, Bundle? extras)
        {
            if (string.IsNullOrEmpty(query))
            {
                _ = this._owner.RunFromCarAsync(playerId => this._owner._client.CommandAsync(playerId, new PlayerCommand.Play(), this._owner._closing.Token));
                return;
            }
            _ = this._owner.RunFromCarAsync(async playerId =>
            {
                string? found = await this._owner._library.FindAsync(playerId, query, extras, this._owner._closing.Token);

                if (found is null)
                {
                    this._owner._logger.LogInformation("nothing found for the search of the car");
                    return;
                }
                await this._owner._client.PlayAsync(playerId, new ItemPlay(found, ItemAction.PlayNow), this._owner._closing.Token);
            });
        }

        /// <inheritdoc />
        public override void OnPause()
        {
            this._owner.Send(TransportCommand.Pause, new PlayerCommand.Pause());
        }

        /// <summary>
        /// Stop of the car pauses, as the music server keeps the queue
        /// </summary>
        public override void OnStop()
        {
            this._owner.Send(TransportCommand.Pause, new PlayerCommand.Pause());
        }

        /// <summary>
        /// Moves within the current track
        /// </summary>
        /// <param name="pos">The position in milliseconds</param>
        public override void OnSeekTo(long pos)
        {
            this._owner.Send(TransportCommand.Seek, new PlayerCommand.Seek(pos / 1000.0));
        }

        /// <summary>
        /// Plays the queue from an item the car shows
        /// </summary>
        /// <param name="id">The index of the item in the queue</param>
        public override void OnSkipToQueueItem(long id)
        {
            if (this._owner._feed is not null && this._owner._queueIds.TryGetValue(id, out string? itemId))
                _ = this._owner.SendAsync(this._owner._feed, new PlayerCommand.PlayFromQueue(itemId));
        }

        /// <summary>
        /// Shuffle, repeat and favorite of the car, on the player followed
        /// </summary>
        /// <param name="action">The custom action</param>
        /// <param name="extras">Unused by the app</param>
        public override void OnCustomAction(string action, Bundle? extras)
        {
            NowPlayingFeed? feed = this._owner._feed;
            PlayerSnapshot? snapshot = feed?.Snapshot;

            if (snapshot is null)
                return;
            switch (action)
            {
                case SessionPublisher.ACTION_SHUFFLE_OFF or SessionPublisher.ACTION_SHUFFLE_ON:
                    _ = this._owner.SendAsync(feed!, new PlayerCommand.SetShuffle(!snapshot.Player.Shuffle));
                    break;
                case SessionPublisher.ACTION_REPEAT_OFF or SessionPublisher.ACTION_REPEAT_ALL or SessionPublisher.ACTION_REPEAT_ONE:
                    _ = this._owner.SendAsync(feed!, new PlayerCommand.SetRepeat(snapshot.Player.Repeat.Next()));
                    break;
                case SessionPublisher.ACTION_FAVORITE:
                    _ = this._owner.SendAsync(feed!, snapshot.NowPlaying?.Favorite == true ? new PlayerCommand.RemoveFavorite() : new PlayerCommand.AddFavorite());
                    break;
            }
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

    /// <summary>
    /// Asks for a reconnection when the default network becomes another one: the connection to LuxDSP went with the
    /// network that was lost. The network known at the registration, and the same network back after a loss, ask for
    /// none. With a VPN the default network is the tunnel, which stays across Wi-Fi and mobile data.
    /// </summary>
    private sealed class NetworkWatch : ConnectivityManager.NetworkCallback
    {
        /// <summary>
        /// Asks the player to reconnect
        /// </summary>
        private readonly Action _reconnect;

        /// <summary>
        /// The handle of the last default network, null before the first
        /// </summary>
        private long? _network;

        /// <summary>
        /// Creates the callback
        /// </summary>
        /// <param name="reconnect">Asks the player to reconnect</param>
        public NetworkWatch(Action reconnect)
        {
            this._reconnect = reconnect;
        }

        /// <summary>
        /// Takes the new default network, asking for a reconnection when it is another one
        /// </summary>
        /// <param name="network">The default network</param>
        public override void OnAvailable(Network network)
        {
            long handle = network.NetworkHandle;
            long? previous = this._network;

            // The callbacks of a registration come one at a time
            this._network = handle;
            if (previous is not null && previous != handle)
                this._reconnect();
        }
    }

    /// <summary>
    /// Passes on the type of the connection of the phone to a car, each time it changes
    /// </summary>
    private sealed class ProjectionWatch : Java.Lang.Object, AndroidX.Lifecycle.IObserver
    {
        /// <summary>
        /// Takes the type of the connection
        /// </summary>
        private readonly Action<int> _changed;

        /// <summary>
        /// Creates the observer
        /// </summary>
        /// <param name="changed">Takes the type of the connection</param>
        public ProjectionWatch(Action<int> changed)
        {
            this._changed = changed;
        }

        /// <summary>
        /// Passes on the type of the connection
        /// </summary>
        /// <param name="value">The type, as a <see cref="Java.Lang.Integer"/></param>
        public void OnChanged(Java.Lang.Object? value)
        {
            if (value is Java.Lang.Integer type)
                this._changed(type.IntValue());
        }
    }

    #endregion
}
