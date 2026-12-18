// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxDroid.Settings;
using LuxHPA.Output;

namespace LuxDroid.Playback;

/// <summary>
/// The outputs of the phone as the app offers them, and the output and driver the output library takes as chosen: the
/// USB driver reads a DAC, and so detaches it from Android, only when it is the chosen driver. While Android Auto is
/// connected the player plays on the output of the car in place of the saved one, which stays saved. Main thread.
/// </summary>
public sealed class PhoneOutputList
{
    #region Constants

    /// <summary>
    /// The driver that reaches the car: the mixer of Android on the output where Android plays media, which Android
    /// Auto takes
    /// </summary>
    private const Backend CAR_BACKEND = Backend.AndroidAudioTrack;

    #endregion

    #region Class fields

    /// <summary>
    /// The settings of the app
    /// </summary>
    private readonly AppSettingsStore _store;

    /// <summary>
    /// Where the choice that fails is logged
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The outputs of the phone, as <see cref="Outputs"/> gives them
    /// </summary>
    private List<AndroidOutputInfo> _outputs = new List<AndroidOutputInfo>();

    /// <summary>
    /// The output where Android plays media, which the output of Android stands for; null while none is listed
    /// </summary>
    private string? _mediaOutput;

    /// <summary>
    /// The output the USB driver reads the DAC for: the saved one, or the one the user picks in the form of the output
    /// until it closes; null for the automatic mode
    /// </summary>
    private string? _choiceOutputId;

    /// <summary>
    /// The driver of <see cref="_choiceOutputId"/>
    /// </summary>
    private string? _choiceDriverId;

    #endregion

    #region Constructor

    /// <summary>
    /// Starts with no outputs and the saved output as the choice
    /// </summary>
    /// <param name="store">The settings of the app</param>
    /// <param name="logger">Where the choice that fails is logged</param>
    public PhoneOutputList(AppSettingsStore store, ILogger logger)
    {
        this._store = store;
        this._logger = logger;
        this._choiceOutputId = store.Output.OutputId;
        this._choiceDriverId = store.Output.DriverId;
    }

    #endregion

    #region Public methods

    /// <summary>
    /// The outputs of the phone, each with the drivers that play on it: first the output of Android,
    /// <see cref="OutputSettings.ANDROID_OUTPUT"/>, with the drivers of Android on the output where Android plays
    /// media, then each USB DAC with the USB driver
    /// </summary>
    /// <returns>The outputs</returns>
    public IReadOnlyList<AndroidOutputInfo> Outputs()
    {
        return this._outputs;
    }

    /// <summary>
    /// The user picks <paramref name="outputId"/> and <paramref name="driverId"/> in the form of the output: the USB
    /// driver reads the DAC of the output only when it is the driver picked, as the saved output does. The form gives
    /// the choice back to the saved output and driver as it closes without saving; a save takes the saved ones.
    /// </summary>
    /// <param name="outputId">The identity of the output, or null for the automatic mode</param>
    /// <param name="driverId">The identity of its driver, or null</param>
    public void ChooseOutput(string? outputId, string? driverId)
    {
        this._choiceOutputId = outputId;
        this._choiceDriverId = driverId;
        this.Choose();
    }

    /// <summary>
    /// The output <paramref name="outputId"/> and the driver <paramref name="driverId"/> as the player takes them among
    /// the outputs of the phone, with <see cref="DriverOf"/>; while no output is chosen, the one of the automatic mode,
    /// <see cref="AutomaticOutput"/>, which follows the outputs as they change
    /// </summary>
    /// <param name="outputId">The identity of the output chosen, or null</param>
    /// <param name="driverId">The identity of its driver, or null</param>
    /// <returns>The output and its driver, each null when it is not among the outputs</returns>
    public ListedOutput Listed(string? outputId, string? driverId)
    {
        AndroidOutputInfo? output;

        if (outputId is null)
        {
            OutputChoice? picked = AutomaticOutput.Pick(this._outputs);
            return new ListedOutput(picked?.Output, picked?.Driver);
        }
        output = this.OutputOf(outputId);
        return new ListedOutput(output, DriverOf(output, driverId));
    }

    /// <summary>
    /// The output and the driver the player plays on: those of the car while it is connected, otherwise those of the
    /// settings, as <see cref="Listed"/> takes them
    /// </summary>
    /// <returns>The output and its driver, each null when it is not among the outputs</returns>
    public ListedOutput Active()
    {
        AndroidOutputInfo? output;

        if (!this.Car)
            return this.Listed(this._store.Output.OutputId, this._store.Output.DriverId);
        output = this.OutputOf(OutputSettings.ANDROID_OUTPUT);
        return new ListedOutput(output, output?.Drivers.FirstOrDefault(driver => driver.Backend == CAR_BACKEND));
    }

    /// <summary>
    /// Android Auto connected or went: while connected the player plays on the output of the car, and the output
    /// library takes it as chosen
    /// </summary>
    /// <param name="connected">Whether Android Auto is connected</param>
    public void FollowCar(bool connected)
    {
        this.Car = connected;
        if (connected && this.Active().Driver is null)
            this._logger.LogWarning("the output where Android plays media has no driver {Backend} for the car", CAR_BACKEND);
        this.Choose();
    }

    /// <summary>
    /// The output and the driver the player plays on, <see cref="Active"/>, when they are among the outputs of the
    /// phone: the output of Android as the output where Android plays media, with its identity
    /// </summary>
    /// <returns>The output and its driver, or null</returns>
    public OutputChoice? ChosenOutput()
    {
        (AndroidOutputInfo? output, AndroidDriverInfo? driver) = this.Active();

        if (output is null || driver is null)
            return null;
        if (output.Id == OutputSettings.ANDROID_OUTPUT)
            output = output with { Id = this._mediaOutput! };
        return new OutputChoice(output, driver);
    }

    /// <summary>
    /// The output <paramref name="outputId"/> among the outputs of the phone
    /// </summary>
    /// <param name="outputId">The identity of the output</param>
    /// <returns>The output as listed, or null</returns>
    public AndroidOutputInfo? OutputOf(string? outputId)
    {
        foreach (AndroidOutputInfo output in this._outputs)
        {
            if (output.Id == outputId)
                return output;
        }
        return null;
    }

    /// <summary>
    /// The driver <paramref name="driverId"/> of <paramref name="output"/>; on the output of Android, whose device
    /// follows media, its most direct driver when the device has not that one
    /// </summary>
    /// <param name="output">The output</param>
    /// <param name="driverId">The identity of the driver</param>
    /// <returns>The driver the player plays with, or null</returns>
    public static AndroidDriverInfo? DriverOf(AndroidOutputInfo? output, string? driverId)
    {
        if (output is null)
            return null;
        // Indexed, so that each reading of the state allocates nothing
        for (int index = 0; index < output.Drivers.Count; index++)
        {
            if (output.Drivers[index].Id == driverId)
                return output.Drivers[index];
        }
        return output.Id == OutputSettings.ANDROID_OUTPUT && output.Drivers.Count > 0 ? output.Drivers[0] : null;
    }

    #endregion

    #region Internal methods

    /// <summary>
    /// Takes the outputs listed again, and gives the output library the choice among them
    /// </summary>
    /// <param name="arranged">The outputs as the app offers them</param>
    internal void Show(PhoneOutputs arranged)
    {
        this._mediaOutput = arranged.Media?.Id;
        this._outputs = arranged.Outputs;
        this.Choose();
    }

    /// <summary>
    /// Forgets the outputs, until they are listed again
    /// </summary>
    internal void Clear()
    {
        this._outputs = new List<AndroidOutputInfo>();
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The output library takes the output and the driver of the choice, or of the car while it is connected, while
    /// they are among the outputs, and no choice otherwise, which they take again once they are back
    /// </summary>
    private void Choose()
    {
        (AndroidOutputInfo? output, AndroidDriverInfo? driver) = this.Car ? this.Active() : this.Listed(this._choiceOutputId, this._choiceDriverId);

        if (output is not null && output.Id == OutputSettings.ANDROID_OUTPUT)
            output = output with { Id = this._mediaOutput! };
        try
        {
            AndroidLibrary.Configure(new AndroidConfiguration(
                Chosen: output is not null && driver is not null ? new ChosenDriver(output.Id, driver.Backend) : ChosenDriver.None));
        }
        catch (OutputException error)
        {
            this._logger.LogWarning("output {Output} with {Driver} not chosen: {Error}", output?.Id ?? "none", driver?.Id ?? "none", error.Message);
        }
    }

    #endregion

    #region Properties

    /// <summary>
    /// Android Auto is connected: the player plays on the output of the car
    /// </summary>
    public bool Car { get; private set; }

    #endregion
}
