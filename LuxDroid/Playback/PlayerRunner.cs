// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Content;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Platform;
using LuxHPA.Player;
using System.Diagnostics;
using RejectCode = LuxHPA.Protocol.Messages.RejectCode;

namespace LuxDroid.Playback;

/// <summary>
/// Runs the starts and the stops of the player in order, off the main thread, and keeps the player and the play test
/// apart: a start fails while a test file plays, a test fails while the player is held. Called on the main thread.
/// </summary>
internal sealed class PlayerRunner
{
    #region Constants

    /// <summary>
    /// How long a start and a play test wait for the music volume of Android to reach its minimum, in milliseconds:
    /// while Android moves media to another output it still tells the volume of the output before
    /// </summary>
    private const int VOLUME_SETTLE_MS = 2_000;

    /// <summary>
    /// The pause between two tries to lower the music volume of Android, in milliseconds
    /// </summary>
    private const int VOLUME_RETRY_MS = 200;

    #endregion

    #region Class fields

    /// <summary>
    /// The context of the application
    /// </summary>
    private readonly Context _context;

    /// <summary>
    /// The player
    /// </summary>
    private readonly LuxDroidPlayer _player;

    /// <summary>
    /// The play test
    /// </summary>
    private readonly PlayTest _test;

    /// <summary>
    /// Where the failures of the commands are logged
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Keeps the player and the play test apart
    /// </summary>
    private readonly Lock _exclusion = new Lock();

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The player is starting or runs, until it stopped; under <see cref="_exclusion"/>
    /// </summary>
    private bool _playerHeld;

    /// <summary>
    /// The starts and stops of the player, run in order
    /// </summary>
    private Task _commands = Task.CompletedTask;

    #endregion

    #region Constructor

    /// <summary>
    /// Runs the commands of <paramref name="player"/>, apart from <paramref name="test"/>
    /// </summary>
    /// <param name="context">The context of the application</param>
    /// <param name="player">The player</param>
    /// <param name="test">The play test</param>
    /// <param name="texts">The texts of the app, which name the output the player plays on</param>
    /// <param name="logger">Where the failures of the commands are logged</param>
    public PlayerRunner(Context context, LuxDroidPlayer player, PlayTest test, IStringLocalizer<AppTexts> texts, ILogger logger)
    {
        this._context = context;
        this._texts = texts;
        this._player = player;
        this._test = test;
        this._logger = logger;
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised on the main thread when a command is queued and when it is over
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Raised on the main thread when LuxDSP is on the local network now and, from Android 17, the app lacks its
    /// permission: the start waits for it
    /// </summary>
    public event Action? LocalNetworkNeeded;

    /// <summary>
    /// Raised on the main thread when a command that tells its failure failed
    /// </summary>
    public event Action<PlayerMessage>? Failed;

    #endregion

    #region Public methods

    /// <summary>
    /// Queues a start of the player with <paramref name="setup"/>, which fails while a test file plays; on a driver of
    /// Android the music volume goes to its minimum first. A player that already runs with the same setup goes on. From
    /// Android 17, without the permission of the local network, the address of LuxDSP is resolved as the player starts,
    /// since the phone moves between networks: when it is on the local network now the start waits for the permission
    /// </summary>
    /// <param name="setup">What the player runs with</param>
    /// <returns>A task that completes once the start was tried</returns>
    public Task Start(PlayerSetup setup)
    {
        this.Queued = setup;
        this.OutputLost = false;
        return this.Run(PlayerMessageKind.StartFailed, () =>
        {
            bool needed;

            // Two starts may be queued before the first ran, as when the user turns the player on and the settings saved
            // with it start it too
            if (this._player.Running && this._player.Setup?.SameAs(setup) == true)
                return null;
            needed = OperatingSystem.IsAndroidVersionAtLeast(37)
                && this._context.CheckSelfPermission(LuxDroidHost.LOCAL_NETWORK) != Android.Content.PM.Permission.Granted
                && LocalAddress.Is(setup.Server, System.Net.Dns.GetHostAddresses);
            // Set from the thread of the commands, so that the last command queued gives the value
            MainThread.BeginInvokeOnMainThread(() =>
            {
                this.WaitingForLocalNetwork = needed;
                if (needed)
                    this.LocalNetworkNeeded?.Invoke();
            });
            if (needed)
            {
                this._logger.LogInformation("LuxDSP is on the local network: the player waits for its permission");
                return null;
            }
            lock (this._exclusion)
            {
                PlayTestStatus status = this._test.State.Status;
                if (status == PlayTestStatus.Opening || status == PlayTestStatus.Playing)
                    throw new PlayerException("a test file is playing: stop it to start the player");
                this._playerHeld = true;
            }
            try
            {
                int? device = setup.Driver.AndroidDevice;
                RunningPlayer started;

                AndroidLibrary.Configure(new AndroidConfiguration(Chosen: new ChosenDriver(setup.Output.Id, setup.Driver.Backend)));
                this.LowerMusic(device);
                this._player.Start(setup);
                started = new RunningPlayer(setup.Name, $"{this._texts.Device(setup.Output)} · {this._texts.Driver(setup.Driver)}", device, this._player.Volume!);
                MainThread.BeginInvokeOnMainThread(() => PlaybackService.PlayerStarted(started));
                return null;
            }
            catch
            {
                lock (this._exclusion)
                    this._playerHeld = false;
                throw;
            }
        });
    }

    /// <summary>
    /// Queues a stop of the player, whose failure the user learns
    /// </summary>
    /// <param name="outputLost">Whether the player stops because its output went, and not for the user</param>
    /// <returns>A task that completes once the player stopped</returns>
    public Task Stop(bool outputLost = false)
    {
        this.Queued = null;
        this.OutputLost = outputLost;
        return this.Run(PlayerMessageKind.Ended, this.StopRun);
    }

    /// <summary>
    /// Queues a stop of the player as the app shuts down: a failure is logged only
    /// </summary>
    /// <returns>A task that completes once the player stopped</returns>
    public Task ShutDown()
    {
        this.Queued = null;
        this.OutputLost = false;
        return this.Run(null, this.StopRun);
    }

    /// <summary>
    /// Plays <paramref name="file"/> on <paramref name="chosen"/>, unless the player is held; on a driver of Android
    /// the music volume goes to its minimum first, or the test fails
    /// </summary>
    /// <param name="chosen">The output and the driver</param>
    /// <param name="file">The test file</param>
    /// <param name="repeat">Whether the file plays in a loop</param>
    /// <exception cref="InvalidOperationException">The player runs</exception>
    public void StartTest(OutputChoice chosen, TestFile file, bool repeat)
    {
        lock (this._exclusion)
        {
            if (this._playerHeld)
                throw new InvalidOperationException("the player is running: stop it to play a test file");
            this._test.Start(
                chosen.Output, chosen.Driver, file, repeat, () => this.LowerMusic(chosen.Driver.AndroidDevice));
        }
    }

    /// <summary>
    /// Runs <paramref name="work"/> after the commands queued before it, off the main thread, and tells the failure it
    /// returns or throws with a message of <paramref name="kind"/>, or logs it without one
    /// </summary>
    /// <param name="kind">The message of a failure; null to log it only</param>
    /// <param name="work">The command, which returns why it failed or null</param>
    /// <returns>A task that completes once the command ran and its outcome is published</returns>
    public Task Run(PlayerMessageKind? kind, Func<string?> work)
    {
        TaskCompletionSource done = new TaskCompletionSource();

        this.Pending++;
        this.Changed?.Invoke();
        this._commands = this._commands.ContinueWith(
            _ =>
            {
                string? failure;
                try
                {
                    failure = work();
                }
                catch (Exception error)
                {
                    // Whatever fails, the command is over: the user learns why and the state moves on
                    failure = error.Message;
                }
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    this.Pending--;
                    if (failure is not null)
                    {
                        this._logger.LogWarning("player {What}: {Failure}", kind == PlayerMessageKind.StartFailed ? "not started" : "ended", failure);
                        if (kind.HasValue)
                            this.Failed?.Invoke(new PlayerMessage(kind.Value, failure));
                    }
                    this.Changed?.Invoke();
                    done.SetResult();
                });
            },
            CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        return done.Task;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Lowers the music volume of Android to its minimum, the only level it attenuates from, and waits for it; the USB
    /// driver and a device with a fixed volume have none
    /// </summary>
    /// <param name="device">The Android device the driver plays on; null for the USB driver</param>
    /// <exception cref="PlayerException">The music volume does not go to its minimum</exception>
    private void LowerMusic(int? device)
    {
        long lowering = Stopwatch.GetTimestamp();

        while (device is not null && !VolumeKeys.LowerMusic(this._context, this._logger))
        {
            if (Stopwatch.GetElapsedTime(lowering).TotalMilliseconds >= VOLUME_SETTLE_MS)
                throw new PlayerException("the music volume of Android does not go to its minimum");
            Thread.Sleep(VOLUME_RETRY_MS);
        }
    }

    /// <summary>
    /// Stops the player on the thread of the commands; a refusal for the protocol version is only logged, since the
    /// Home tells it
    /// </summary>
    /// <returns>Why its run failed; null when it did not, or when LuxDSP refused it for its protocol version</returns>
    private string? StopRun()
    {
        string? failure;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            this.WaitingForLocalNetwork = false;
            PlaybackService.PlayerStopped();
        });
        failure = this._player.Stop();
        if (failure is not null && this._player.Rejection == RejectCode.ProtocolVersionMismatch)
        {
            this._logger.LogWarning("player ended: {Failure}", failure);
            failure = null;
        }
        lock (this._exclusion)
            this._playerHeld = false;
        return failure;
    }

    #endregion

    #region Properties

    /// <summary>
    /// Starts and stops queued and not done yet: meanwhile the player is neither running nor ended
    /// </summary>
    public int Pending { get; private set; }

    /// <summary>
    /// What the last start queued runs with, until a stop is queued
    /// </summary>
    public PlayerSetup? Queued { get; private set; }

    /// <summary>
    /// The last command stopped the player because Android played media on no output listed, as it does for a moment
    /// while a Bluetooth device connects: the player starts again once there is one
    /// </summary>
    public bool OutputLost { get; private set; }

    /// <summary>
    /// The last command was a start that did not run: LuxDSP is on the local network and the app lacks its permission.
    /// Main thread
    /// </summary>
    public bool WaitingForLocalNetwork { get; private set; }

    #endregion
}
