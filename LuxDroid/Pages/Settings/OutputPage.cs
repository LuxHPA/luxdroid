using Microsoft.Extensions.Localization;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Playback;
using LuxDroid.Settings;
using System.Globalization;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// The output and the driver the player plays on, with how it switches rates and DSD: the automatic mode, first, which
/// shows the output and the driver of <see cref="AutomaticOutput"/> it takes now, or an output chosen with its driver:
/// the output of Android, which plays where Android plays media, or a USB DAC with the USB driver of the app. The output
/// changes only while the player is stopped, except in the first run. A chosen output that is not connected stays
/// chosen, shown as not available. On the output of Android the page shows the driver the player plays with, the most
/// direct one when the device where Android plays media has not the driver chosen, which stays chosen until another one
/// is picked. The output and the driver picked here are the ones the player reads until the page closes, saved or
/// not.
/// </summary>
public sealed class OutputPage : SettingsFormPage
{
    #region Class fields

    /// <summary>
    /// The player of the phone
    /// </summary>
    private readonly LuxDroidHost _host;

    /// <summary>
    /// The outputs of the phone
    /// </summary>
    private readonly ChoiceField<string?> _output;

    /// <summary>
    /// In the automatic mode, the output and the driver it takes now
    /// </summary>
    private readonly Label _automatic = FormLook.Secondary();

    /// <summary>
    /// The page is part of the first run, where the output changes also while the player runs
    /// </summary>
    private readonly bool _firstRun;

    /// <summary>
    /// The drivers of the output picked
    /// </summary>
    private readonly ChoiceField<string?> _driver;

    /// <summary>
    /// Asks Android for the access to the DAC of <see cref="Waiting"/>
    /// </summary>
    private readonly Button _access;

    /// <summary>
    /// How DSD plays, on a driver that plays both DoP and native DSD
    /// </summary>
    private readonly ChoiceField<DsdMode> _dsd;

    /// <summary>
    /// The pause at a change of rate, in milliseconds
    /// </summary>
    private readonly ChoiceField<int> _rateDelay;

    /// <summary>
    /// The pause at a change between PCM and DSD, in milliseconds
    /// </summary>
    private readonly ChoiceField<int> _dsdDelay;

    /// <summary>
    /// The highest rate the output plays; null for no limit
    /// </summary>
    private readonly ChoiceField<int?> _maxRate;

    /// <summary>
    /// The silence a stream plays before the audio, in milliseconds
    /// </summary>
    private readonly ChoiceField<int> _warmUp;

    /// <summary>
    /// The idle seconds before the output closes; 0 keeps it open
    /// </summary>
    private readonly TextField _idleSeconds;

    /// <summary>
    /// The outputs of the phone, as the player read them last
    /// </summary>
    private IReadOnlyList<AndroidOutputInfo> _outputs;

    /// <summary>
    /// The identity of the output picked; null for the automatic mode
    /// </summary>
    private string? _outputId;

    /// <summary>
    /// The identity of the driver picked; null for the automatic mode
    /// </summary>
    private string? _driverId;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page, in the first run when <paramref name="next"/> is set
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="settings">The settings</param>
    /// <param name="host">The player of the phone</param>
    /// <param name="next">In the first run, where «Continue» goes</param>
    public OutputPage(IStringLocalizer<AppTexts> texts, AppSettingsStore settings, LuxDroidHost host, Func<Task>? next = null)
        : base(texts, settings, texts["settings.output"], next)
    {
        OutputSettings saved = settings.Output;
        List<Choice<int>> delays = new List<Choice<int>>();
        List<Choice<int?>> rates = new List<Choice<int?>> { new Choice<int?>(null, texts["output.noLimit"]) };
        List<Choice<int>> warmUps = new List<Choice<int>>();

        foreach (int ms in OutputSettings.DelaysMs)
            delays.Add(new Choice<int>(ms, ms == 0 ? texts["common.none"] : texts["common.milliseconds", ms]));
        foreach (int rate in OutputSettings.MaxRates)
            rates.Add(new Choice<int?>(rate, texts["output.rateKhz", (rate / 1000.0).ToString("0.###", CultureInfo.CurrentCulture)]));
        foreach (int ms in OutputSettings.WarmUpsMs)
            warmUps.Add(new Choice<int>(ms, ms == 0 ? texts["common.none"] : texts["common.milliseconds", ms]));
        this._host = host;
        this._firstRun = next is not null;
        this._outputs = host.OutputList.Outputs();
        this._outputId = saved.OutputId;
        this._driverId = saved.DriverId;
        this._output = new ChoiceField<string?>(texts["output.output"], new List<Choice<string?>>(), null);
        this._driver = new ChoiceField<string?>(texts["output.driver"], new List<Choice<string?>>(), null);
        this._access = new FilledButton(texts["output.requestAccess"]) { HorizontalOptions = LayoutOptions.Start };
        this._dsd = new ChoiceField<DsdMode>(
            texts["output.dsd"],
            new List<Choice<DsdMode>> { new Choice<DsdMode>(DsdMode.Dop, texts["output.dsdDop"]), new Choice<DsdMode>(DsdMode.Native, texts["output.dsdNative"]) },
            saved.DsdMode);
        // A delay saved outside the choices shows as the nearest one
        this._rateDelay = new ChoiceField<int>(texts["output.rateDelay"], delays, OutputSettings.DelaysMs.MinBy(ms => Math.Abs(ms - saved.RateDelayMs)));
        this._dsdDelay = new ChoiceField<int>(texts["output.dsdDelay"], delays, OutputSettings.DelaysMs.MinBy(ms => Math.Abs(ms - saved.DsdDelayMs)));
        this._maxRate = new ChoiceField<int?>(texts["output.maxRate"], rates, saved.MaxRate);
        this._warmUp = new ChoiceField<int>(texts["output.warmUp"], warmUps, saved.WarmUpMs);
        this._idleSeconds = new TextField(texts["output.idleSeconds"], saved.IdleSeconds.ToString(CultureInfo.CurrentCulture), Keyboard.Numeric);
        this.AddFields(
            this._output, this._automatic, this._driver, this._access, this._dsd, this._rateDelay, this._dsdDelay, this._maxRate, this._warmUp,
            this._idleSeconds);
        this._output.Changed += this.PickOutput;
        this._driver.Changed += () =>
        {
            this._driverId = this._driver.Value;
            this.Choose();
        };
        this._access.Clicked += (_, _) => this._host.RequestDacAccess(this.Waiting!);
        host.OutputsChanged += this.OnOutputsChanged;
        host.StateChanged += this.Show;
        this.Choose();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// The name of <paramref name="output"/> as the pages show it: the output of Android with the device
    /// where Android plays media
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="output">The output</param>
    /// <returns>The name</returns>
    public static string Name(IStringLocalizer<AppTexts> texts, AndroidOutputInfo output)
    {
        return output.Id == OutputSettings.ANDROID_OUTPUT ? texts["output.android", output.Name] : output.Name;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override bool Collect()
    {
        // The DSD delay shows only for a driver that plays DSD
        AndroidDriverInfo? driver = this.Listed.Driver;
        int dsdMs = driver is not null && driver.DsdFormats.Count > 0 ? this._dsdDelay.Value : this.Settings.Output.DsdDelayMs;
        int? idleSeconds = this.Integer(this._idleSeconds, 0, int.MaxValue, "errors.idleSeconds");

        if (idleSeconds is null)
            return false;
        this.Settings.Save(new OutputSettings(
            this._outputId, this._driverId, this._dsd.Picked ? this._dsd.Value : this.Settings.Output.DsdMode, this._rateDelay.Value, dsdMs,
            this._maxRate.Value, this._warmUp.Value, idleSeconds.Value));
        return true;
    }

    /// <summary>
    /// The player goes back to the saved output, which after a save is the one picked here
    /// </summary>
    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (this.Navigation.NavigationStack.Contains(this))
            return;

        this._host.OutputsChanged -= this.OnOutputsChanged;
        this._host.StateChanged -= this.Show;
        this._host.OutputList.ChooseOutput(this.Settings.Output.OutputId, this.Settings.Output.DriverId);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Whether <paramref name="format"/> is a DoP format of the player; the others carry native DSD
    /// </summary>
    /// <param name="format">The DSD format, by its configuration name</param>
    /// <returns>Whether it is DoP</returns>
    private static bool IsDop(string format)
    {
        return format == "dop" || format == "dop24_3";
    }

    /// <summary>
    /// Takes the output picked: a new output keeps the driver when it has it, otherwise takes its most direct one;
    /// the automatic mode takes its own
    /// </summary>
    private void PickOutput()
    {
        AndroidOutputInfo? chosen;

        this._outputId = this._output.Value;
        chosen = this.Listed.Output;
        if (this._outputId is null)
        {
            this._driverId = null;
        }
        else if (chosen is not null && chosen.Drivers.All(item => item.Id != this._driverId))
        {
            this._driverId = chosen.Drivers.FirstOrDefault()?.Id;
        }
        this.Choose();
    }

    /// <summary>
    /// Reads the outputs again and shows them, on the main thread
    /// </summary>
    private void OnOutputsChanged()
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            this._outputs = this._host.OutputList.Outputs();
            this.Show();
        });
    }

    /// <summary>
    /// Gives the output and the driver picked to the player, whose USB driver reads the DAC of the output only
    /// when it is the driver picked, and shows them
    /// </summary>
    private void Choose()
    {
        this._host.OutputList.ChooseOutput(this._outputId, this._driverId);
        this.Show();
    }

    /// <summary>
    /// Shows the outputs and the fields the driver picked takes
    /// </summary>
    private void Show()
    {
        List<Choice<string?>> outputs = new List<Choice<string?>>(this._outputs.Count + 1) { new Choice<string?>(null, this.Texts["output.automatic"]) };
        foreach (AndroidOutputInfo item in this._outputs)
            outputs.Add(new Choice<string?>(item.Id, Name(this.Texts, item)));
        ListedOutput listed = this.Listed;
        AndroidOutputInfo? chosen = listed.Output;
        AndroidDriverInfo? driver = listed.Driver;
        this._output.Fill(outputs, this._outputId);
        this._automatic.IsVisible = this._outputId is null && chosen is not null && driver is not null;
        if (this._automatic.IsVisible)
            this._automatic.Text = this.Texts["common.pair", Name(this.Texts, chosen!), driver!.Name];
        PlayerState state = this._host.State.State;
        this._output.IsEnabled = this._firstRun || (state != PlayerState.Starting && state != PlayerState.NotReaching && state != PlayerState.Playing
            && state != PlayerState.Paused && state != PlayerState.Idle);
        if (this._outputs.Count == 0)
        {
            this._output.Error = this.Texts["output.noOutputs"].Value;
        }
        else if (this._outputId is not null && chosen is null)
        {
            this._output.Error = this.Texts["errors.notAvailable"].Value;
        }
        else
        {
            this._output.Error = null;
        }

        List<Choice<string?>> drivers = new List<Choice<string?>>();
        if (this._outputId is not null && chosen is not null)
        {
            foreach (AndroidDriverInfo item in chosen.Drivers)
                drivers.Add(new Choice<string?>(item.Id, item.NeedsPermission ? this.Texts["output.driverNeedsAccess", item.Name] : item.Name));
        }
        this._driver.IsVisible = drivers.Count > 0;
        this._driver.Fill(drivers, driver?.Id);
        this._driver.Error = chosen is not null && this._driverId is not null && driver is null ? this.Texts["errors.notAvailable"].Value : null;
        this._access.IsVisible = this.Waiting is not null;
        this._dsd.IsVisible = driver is not null && driver.DsdFormats.Any(IsDop) && driver.DsdFormats.Any(format => !IsDop(format));
        this._dsdDelay.IsVisible = driver is not null && driver.DsdFormats.Count > 0;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The output and the driver picked, or those of the automatic mode, as the player takes them among the outputs of the
    /// phone
    /// </summary>
    private ListedOutput Listed => this._host.OutputList.Listed(this._outputId, this._driverId);

    /// <summary>
    /// The identity of the output whose DAC waits for the access of the app: the one picked when its driver does, in the
    /// automatic mode the first connected DAC that does; null for none
    /// </summary>
    private string? Waiting
    {
        get
        {
            if (this._outputId is null)
                return this._outputs.FirstOrDefault(output => output.Drivers.Any(item => item.NeedsPermission))?.Id;
            return this.Listed.Driver?.NeedsPermission == true ? this._outputId : null;
        }
    }

    #endregion
}
