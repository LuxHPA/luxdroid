// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.Media;
using Android.OS;
using Android.Runtime;
using Microsoft.Extensions.Logging;
using LuxDroid.Playback;
using LuxDroid.Settings;
using LuxHPA.Player.Configuration;

namespace LuxDroid.Platform;

/// <summary>
/// The audio focus of media the playback service holds while the player runs, asked again while the player plays
/// without it. As the Behavior settings say, a call pauses LMS with the pause button of the remote of the player and
/// resumes it when the call ends, another app that takes the audio pauses it, and either may release the USB DAC.
/// Main thread.
/// </summary>
internal sealed class PlaybackFocus
{
    #region Constants

    /// <summary>
    /// How long a refused request of the audio focus waits before it is made again, in milliseconds
    /// </summary>
    private const long FOCUS_RETRY_MS = 1000;

    #endregion

    #region Class fields

    /// <summary>
    /// The audio manager
    /// </summary>
    private readonly AudioManager _audio;

    /// <summary>
    /// The handler of the main thread
    /// </summary>
    private readonly Handler _main;

    /// <summary>
    /// The player of the phone
    /// </summary>
    private readonly LuxDroidPlayer _player;

    /// <summary>
    /// The settings of the app
    /// </summary>
    private readonly AppSettingsStore _settings;

    /// <summary>
    /// Where the focus logs
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Whether the player of the phone plays in the control of LuxDSP, when a refused focus is asked again
    /// </summary>
    private readonly Func<bool> _plays;

    /// <summary>
    /// The request of the audio focus of media
    /// </summary>
    private readonly AudioFocusRequestClass _request;

    /// <summary>
    /// Asks for the audio focus again after a refusal, while the player of the phone plays
    /// </summary>
    private readonly Java.Lang.Runnable _retry;

    /// <summary>
    /// LMS was paused for a call, and resumes when the call ends
    /// </summary>
    private bool _pausedForCall;

    #endregion

    #region Constructor

    /// <summary>
    /// Prepares the request of the audio focus of media, whose changes come on <paramref name="main"/>
    /// </summary>
    /// <param name="audio">The audio manager</param>
    /// <param name="main">The handler of the main thread</param>
    /// <param name="player">The player of the phone</param>
    /// <param name="settings">The settings of the app</param>
    /// <param name="logger">Where the focus logs</param>
    /// <param name="plays">Whether the player of the phone plays in the control of LuxDSP</param>
    public PlaybackFocus(AudioManager audio, Handler main, LuxDroidPlayer player, AppSettingsStore settings, ILogger logger, Func<bool> plays)
    {
        this._audio = audio;
        this._main = main;
        this._player = player;
        this._settings = settings;
        this._logger = logger;
        this._plays = plays;
        this._request = new AudioFocusRequestClass.Builder(AudioFocus.Gain)
            .SetAudioAttributes(OutputCallbacks.Media)!
            .SetOnAudioFocusChangeListener(new FocusListener(this), main)!
            .Build()!;
        this._retry = new Java.Lang.Runnable(this.Retry);
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Asks for the audio focus of media; Android tells no end of a refusal, so a refused request is made again after
    /// <see cref="FOCUS_RETRY_MS"/>
    /// </summary>
    public void Request()
    {
        this.Held = this._audio.RequestAudioFocus(this._request) == AudioFocusRequest.Granted;
        this._logger.LogInformation("audio focus {Answer}", this.Held ? "held" : "refused");
        this._main.RemoveCallbacks(this._retry);
        if (!this.Held)
            this._main.PostDelayed(this._retry, FOCUS_RETRY_MS);
    }

    /// <summary>
    /// Gives the audio focus back, when it is held, and forgets a pause for a call
    /// </summary>
    public void Abandon()
    {
        if (this.Held)
            this._audio.AbandonAudioFocusRequest(this._request);
        this.Held = false;
        this._pausedForCall = false;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Asks for the audio focus again while the player of the phone plays without it
    /// </summary>
    private void Retry()
    {
        if (!this.Held && this._plays())
            this.Request();
    }

    /// <summary>
    /// As the Behavior settings say, a call pauses LMS until it ends, or for good, or lets it play; another app that
    /// takes the audio pauses it for good, or lets it play. The player pauses and resumes LMS with the pause button of
    /// its remote. With the settings a pause also releases the USB DAC: the player closes its output, while LMS keeps
    /// it paused, and opens it again when LMS resumes.
    /// </summary>
    /// <param name="change">The change of the audio focus</param>
    private void FocusChanged(AudioFocus change)
    {
        switch (change)
        {
            case AudioFocus.Loss:
                this.FocusLost(false);
                break;
            case AudioFocus.LossTransient:
                this.FocusLost(true);
                break;
            case AudioFocus.Gain:
                this.FocusGained();
                break;
        }
    }

    /// <summary>
    /// The audio focus went to a call, <paramref name="call"/>, or to another app: LMS pauses, and the USB DAC is
    /// released, as the Behavior settings say
    /// </summary>
    /// <param name="call">The focus went to a call, for a while</param>
    private void FocusLost(bool call)
    {
        BehaviorSettings behavior = this._settings.Behavior;
        string what = call ? "lost for a while" : "lost";
        bool lmsPlaying;

        if (call ? behavior.OnCall == OnCall.KeepPlaying : behavior.OnOtherApp == OnOtherApp.KeepPlaying)
        {
            // Still held for the player: asking it again as LMS plays would take it from the other app
            this._logger.LogInformation("audio focus {What}: LMS keeps playing", what);
            return;
        }
        if (!call)
            this.Held = false;
        lmsPlaying = this._player.Playback == RemotePlayback.Playing;
        if (lmsPlaying)
        {
            this._pausedForCall = call && behavior.OnCall == OnCall.PauseAndResume;
            this._player.PressPause();
        }
        this._logger.LogInformation("audio focus {What}: {Done}", what, lmsPlaying ? "LMS paused with the remote of the player" : "LMS does not play");
        if (call && behavior.ReleaseOnCall)
            this._player.ReleaseDac(DacRelease.Call);
        if (!call && behavior.ReleaseOnOtherApp)
            this._player.ReleaseDac(DacRelease.OtherApp);
    }

    /// <summary>
    /// The audio focus came back: the USB DAC released for a call returns, and LMS paused for it resumes
    /// </summary>
    private void FocusGained()
    {
        bool resume = this._pausedForCall;
        RemotePlayback mode;
        bool resumes;

        this.Held = true;
        this._pausedForCall = false;
        this._player.ReacquireDac(DacRelease.Call);
        if (!resume)
            return;
        // The pause button resumes LMS that is paused and leaves LMS that is stopped, also LMS that stopped the player
        // to pause a remote stream
        mode = this._player.Playback;
        resumes = mode == RemotePlayback.Paused || mode == RemotePlayback.Stopped;
        if (resumes)
            this._player.PressPause();
        this._logger.LogInformation(
            "audio focus back: LMS {Done}", resumes ? "resumes with the remote of the player" : $"is not resumed, it is {mode.ToString().ToLowerInvariant()}");
    }

    #endregion

    #region Properties

    /// <summary>
    /// The audio focus is held
    /// </summary>
    public bool Held { get; private set; }

    #endregion

    #region Nested classes

    /// <summary>
    /// Hands the changes of the audio focus to the focus of the player
    /// </summary>
    private sealed class FocusListener : Java.Lang.Object, AudioManager.IOnAudioFocusChangeListener
    {
        /// <summary>
        /// The audio focus
        /// </summary>
        private readonly PlaybackFocus _owner;

        /// <summary>
        /// Hands the changes to <paramref name="owner"/>
        /// </summary>
        /// <param name="owner">The audio focus</param>
        public FocusListener(PlaybackFocus owner)
        {
            this._owner = owner;
        }

        /// <inheritdoc />
        public void OnAudioFocusChange([GeneratedEnum] AudioFocus focusChange)
        {
            this._owner.FocusChanged(focusChange);
        }
    }

    #endregion
}
