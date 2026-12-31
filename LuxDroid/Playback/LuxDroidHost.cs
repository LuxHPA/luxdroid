// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Android.Content.PM;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Platform;
using LuxDroid.Settings;
using LuxHPA.Output;
using LuxHPA.Player.Configuration;
using Activity = Android.App.Activity;
using LogLevel = LuxHPA.Output.LogLevel;

namespace LuxDroid.Playback;

/// <summary>
/// What the player tells the user, as the pages word it
/// </summary>
public enum PlayerMessageKind
{
    /// <summary>
    /// The player did not start
    /// </summary>
    StartFailed,

    /// <summary>
    /// The run of the player failed, or a change of its settings did
    /// </summary>
    Ended,

    /// <summary>
    /// The output library refused a command; the text says why
    /// </summary>
    Refused,
}

/// <summary>
/// A message of the player for the user
/// </summary>
/// <param name="Kind">What happened</param>
/// <param name="Text">Why</param>
public sealed record PlayerMessage(PlayerMessageKind Kind, string Text);

/// <summary>
/// An output and its driver as the player takes them among the outputs of the phone; a value, which the host reads at
/// each reading of the state without allocating
/// </summary>
/// <param name="Output">The output; null when it is not among the outputs</param>
/// <param name="Driver">The driver of the output; null when it is not among its drivers</param>
public readonly record struct ListedOutput(AndroidOutputInfo? Output, AndroidDriverInfo? Driver);

/// <summary>
/// The player of the app as the pages see it: its state, start and stop, the access to the DAC, the outputs of the
/// phone, the play test and the exit of the app. The player runs with the saved settings: it starts as soon as they
/// choose an output that plays, once its DAC is there, and starts again with every change of the settings it runs
/// with; the user stops it with <see cref="StopAsync"/> until <see cref="StartAsync"/> or a new run of the app. The
/// starts and the stops run in order off the main thread, since a stop waits for the threads of the player. One of the
/// player and the play test plays at a time. The members run on the main thread.
/// </summary>
public sealed class LuxDroidHost
{
    #region Constants

    /// <summary>
    /// The request of the permissions the activity asks for
    /// </summary>
    public const int PERMISSIONS_REQUEST = 1;

    /// <summary>
    /// How often the state of a player is read while the activity is in front, in milliseconds: the player tells
    /// neither its end nor its connection nor the playback of LMS
    /// </summary>
    private const int REFRESH_MS = 250;

    /// <summary>
    /// How often the permission of the local network is read while the player waits for it, in milliseconds: Android
    /// tells no app when it grants a permission
    /// </summary>
    private const int LOCAL_NETWORK_WATCH_MS = 2000;

    /// <summary>
    /// The permission of the local network, from Android 17
    /// </summary>
    internal const string LOCAL_NETWORK = "android.permission.ACCESS_LOCAL_NETWORK";

    /// <summary>
    /// The permission of the notifications, from Android 13
    /// </summary>
    private const string POST_NOTIFICATIONS = "android.permission.POST_NOTIFICATIONS";

    /// <summary>
    /// The permission of the recording of audio, with which Android offers to open the app for a DAC with an input
    /// </summary>
    private const string RECORD_AUDIO = "android.permission.RECORD_AUDIO";

    #endregion

    #region Class fields

    /// <summary>
    /// The context of the application
    /// </summary>
    private readonly Context _context = Android.App.Application.Context;

    /// <summary>
    /// The settings of the app
    /// </summary>
    private readonly AppSettingsStore _store;

    /// <summary>
    /// The player
    /// </summary>
    private readonly LuxDroidPlayer _player;

    /// <summary>
    /// The play test
    /// </summary>
    private readonly PlayTest _test;

    /// <summary>
    /// Where the host logs
    /// </summary>
    private readonly ILogger<LuxDroidHost> _logger;

    /// <summary>
    /// Runs the starts and the stops of the player
    /// </summary>
    private readonly PlayerRunner _runner;

    /// <summary>
    /// Reads the state of the player for the pages
    /// </summary>
    private readonly PlayerStateReader _states;

    /// <summary>
    /// Whether the player asked for the access to its DAC, which it does once
    /// </summary>
    private bool _accessAsked;

    /// <summary>
    /// The options of the USB driver the output library was last given
    /// </summary>
    private UsbOptions _usb;

    /// <summary>
    /// The options of the built-in DAC the output library was last given
    /// </summary>
    private BuiltInDacOptions _builtInDac;

    /// <summary>
    /// The Behavior setting that starts the app for a DAC just plugged in, as last saved
    /// </summary>
    private bool _startOnAttach;

    /// <summary>
    /// Reads the state while the activity is in front and a player runs, or ended and was not stopped yet
    /// </summary>
    private IDispatcherTimer? _refresh;

    /// <summary>
    /// The activity is in front, between its resume and its pause
    /// </summary>
    private bool _inFront;

    /// <summary>
    /// The local network was needed while the activity was not in front, or its question ended without an answer: it is
    /// asked for at the next resume
    /// </summary>
    private bool _localNetworkDeferred;

    /// <summary>
    /// The local network was asked for and the user has not answered yet
    /// </summary>
    private bool _localNetworkAsked;

    /// <summary>
    /// The user refused the local network in this run of the app: it is asked again only when the user turns the
    /// player on or asks for it from the message that says it is needed
    /// </summary>
    private bool _localNetworkRefused;

    /// <summary>
    /// Android explained the local network before its question last asked: a refusal that then leaves no explanation is
    /// the one after which Android no longer asks
    /// </summary>
    private bool _localNetworkExplained;

    /// <summary>
    /// The activity left the front while the local network was asked for, as Android showed its question
    /// </summary>
    private bool _localNetworkShown;

    /// <summary>
    /// Reads every <see cref="LOCAL_NETWORK_WATCH_MS"/> whether the local network was granted, as in the settings of
    /// Android, while the player waits for it
    /// </summary>
    private IDispatcherTimer? _localNetworkWatch;

    /// <summary>
    /// The activity of the app, while it lives: the player starts on its own only meanwhile
    /// </summary>
    private Activity? _activity;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the host on the Android drivers of the output library, started with <see cref="OutputCallbacks.Start"/>,
    /// which take the options of the USB driver and of the built-in DAC before the player reads a DAC or starts
    /// </summary>
    /// <param name="callbacks">The callbacks of the output library</param>
    /// <param name="store">The settings of the app</param>
    /// <param name="player">The player</param>
    /// <param name="test">The play test</param>
    /// <param name="texts">The texts of the app</param>
    /// <param name="logger">Where the host logs</param>
    public LuxDroidHost(
        OutputCallbacks callbacks, AppSettingsStore store, LuxDroidPlayer player, PlayTest test, IStringLocalizer<AppTexts> texts,
        ILogger<LuxDroidHost> logger)
    {
        this._store = store;
        this._player = player;
        this._test = test;
        this._logger = logger;
        logger.LogInformation("app started, core {Version}", AndroidLibrary.Version());
        this._usb = store.UsbOptions;
        this._builtInDac = store.BuiltInDac.Options;
        this._startOnAttach = store.Behavior.StartOnAttach;
        this.OutputList = new PhoneOutputList(store, logger);
        this._runner = new PlayerRunner(this._context, player, test, texts, logger);
        this._states = new PlayerStateReader(store, this.OutputList, this._runner, player);
        this._runner.Changed += this.Publish;
        // The output may be back before the stop that its loss queued is over
        this._runner.Changed += this.FollowLostOutput;
        this._runner.Failed += message => this.Message?.Invoke(message);
        this._runner.LocalNetworkNeeded += this.AskLocalNetwork;
        AndroidLibrary.Configure(new AndroidConfiguration(Usb: this._usb, BuiltInDac: this._builtInDac));
        callbacks.OutputsChanged += this.ShowOutputs;
        store.Changed += this.Saved;
        test.PlaybackStarted += () => MainThread.BeginInvokeOnMainThread(() => PlaybackService.TestStarted(this._context));
        test.PlaybackEnded += () => MainThread.BeginInvokeOnMainThread(PlaybackService.TestEnded);
        this.State = this._states.Read();
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised when <see cref="State"/> changed
    /// </summary>
    public event Action? StateChanged;

    /// <summary>
    /// Raised when the outputs of the phone were listed again, as the output library tells their change or a USB device
    /// comes, goes or is granted: <see cref="OutputList"/> has them
    /// </summary>
    public event Action? OutputsChanged;

    /// <summary>
    /// Raised when a start or a stop of the player failed, or the output library refused a command
    /// </summary>
    public event Action<PlayerMessage>? Message;

    /// <summary>
    /// Raised on the main thread when the user granted the local network, where LuxDSP is: from then on the pages reach
    /// LuxDSP before the player starts
    /// </summary>
    public event Action? LocalNetworkGranted;

    #endregion

    #region Public methods

    /// <summary>
    /// The activity was created: with <paramref name="stoppedByUser"/> as the activity kept it, the player starts with
    /// the saved settings unless the user stopped it
    /// </summary>
    /// <param name="activity">The activity</param>
    /// <param name="stoppedByUser">Whether the user had stopped the player before the activity was created
    /// again; on a new run, whether the app controls another player in place of the phone</param>
    public void Created(Activity activity, bool stoppedByUser)
    {
        this._activity = activity;
        this.StoppedByUser = stoppedByUser;
        this._accessAsked = false;
        this.OutputList.Clear();
        this.ShowOutputs();
    }

    /// <summary>
    /// The activity shows the pages: it asks for the permissions the player needs that are missing: the notifications
    /// of the player; the recording of audio, which the app never records: with it Android offers to always open the
    /// app for a DAC that also has an input. The local network is asked for by <see cref="AskLocalNetwork"/>, when
    /// LuxDSP is on it.
    /// <see cref="PermissionsAnswered"/> takes the answer.
    /// </summary>
    /// <param name="activity">The activity</param>
    public void RequestPermissions(Activity activity)
    {
        List<string> missing = new List<string>(3);

        if (OperatingSystem.IsAndroidVersionAtLeast(33) && activity.CheckSelfPermission(POST_NOTIFICATIONS) != Permission.Granted)
            missing.Add(POST_NOTIFICATIONS);
        if (this._store.Behavior.StartOnAttach && activity.CheckSelfPermission(RECORD_AUDIO) != Permission.Granted)
            missing.Add(RECORD_AUDIO);
        if (missing.Count > 0)
            activity.RequestPermissions(missing.ToArray(), PERMISSIONS_REQUEST);
    }

    /// <summary>
    /// The activity was destroyed: until the next one, the player starts only when asked, and a question on the local
    /// network it left open is asked again at the next resume
    /// </summary>
    /// <param name="destroyed">The activity</param>
    public void Destroyed(Activity destroyed)
    {
        // A new activity may be created before the previous one is destroyed
        if (this._activity != destroyed)
            return;
        this._activity = null;
        if (this._localNetworkAsked)
        {
            this._localNetworkAsked = false;
            this._localNetworkDeferred = true;
        }
    }

    /// <summary>
    /// Android opened the activity again, as for a USB audio device that was attached: the outputs are listed again
    /// </summary>
    public void NewIntent()
    {
        this.ShowOutputs();
    }

    /// <summary>
    /// LuxDSP is on the local network and the app lacks its permission: it is asked for at once with the activity in
    /// front, otherwise at the next resume; while the user has the question in front, and after a refusal in this run of
    /// the app, nothing more is asked. <see cref="PermissionsAnswered"/> takes the answer, and while the player waits the
    /// permission is read every <see cref="LOCAL_NETWORK_WATCH_MS"/>, for a grant in the settings of Android. Main thread
    /// </summary>
    public void AskLocalNetwork()
    {
        Activity? activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity;

        if (this._localNetworkWatch is null)
        {
            this._localNetworkWatch = Dispatcher.GetForCurrentThread()!.CreateTimer();
            this._localNetworkWatch.Interval = TimeSpan.FromMilliseconds(LOCAL_NETWORK_WATCH_MS);
            this._localNetworkWatch.Tick += (_, _) => this.WatchLocalNetwork();
        }
        if (!this._localNetworkWatch.IsRunning)
            this._localNetworkWatch.Start();
        if (this._localNetworkAsked || this._localNetworkRefused)
            return;
        if (!this._inFront || activity is null)
        {
            this._localNetworkDeferred = true;
            return;
        }
        this.ShowLocalNetworkQuestion(activity);
    }

    /// <summary>
    /// The user asks for the local network from the message that says it is needed: Android asks again while it can,
    /// also after a refusal; once it no longer asks, the page of the app in the settings of Android opens, where the
    /// user grants it. Main thread
    /// </summary>
    public void RequestLocalNetwork()
    {
        Activity? activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity;

        if (activity is null || this._context.CheckSelfPermission(LOCAL_NETWORK) == Permission.Granted)
            return;
        if (this.LocalNetworkFixed)
        {
            this._logger.LogInformation("the user opens the settings of Android for the local network");
            activity.StartActivity(new Intent(Android.Provider.Settings.ActionApplicationDetailsSettings,
                Android.Net.Uri.FromParts("package", this._context.PackageName, null)));
            return;
        }
        this._localNetworkRefused = false;
        this.AskLocalNetwork();
    }

    /// <summary>
    /// A start that waited for the local network runs again once the wait no longer holds: the permission was granted,
    /// or LuxDSP is no longer on the local network, as on the mobile network with a public address. The start runs
    /// also without the activity, unless the user stopped the player. Main thread
    /// </summary>
    public void RecheckLocalNetwork()
    {
        PlayerSetup? setup;

        if (!this._runner.WaitingForLocalNetwork || this._runner.Pending > 0 || this.StoppedByUser)
            return;
        setup = PlayerSetup.Of(this._store, this.OutputList);
        if (setup is null)
            return;
        if (this._context.CheckSelfPermission(LOCAL_NETWORK) == Permission.Granted)
        {
            this._runner.Start(setup);
            return;
        }
        // The name of LuxDSP is resolved off the main thread; a name that does not resolve, as while the network
        // changes, tells nothing, and a resolution that fails otherwise goes to the log, the start waiting as it was
        _ = Task.Run(() =>
        {
            bool resolved = true;
            bool local;

            try
            {
                local = LocalAddress.Is(setup.Server, name =>
                {
                    try
                    {
                        return System.Net.Dns.GetHostAddresses(name);
                    }
                    catch (System.Net.Sockets.SocketException)
                    {
                        resolved = false;
                        throw;
                    }
                });
            }
            catch (Exception error)
            {
                this._logger.LogWarning(error, "LuxDSP not checked against the local network");
                return;
            }
            if (local || !resolved)
                return;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (this._runner.WaitingForLocalNetwork && this._runner.Pending == 0 && !this.StoppedByUser)
                    this._runner.Start(setup);
            });
        });
    }

    /// <summary>
    /// The user answered the permissions the activity asked for: an answer on the local network, either one, ends its
    /// question, and with the permission granted <see cref="LocalNetworkGranted"/> is raised and the player starts
    /// unless the user stopped it. A request Android dropped without an answer, as one made while another was open,
    /// names no permission: a question on the local network then waits for the next resume
    /// </summary>
    /// <param name="permissions">The permissions asked; none for a request dropped</param>
    /// <param name="results">Whether each was granted</param>
    public void PermissionsAnswered(string[] permissions, Permission[] results)
    {
        int index = Array.IndexOf(permissions, LOCAL_NETWORK);

        if (permissions.Length == 0 && this._localNetworkAsked)
        {
            this._localNetworkAsked = false;
            this._localNetworkDeferred = true;
            return;
        }
        if (index < 0)
            return;
        this._localNetworkAsked = false;
        this._localNetworkDeferred = false;
        if (results[index] != Permission.Granted)
        {
            // Android no longer shows its question once a refusal takes away its explanation, as the second one does, or
            // once it answers without showing it; a question closed without an answer does neither. Only the settings
            // of Android then grant it
            this._localNetworkRefused = true;
            this.LocalNetworkFixed = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.ShouldShowRequestPermissionRationale(LOCAL_NETWORK) != true
                && (this._localNetworkExplained || !this._localNetworkShown);
            this._logger.LogInformation(this.LocalNetworkFixed
                ? "the local network was refused, and Android no longer asks for it"
                : "the local network was refused");
            return;
        }
        this._localNetworkRefused = false;
        this.LocalNetworkFixed = false;
        this._localNetworkWatch?.Stop();
        this.LocalNetworkGranted?.Invoke();
        // The start that waited for the permission may be queued already
        if (this._activity is not null)
            this.StartStopped();
    }

    /// <summary>
    /// The app is visible: the player is on, and keeps running in the background from now on. Android grants a DAC to
    /// the app the user chose for it only when it starts that app for the attach, which it skips for a DAC attached at
    /// boot: the player then asks once for its DAC, or in the automatic mode for a DAC that is connected, and starts
    /// once granted.
    /// </summary>
    public void Resumed()
    {
        if (this._store.Source.Chosen)
        {
            OutputSettings saved = this._store.Output;
            AndroidOutputInfo? waiting = null;
            Activity? activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity;

            if (!this.StoppedByUser)
                PlaybackService.PlayerOn(this._context);
            // The local network needed with the app in the background is asked for now, unless the question is still
            // open; granted meanwhile in the settings of Android, or no longer needed, the start that waited for it runs
            // again
            if (this._localNetworkDeferred && !this._localNetworkAsked && !this._localNetworkRefused && activity is not null)
            {
                this._localNetworkDeferred = false;
                if (this._context.CheckSelfPermission(LOCAL_NETWORK) != Permission.Granted)
                    this.ShowLocalNetworkQuestion(activity);
            }
            this.RecheckLocalNetwork();
            this._player.ReacquireDac(DacRelease.Home, DacRelease.OtherApp);
            foreach (AndroidOutputInfo output in this.OutputList.Outputs())
            {
                foreach (AndroidDriverInfo driver in output.Drivers)
                {
                    if (driver.NeedsPermission && (saved.OutputId is null || (output.Id == saved.OutputId && driver.Id == saved.DriverId)))
                        waiting ??= output;
                }
            }
            if (!this._accessAsked && waiting is not null)
            {
                this._accessAsked = true;
                this.RequestDacAccess(waiting.Id);
            }
        }
        this._inFront = true;
        this.Refresh();
        // A start that failed is tried again; one that waits for the local network has its own way back
        if (this._runner.Queued is not null && !this._runner.WaitingForLocalNetwork)
            this.StartStopped();
    }

    /// <summary>
    /// The activity left the front: the state is read again once it is back
    /// </summary>
    public void Paused()
    {
        if (this._localNetworkAsked)
            this._localNetworkShown = true;
        this._inFront = false;
        this._refresh?.Stop();
    }

    /// <summary>
    /// The user leaves the app, as with Home: with the Behavior setting the player gives its USB DAC to Android
    /// meanwhile
    /// </summary>
    public void UserLeaving()
    {
        if (this._store.Behavior.ReleaseOnHome)
            PlaybackService.ReleaseDac();
    }

    /// <summary>
    /// Starts the player with the saved settings, when they choose an output that plays
    /// </summary>
    /// <returns>A task that completes once the start was tried</returns>
    public Task StartAsync()
    {
        PlayerSetup? setup;

        this._logger.LogInformation("the user turns the player on");
        this.StoppedByUser = false;
        // Turning the player on asks again for the local network the user refused
        this._localNetworkRefused = false;
        if (this._store.Source.Chosen)
            PlaybackService.PlayerOn(this._context);
        setup = PlayerSetup.Of(this._store, this.OutputList);
        return setup is not null ? this._runner.Start(setup) : Task.CompletedTask;
    }

    /// <summary>
    /// LuxDSP took the sign-in of the user: a player that ended on the refusal of its session starts again on the new
    /// one, unless the user stopped it
    /// </summary>
    public void SignedIn()
    {
        this.StartStopped();
    }

    /// <summary>
    /// Android Auto connected or went: the player that runs moves to the output of the car, or back to the saved one,
    /// which stays saved; a player that does not run stays off
    /// </summary>
    /// <param name="connected">Whether Android Auto is connected</param>
    public void CarConnected(bool connected)
    {
        if (connected == this.OutputList.Car)
            return;
        this._logger.LogInformation(connected ? "Android Auto connected: the player plays on the car" : "Android Auto went: the player plays on the saved output");
        this.OutputList.FollowCar(connected);
        this.ShowOutputs();
    }

    /// <summary>
    /// Stops the player, then the playback service unless a test file plays; the player starts again only with
    /// <see cref="StartAsync"/> or a new run of the app that does not control another player in place of the phone
    /// </summary>
    /// <returns>A task that completes once the player stopped</returns>
    public async Task StopAsync()
    {
        this._logger.LogInformation("the user turns the player off");
        this.StoppedByUser = true;
        await this._runner.Stop();
        // The user may have turned the player on again meanwhile
        if (this.StoppedByUser)
            PlaybackService.PlayerOff();
    }

    /// <summary>
    /// Asks the user for access to the DAC of the saved output
    /// </summary>
    public void RequestDacAccess()
    {
        string? outputId = this._store.Output.OutputId;

        if (outputId is not null)
            this.RequestDacAccess(outputId);
    }

    /// <summary>
    /// Asks the user for access to the DAC of <paramref name="outputId"/>, when it is among the outputs of the phone; a
    /// refusal of the output library comes as a <see cref="Message"/>
    /// </summary>
    /// <param name="outputId">The identity of the output</param>
    public void RequestDacAccess(string outputId)
    {
        if (this.OutputList.OutputOf(outputId) is null)
            return;
        try
        {
            AndroidLibrary.RequestPermission(outputId);
        }
        catch (OutputException error)
        {
            this._logger.LogWarning("access to the DAC of {Output} not asked: {Error}", outputId, error.Message);
            this.Message?.Invoke(new PlayerMessage(PlayerMessageKind.Refused, error.Message));
        }
    }

    /// <summary>
    /// Plays <paramref name="file"/> on the output and the driver of the settings, replacing the test that plays; with
    /// <paramref name="repeat"/> until <see cref="StopTest"/>. On a driver of Android the music volume goes to its
    /// minimum first, or the test fails.
    /// </summary>
    /// <param name="file">The test file</param>
    /// <param name="repeat">Whether the file plays in a loop</param>
    /// <exception cref="InvalidOperationException">The player runs, or no output plays</exception>
    public void StartTest(TestFile file, bool repeat)
    {
        OutputChoice? chosen = this.OutputList.ChosenOutput();

        if (chosen is null)
            throw new InvalidOperationException("no output chosen");
        this._runner.StartTest(chosen.Value, file, repeat);
    }

    /// <summary>
    /// Stops the test file that plays
    /// </summary>
    public void StopTest()
    {
        this._test.Stop();
    }

    /// <summary>
    /// Sets the hardware volume of the USB DAC the test file plays on, in dB
    /// </summary>
    /// <param name="db">The volume</param>
    /// <exception cref="InvalidOperationException">No test file plays on a USB DAC</exception>
    public void SetTestVolume(double db)
    {
        this._test.SetHardwareVolume(db);
    }

    /// <summary>
    /// Mutes or unmutes the USB DAC the test file plays on
    /// </summary>
    /// <param name="muted">Whether the DAC is muted</param>
    /// <exception cref="InvalidOperationException">No test file plays on a USB DAC</exception>
    public void SetTestMute(bool muted)
    {
        this._test.SetHardwareMute(muted);
    }

    /// <summary>
    /// Everything stops, as the app is removed from the recent apps or the user exits: any test file and the player,
    /// which is then off
    /// </summary>
    public void ShutDown()
    {
        this._test.Stop();
        this._runner.ShutDown().ContinueWith(
            _ => PlaybackService.PlayerOff(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    /// <summary>
    /// Stops any test file and the player, then the playback service, and closes the app
    /// </summary>
    public void Exit()
    {
        this.ShutDown();
        Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.FinishAndRemoveTask();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Lists the outputs, as the devices or the routing of media change, as <see cref="PhoneOutputs"/> arranges them;
    /// the player follows them while it runs, and while the activity lives the saved output
    /// </summary>
    private void ShowOutputs()
    {
        bool waiting = PlayerSetup.Of(this._store, this.OutputList) is null;
        PhoneOutputs arranged = PhoneOutputs.Arrange(AndroidLibrary.Outputs(), device => VolumeKeys.IsMediaDevice(this._context, device));

        this.OutputList.Show(arranged);
        this.OutputsChanged?.Invoke();
        this.FollowOutputs(arranged.Media);
        this.FollowLostOutput();

        // The activity follows the outputs while it lives; the state follows them also without it, as for a command of
        // the car that starts the player
        if (this._activity is not null)
            this.FollowSavedOutput(waiting);
        this.State = this._states.Read();
        this.StateChanged?.Invoke();
    }

    /// <summary>
    /// The player that runs follows the outputs listed again. A player on a driver of Android follows media where
    /// Android sends it: the music volume goes to its minimum at once, and the player starts again there. The automatic
    /// mode takes the output of <see cref="AutomaticOutput"/> as the devices change, pausing LMS when the player leaves
    /// its output. A player on the USB driver starts again when the driver changed.
    /// </summary>
    /// <param name="media">The output where Android plays media; null while none is listed</param>
    private void FollowOutputs(AndroidOutputInfo? media)
    {
        PlayerSetup? next = PlayerSetup.Of(this._store, this.OutputList);
        PlayerSetup? current = this._runner.Queued;

        // The automatic mode follows the devices as they come and go, and never plays on by itself: LMS pauses before
        // the player leaves its output
        if (this._store.Output.OutputId is null && current is not null
            && (next is null || next.Output.Id != current.Output.Id || next.Driver.Id != current.Driver.Id)
            && this._player.Playback == RemotePlayback.Playing)
        {
            this._logger.LogInformation("the automatic output leaves {Output}: LMS pauses", current.Output.Id);
            this._player.PressPause();
        }
        if (current is not null && current.Driver.AndroidDevice is not null && (next is null || !next.SameAs(current)))
        {
            this._logger.LogInformation("media moved to {Output}: the player follows it", media?.Id ?? "no output");
            VolumeKeys.LowerMusic(this._context, this._logger);
            this._runner.Stop(outputLost: next is null);
            if (next is not null && !this.StoppedByUser)
                this._runner.Start(next);
        }
        // The USB driver tells the DSD formats of a DAC once it has read it, after the player may have started: the
        // player starts again with them, so that LuxDSP sees the formats of the DAC
        else if (current is not null && current.Driver.AndroidDevice is null && next is not null && !next.SameAs(current))
        {
            this._logger.LogInformation("the driver of {Output} changed: the player starts again with it", next.Output.Id);
            this._runner.Stop();
            if (!this.StoppedByUser)
                this._runner.Start(next);
        }
    }

    /// <summary>
    /// The player that stopped as Android played media on no output listed starts again once there is one, also without
    /// the activity, as a player that follows media from an output to another
    /// </summary>
    private void FollowLostOutput()
    {
        if (this._runner.OutputLost)
            this.StartStopped();
    }

    /// <summary>
    /// A saved output that is gone, with its DAC or removed, stays chosen, and the player stops until it is back. A
    /// player that was waiting for its output, or for the permission of its DAC, starts once they are there.
    /// </summary>
    /// <param name="waiting">Whether the player was waiting before the outputs were listed again</param>
    private void FollowSavedOutput(bool waiting)
    {
        string? outputId = this._store.Output.OutputId;

        if (outputId is not null && !this.OutputList.Car && this.OutputList.OutputOf(outputId) is null)
        {
            this._logger.LogInformation("output {Output} is gone: the player waits for it", outputId);
            if (this._player.Running || this._runner.Pending > 0)
                this._runner.Stop();
        }
        if (waiting)
            this.StartStopped();
    }

    /// <summary>
    /// Starts the player with the saved settings when it does not run and no command is under way, unless the user
    /// stopped it or its output is not there
    /// </summary>
    private void StartStopped()
    {
        PlayerSetup? setup = PlayerSetup.Of(this._store, this.OutputList);

        if (setup is not null && !this._player.Running && this._runner.Pending == 0 && !this.StoppedByUser)
            this._runner.Start(setup);
    }

    /// <summary>
    /// The settings were saved: the player runs with them. The options of the USB driver and of the built-in DAC reach
    /// the library with the player stopped, since the player takes the volume control of the DAC as it starts.
    /// </summary>
    private void Saved()
    {
        UsbOptions usb = this._store.UsbOptions;
        BuiltInDacOptions builtInDac = this._store.BuiltInDac.Options;
        bool options = usb != this._usb || builtInDac != this._builtInDac;
        PlayerSetup? setup;
        PlayerSetup? current;
        bool running;

        this._usb = usb;
        this._builtInDac = builtInDac;
        if (this._store.Behavior.StartOnAttach && !this._startOnAttach && this._context.CheckSelfPermission(RECORD_AUDIO) != Permission.Granted)
            Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.RequestPermissions([RECORD_AUDIO], PERMISSIONS_REQUEST);
        this._startOnAttach = this._store.Behavior.StartOnAttach;
        if (this._store.Source.Chosen)
        {
            if (!this.StoppedByUser)
                PlaybackService.PlayerOn(this._context);
            this._player.ReacquireDac(DacRelease.Home, DacRelease.OtherApp);
        }
        else
        {
            PlaybackService.PlayerOff();
        }
        this.OutputList.ChooseOutput(this._store.Output.OutputId, this._store.Output.DriverId);

        setup = PlayerSetup.Of(this._store, this.OutputList);
        running = this._player.Running;
        current = this._player.Setup;
        if (running && !options && setup is not null && current is not null && setup.SameAs(current))
        {
            this.Publish();
            return;
        }
        // A start still queued would take the options of the USB driver as the player runs
        if (running || this._runner.Pending > 0)
            this._runner.Stop();
        if (options)
        {
            this._runner.Run(PlayerMessageKind.Ended, () =>
            {
                AndroidLibrary.Configure(new AndroidConfiguration(Usb: usb, BuiltInDac: builtInDac));
                return null;
            });
        }
        if (!this.StoppedByUser && setup is not null)
            this._runner.Start(setup);
        this.Publish();
    }

    /// <summary>
    /// Asks Android for the local network, which shows its question unless the user refused it for good;
    /// <see cref="PermissionsAnswered"/> takes the answer
    /// </summary>
    /// <param name="activity">The activity in front</param>
    private void ShowLocalNetworkQuestion(Activity activity)
    {
        this._localNetworkExplained = activity.ShouldShowRequestPermissionRationale(LOCAL_NETWORK);
        this._localNetworkShown = false;
        // Set first: Android answers at once a request it drops
        this._localNetworkAsked = true;
        activity.RequestPermissions([LOCAL_NETWORK], PERMISSIONS_REQUEST);
    }

    /// <summary>
    /// Reads the permission of the local network while the player waits for it: once granted, as in the settings of
    /// Android with the app in the background, <see cref="LocalNetworkGranted"/> is raised, which reaches LuxDSP again
    /// and runs again the start that waited
    /// </summary>
    private void WatchLocalNetwork()
    {
        if (this._context.CheckSelfPermission(LOCAL_NETWORK) == Permission.Granted)
        {
            this._localNetworkWatch!.Stop();
            this._localNetworkRefused = false;
            this.LocalNetworkFixed = false;
            this._logger.LogInformation("the local network was granted");
            this.LocalNetworkGranted?.Invoke();
            return;
        }
        if (!this._runner.WaitingForLocalNetwork)
            this._localNetworkWatch!.Stop();
    }

    /// <summary>
    /// Reads the state of the player; a player that ended on its own is stopped, which tells why
    /// </summary>
    private void Refresh()
    {
        if (this._runner.Pending == 0 && this._player.Ended)
            this._runner.Stop();
        this.Publish();
    }

    /// <summary>
    /// Raises <see cref="StateChanged"/> when the state changed, and reads it every <see cref="REFRESH_MS"/> while the
    /// activity is in front and a player runs or ended
    /// </summary>
    private void Publish()
    {
        PlaybackSnapshot next = this._states.Read();

        if (this._inFront && (this._player.Running || this._player.Ended))
        {
            if (this._refresh is null)
            {
                this._refresh = Dispatcher.GetForCurrentThread()!.CreateTimer();
                this._refresh.Interval = TimeSpan.FromMilliseconds(REFRESH_MS);
                this._refresh.Tick += (_, _) => this.Refresh();
            }
            if (!this._refresh.IsRunning)
                this._refresh.Start();
        }
        else
        {
            this._refresh?.Stop();
        }
        if (next == this.State)
            return;
        this.State = next;
        this.StateChanged?.Invoke();
    }

    #endregion

    #region Properties

    /// <summary>
    /// The outputs of the phone, and the output and driver the output library takes as chosen
    /// </summary>
    public PhoneOutputList OutputList { get; }

    /// <summary>
    /// The state of the player
    /// </summary>
    public PlaybackSnapshot State { get; private set; }

    /// <summary>
    /// The user stopped the player: it starts again only with <see cref="StartAsync"/>, or with a new run of the app
    /// that does not control another player in place of the phone
    /// </summary>
    public bool StoppedByUser { get; private set; }

    /// <summary>
    /// Android no longer asks the user for the local network, refused for good: only the settings of Android grant it
    /// </summary>
    public bool LocalNetworkFixed { get; private set; }

    /// <summary>
    /// The raw test files bundled with the app
    /// </summary>
    public IReadOnlyList<TestFile> TestFiles => this._test.Files;

    /// <summary>
    /// The state of the play test
    /// </summary>
    public PlayTestState TestState => this._test.State;

    #endregion
}
