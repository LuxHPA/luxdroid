// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

namespace LuxDroid.Core;

/// <summary>
/// Why the music tabs cannot work, as the phone sees LuxDSP, the music server and the player of the phone
/// </summary>
public enum PhoneProblem
{
    /// <summary>
    /// Nothing: the music server can be browsed and played
    /// </summary>
    None,

    /// <summary>
    /// LuxDSP, its control of the music server or the player of the phone is connecting
    /// </summary>
    Connecting,

    /// <summary>
    /// LuxDSP is not reachable
    /// </summary>
    Unreachable,

    /// <summary>
    /// LuxDSP asks for the sign-in of the user
    /// </summary>
    SignIn,

    /// <summary>
    /// No LuxDSP is chosen
    /// </summary>
    NoSource,

    /// <summary>
    /// LuxDSP refused the player of the phone for its protocol version
    /// </summary>
    Rejected,

    /// <summary>
    /// The source of LuxDSP plays without a control of the music server
    /// </summary>
    NoControl,

    /// <summary>
    /// The music server refused the credentials of the control
    /// </summary>
    ControlRejected,

    /// <summary>
    /// The control does not reach the music server, as before its first connection and while it connects again
    /// </summary>
    ControlUnreachable,

    /// <summary>
    /// The player of the phone is stopped
    /// </summary>
    PlayerStopped,

    /// <summary>
    /// The player of the phone waits for its output
    /// </summary>
    WaitingForOutput,

    /// <summary>
    /// The player of the phone waits for the access to its DAC
    /// </summary>
    WaitingForAccess,

    /// <summary>
    /// LuxDSP is on the local network, which the app may not reach without its permission: the app does not reach it,
    /// or the player of the phone did not start
    /// </summary>
    WaitingForLocalNetwork,

    /// <summary>
    /// The player of the phone is starting
    /// </summary>
    PlayerStarting,

    /// <summary>
    /// The music server does not list the player of the phone
    /// </summary>
    PhoneMissing,

    /// <summary>
    /// The music server does not list the player the app controls in place of the phone
    /// </summary>
    TargetMissing,
}

/// <summary>
/// What the media session shows Android Auto while the player of the phone is not followed, or a problem keeps the car
/// from it
/// </summary>
public enum CarState
{
    /// <summary>
    /// The player is off, which a command of the car turns on
    /// </summary>
    Stopped,

    /// <summary>
    /// The player is on its way: Android Auto keeps waiting
    /// </summary>
    Connecting,

    /// <summary>
    /// A problem the user must solve, with its message: Android Auto drops the command of the car
    /// </summary>
    Error,
}

/// <summary>
/// The state the media session shows Android Auto without a player followed, or in its place while a problem keeps the
/// car from it. Android Auto drops a command of the car
/// at the first error after it, so a state that passes on its own is shown connecting, never as an error.
/// </summary>
public static class CarSession
{
    #region Constants

    /// <summary>
    /// The seconds a state that passes on its own lasts before the car sees it as a problem: a command of the car waits
    /// that long for the player it turned on, a player just started is on its way that long, and a link to LuxDSP lost
    /// for longer is LuxDSP not reachable
    /// </summary>
    public const int WINDOW_SECONDS = 20;

    #endregion

    #region Public methods

    /// <summary>
    /// The problem the car sees, also while the player of the phone is followed: the one of the Home, or LuxDSP not
    /// reachable once the link to it has been lost for <see cref="WINDOW_SECONDS"/>, or at once when the last command of
    /// the car did not run while it is lost
    /// </summary>
    /// <param name="problem">Why the music tabs cannot work, as the Home sees it</param>
    /// <param name="lost">How long the link to LuxDSP has been lost, while the app reconnects; null while it is not lost</param>
    /// <param name="failed">The last command of the car did not run, and nothing passed on its own since</param>
    /// <returns>The problem</returns>
    public static PhoneProblem Seen(PhoneProblem problem, TimeSpan? lost, bool failed)
    {
        if (problem == PhoneProblem.None && lost is not null && (failed || lost >= TimeSpan.FromSeconds(WINDOW_SECONDS)))
            return PhoneProblem.Unreachable;
        return problem;
    }

    /// <summary>
    /// The state of the session for <paramref name="problem"/>. After a command of the car that did not play, a problem
    /// that does not pass on its own stays an error. While a command of the car waits, or shortly after the player
    /// started, the player stopped, starting, connecting, waiting for the local network as a new start asks for it,
    /// the control not reaching the music server yet or the phone not yet listed by it is on its way. Otherwise the
    /// player off is stopped unless LuxDSP is not reachable or the local network is missing, and only what passes on
    /// its own is on its way.
    /// </summary>
    /// <param name="problem">Why the music tabs cannot work; the sign-in is shown before</param>
    /// <param name="starting">A command of the car waits for the player, or the player started shortly before</param>
    /// <param name="playerOn">The player of the phone runs</param>
    /// <param name="failed">The last command of the car did not play, and nothing passed on its own since</param>
    /// <returns>The state</returns>
    public static CarState Of(PhoneProblem problem, bool starting, bool playerOn, bool failed)
    {
        bool passing = Passes(problem);

        if (failed && !passing)
            return CarState.Error;
        if (starting && (passing || problem == PhoneProblem.PlayerStopped || problem == PhoneProblem.WaitingForLocalNetwork
                || problem == PhoneProblem.ControlUnreachable || problem == PhoneProblem.PhoneMissing))
            return CarState.Connecting;
        if (!playerOn && !starting && problem != PhoneProblem.Unreachable && problem != PhoneProblem.WaitingForLocalNetwork)
            return CarState.Stopped;
        return passing ? CarState.Connecting : CarState.Error;
    }

    /// <summary>
    /// Whether <paramref name="problem"/> passes on its own: nothing, LuxDSP or the player connecting, the player
    /// starting
    /// </summary>
    /// <param name="problem">The problem</param>
    /// <returns>True when it passes on its own</returns>
    public static bool Passes(PhoneProblem problem)
    {
        return problem == PhoneProblem.None || problem == PhoneProblem.Connecting || problem == PhoneProblem.PlayerStarting;
    }

    /// <summary>
    /// Whether <paramref name="problem"/> is solved in the app: the sign-in, the choice of LuxDSP, the access to the
    /// DAC, the permission of the local network
    /// </summary>
    /// <param name="problem">The problem</param>
    /// <returns>True when the car offers to open the app for it</returns>
    public static bool OpensApp(PhoneProblem problem)
    {
        return problem == PhoneProblem.SignIn || problem == PhoneProblem.NoSource || problem == PhoneProblem.WaitingForAccess
            || problem == PhoneProblem.WaitingForLocalNetwork;
    }

    #endregion
}
