// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using LuxDroid.Settings;
using LuxHPA.Player.Configuration;

namespace LuxDroid.Playback;

/// <summary>
/// Reads the state of the player as the pages show it, from the settings, the outputs of the phone, the commands
/// queued and the player. Main thread.
/// </summary>
internal sealed class PlayerStateReader
{
    #region Class fields

    /// <summary>
    /// The settings of the app
    /// </summary>
    private readonly AppSettingsStore _store;

    /// <summary>
    /// The outputs of the phone
    /// </summary>
    private readonly PhoneOutputList _outputs;

    /// <summary>
    /// The commands of the player
    /// </summary>
    private readonly PlayerRunner _runner;

    /// <summary>
    /// The player
    /// </summary>
    private readonly LuxDroidPlayer _player;

    #endregion

    #region Constructor

    /// <summary>
    /// Reads the state from its sources
    /// </summary>
    /// <param name="store">The settings of the app</param>
    /// <param name="outputs">The outputs of the phone</param>
    /// <param name="runner">The commands of the player</param>
    /// <param name="player">The player</param>
    public PlayerStateReader(AppSettingsStore store, PhoneOutputList outputs, PlayerRunner runner, LuxDroidPlayer player)
    {
        this._store = store;
        this._outputs = outputs;
        this._runner = runner;
        this._player = player;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// The state of the player as it is now
    /// </summary>
    /// <returns>The state</returns>
    public PlaybackSnapshot Read()
    {
        SourceSettings source = this._store.Source;
        (AndroidOutputInfo? output, AndroidDriverInfo? driver) = this._outputs.Active();
        bool chosen = output is not null && driver is not null;
        bool running = this._player.Running;
        bool connected = running && this._player.Connected;
        bool starting = this._runner.Pending > 0;

        return new PlaybackSnapshot(
            this.StateOf(source.Chosen, chosen ? driver : null, starting, running, connected),
            running ? this._player.Stream : null,
            ActionOf(source.Chosen, chosen ? driver : null, starting, running));
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The state of the player: what it waits for, or, while it runs connected, what LMS plays
    /// </summary>
    /// <param name="sourceChosen">LuxDSP is chosen</param>
    /// <param name="driver">The driver of the chosen output; null when no output is chosen</param>
    /// <param name="starting">The player is starting</param>
    /// <param name="running">The player runs</param>
    /// <param name="connected">The player that runs reaches LuxDSP</param>
    /// <returns>The state</returns>
    private PlayerState StateOf(bool sourceChosen, AndroidDriverInfo? driver, bool starting, bool running, bool connected)
    {
        if (!sourceChosen)
            return PlayerState.NoSource;
        if (driver is null)
            return PlayerState.WaitingForOutput;
        if (driver.NeedsPermission)
            return PlayerState.WaitingForAccess;
        if (starting)
            return PlayerState.Starting;
        if (!running)
            return this._runner.WaitingForLocalNetwork ? PlayerState.WaitingForLocalNetwork : PlayerState.Stopped;
        if (!connected)
            return PlayerState.NotReaching;
        return this._player.Playback switch
        {
            RemotePlayback.Playing => PlayerState.Playing,
            RemotePlayback.Paused => PlayerState.Paused,
            _ => PlayerState.Idle,
        };
    }

    /// <summary>
    /// The action the page offers on the player
    /// </summary>
    /// <param name="sourceChosen">LuxDSP is chosen</param>
    /// <param name="driver">The driver of the chosen output; null when no output is chosen</param>
    /// <param name="starting">The player is starting</param>
    /// <param name="running">The player runs</param>
    /// <returns>The action</returns>
    private static PlayerAction ActionOf(bool sourceChosen, AndroidDriverInfo? driver, bool starting, bool running)
    {
        if (!sourceChosen || driver is null || starting)
            return PlayerAction.None;
        if (driver.NeedsPermission)
            return PlayerAction.RequestAccess;
        return running ? PlayerAction.Stop : PlayerAction.Start;
    }

    #endregion
}
