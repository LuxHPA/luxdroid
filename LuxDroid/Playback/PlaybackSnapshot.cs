// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxHPA.Player.App;

namespace LuxDroid.Playback;

/// <summary>
/// What the player is doing, as the app words it
/// </summary>
public enum PlayerState
{
    /// <summary>
    /// No LuxDSP address is set
    /// </summary>
    NoSource,

    /// <summary>
    /// The chosen output, or its driver, is not among the outputs of the phone
    /// </summary>
    WaitingForOutput,

    /// <summary>
    /// The chosen driver plays once the user grants access to the DAC
    /// </summary>
    WaitingForAccess,

    /// <summary>
    /// The player did not start: LuxDSP is on the local network, which the app may not reach without its permission
    /// </summary>
    WaitingForLocalNetwork,

    /// <summary>
    /// A start or a stop is under way
    /// </summary>
    Starting,

    /// <summary>
    /// The player does not run
    /// </summary>
    Stopped,

    /// <summary>
    /// The player runs and is not connected to LuxDSP
    /// </summary>
    NotReaching,

    /// <summary>
    /// LMS plays on the player
    /// </summary>
    Playing,

    /// <summary>
    /// LMS paused the player
    /// </summary>
    Paused,

    /// <summary>
    /// The player is connected and nothing plays
    /// </summary>
    Idle,
}

/// <summary>
/// What the control of the player in the settings does
/// </summary>
public enum PlayerAction
{
    /// <summary>
    /// No control
    /// </summary>
    None,

    /// <summary>
    /// Starts the player
    /// </summary>
    Start,

    /// <summary>
    /// Stops the player
    /// </summary>
    Stop,

    /// <summary>
    /// Asks the user for access to the DAC of the chosen output
    /// </summary>
    RequestAccess,
}

/// <summary>
/// The state of the player for the pages of the app; a value, which the host compares at each reading without allocating
/// </summary>
/// <param name="State">What the player is doing</param>
/// <param name="Stream">
/// What the open output plays, with its underruns, while the player runs: a change of it raises
/// <see cref="LuxDroidHost.StateChanged"/>, which redraws the step of the phone in the signal path
/// </param>
/// <param name="Action">What the control of the player in the settings does</param>
public readonly record struct PlaybackSnapshot(PlayerState State, PlayerStream? Stream, PlayerAction Action);
