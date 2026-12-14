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
    /// The player of the phone is starting
    /// </summary>
    PlayerStarting,

    /// <summary>
    /// The music server does not list the player of the phone
    /// </summary>
    PhoneMissing,
}

/// <summary>
/// What the media session shows Android Auto while the player of the phone is not followed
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
/// The state the media session shows Android Auto without a player followed. Android Auto drops a command of the car
/// at the first error after it, so a state that passes on its own is shown connecting, never as an error.
/// </summary>
public static class CarSession
{
    #region Public methods

    /// <summary>
    /// The state of the session for <paramref name="problem"/>: while a command of the car waits, the player stopped,
    /// starting, connecting, the control not reaching the music server yet or the phone not yet listed by it is on its
    /// way; without a command, the player off is stopped unless LuxDSP is not reachable, and only connecting is on its
    /// way
    /// </summary>
    /// <param name="problem">Why the music tabs cannot work; the sign-in is shown before</param>
    /// <param name="commandWaiting">A command of the car waits for the player</param>
    /// <param name="playerOn">The player of the phone runs</param>
    /// <returns>The state</returns>
    public static CarState Of(PhoneProblem problem, bool commandWaiting, bool playerOn)
    {
        bool passing = problem == PhoneProblem.None || problem == PhoneProblem.Connecting || problem == PhoneProblem.PlayerStarting;

        if (commandWaiting && (passing || problem == PhoneProblem.PlayerStopped || problem == PhoneProblem.ControlUnreachable || problem == PhoneProblem.PhoneMissing))
            return CarState.Connecting;
        if (!playerOn && !commandWaiting && problem != PhoneProblem.Unreachable)
            return CarState.Stopped;
        return passing ? CarState.Connecting : CarState.Error;
    }

    #endregion
}
