// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Core;
using LuxDroid.Localization;
using LuxDroid.Playback;
using LuxDroid.Server;
using LuxDroid.Settings;
using LuxDroid.Design;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// Settings, the tab: the group «This phone», each row with its value under it. With the player of the phone stopped
/// by the user, the select of the player the app controls follows its switch, with the LuxDSP players of the music
/// server and the one chosen. USB is there with the USB driver, Built-in DAC with the output on the built-in DAC; the
/// values follow the player, the outputs of the phone and the zone of Roon as they change.
/// </summary>
public sealed class SettingsPage : AppPage
{
    #region Constants

    /// <summary>
    /// The page that takes the donations for the development of Lux
    /// </summary>
    private const string SUPPORT_PAGE = "https://buymeacoffee.com/simonefil";

    /// <summary>
    /// The privacy policy of the app
    /// </summary>
    private const string PRIVACY_PAGE = "https://luxhpa.github.io/luxdroid/privacy/";

    #endregion

    #region Class fields

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The settings
    /// </summary>
    private readonly AppSettingsStore _settings;

    /// <summary>
    /// The player of the phone
    /// </summary>
    private readonly LuxDroidHost _host;

    /// <summary>
    /// LuxDSP as the phone sees it, with the zone of Roon
    /// </summary>
    private readonly PhoneServer _server;

    /// <summary>
    /// The row of the player, with its state and its switch
    /// </summary>
    private readonly SettingsRow _player;

    /// <summary>
    /// Whether the player runs; turned by the user to start or stop it
    /// </summary>
    private readonly Switch _running = new Switch();

    /// <summary>
    /// Asks Android for the access to the DAC, in place of the switch while the player waits for it
    /// </summary>
    private readonly Button _access;

    /// <summary>
    /// The select of the player the app controls
    /// </summary>
    private readonly Select<string?> _remote;

    /// <summary>
    /// The select of the player the app controls with the spacing of a form, shown while the user stopped the player
    /// of the phone
    /// </summary>
    private readonly FormColumn _remoteForm;

    /// <summary>
    /// The players the select lists
    /// </summary>
    private List<Choice<string?>> _remoteChoices = new List<Choice<string?>>();

    /// <summary>
    /// The row of the source
    /// </summary>
    private readonly SettingsRow _source;

    /// <summary>
    /// The row of the output
    /// </summary>
    private readonly SettingsRow _output;

    /// <summary>
    /// The row of the volume
    /// </summary>
    private readonly SettingsRow _volume;

    /// <summary>
    /// The row of the USB driver, shown with the USB driver
    /// </summary>
    private readonly SettingsRow _usb;

    /// <summary>
    /// The row of the built-in DAC, shown with the output on the built-in DAC
    /// </summary>
    private readonly SettingsRow _dac;

    /// <summary>
    /// The row of the behaviour
    /// </summary>
    private readonly SettingsRow _behavior;

    /// <summary>
    /// The row of the advanced settings
    /// </summary>
    private readonly SettingsRow _advanced;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="settings">The settings</param>
    /// <param name="host">The player of the phone</param>
    /// <param name="server">LuxDSP as the phone sees it, with the zone of Roon</param>
    /// <param name="services">The services of the app, which create the pages of the rows</param>
    public SettingsPage(
        IStringLocalizer<AppTexts> texts, AppSettingsStore settings, LuxDroidHost host, PhoneServer server, IServiceProvider services)
        : base(texts["settings.title"], false, master: true)
    {
        this._texts = texts;
        this._settings = settings;
        this._host = host;
        this._server = server;
        this._access = new Button(texts["output.requestAccess"]);
        this._access.Clicked += (_, _) => this._host.RequestDacAccess();
        // The switch shows whether the player runs, and turns while a start is under way: only a change away from
        // what the state shows is a choice of the user. Turned on, the app controls the phone again
        this._running.Toggled += async (_, change) =>
        {
            if (change.Value == (this._host.State.Action == PlayerAction.Stop))
                return;
            if (change.Value)
                this._settings.Save(RemoteSettings.Default);
            await (change.Value ? this._host.StartAsync() : this._host.StopAsync());
        };
        this._player = new SettingsRow(texts["settings.phonePlayer"], new Grid { Children = { this._running, this._access } });
        this._remote = new Select<string?>(texts["settings.remotePlayer"], this._remoteChoices, null);
        this._remote.Changed += () => this._settings.Save(new RemoteSettings(this._remote.Value, this._remoteChoices.Find(choice => choice.Value == this._remote.Value)!.Label));
        this._remoteForm = new FormColumn { this._remote };
        this._source = this.Opens<SourcePage>(texts["settings.source"], services);
        this._output = this.Opens<OutputPage>(texts["settings.output"], services);
        this._volume = this.Opens<VolumePage>(texts["settings.volume"], services);
        this._usb = this.Opens<UsbPage>(texts["settings.usb"], services);
        this._dac = this.Opens<BuiltInDacPage>(texts["settings.builtInDac"], services);
        this._behavior = this.Opens<BehaviorPage>(texts["settings.behavior"], services);
        this._advanced = this.Opens<AdvancedPage>(texts["settings.advanced"], services);
        ScrollView scroll = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Children =
                {
                    new GroupHeader(texts["settings.phone"]),
                    this._player, this._remoteForm, this._source, this._output, this._volume, this._usb, this._dac, this._behavior, this._advanced,
                    new SettingsRow(texts["settings.support"], () => Launcher.Default.OpenAsync(SUPPORT_PAGE), SettingsRowEnd.Outside),
                    new SettingsRow(texts["settings.privacy"], () => Launcher.Default.OpenAsync(PRIVACY_PAGE), SettingsRowEnd.Outside),
                    this.Opens<DiagnosticsPage>(texts["diagnostics.title"], services),
                    new SettingsRow(texts["settings.exit"], () =>
                    {
                        this._host.Exit();
                        return Task.CompletedTask;
                    }, SettingsRowEnd.Nothing),
                },
            },
        };
        this.Contents.Follow(scroll);
        this.Body = scroll;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnShown()
    {
        base.OnShown();
        this._host.StateChanged += this.OnChanged;
        this._host.OutputsChanged += this.OnChanged;
        this._server.Changed += this.Show;
        this._settings.Changed += this.OnChanged;
        this.Show();
    }

    /// <inheritdoc />
    protected override void OnHidden()
    {
        base.OnHidden();
        this._host.StateChanged -= this.OnChanged;
        this._host.OutputsChanged -= this.OnChanged;
        this._server.Changed -= this.Show;
        this._settings.Changed -= this.OnChanged;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// A row that opens the page <typeparamref name="TPage"/>, marked as chosen while its page stands in the detail
    /// </summary>
    /// <typeparam name="TPage">The page</typeparam>
    /// <param name="title">The title of the row</param>
    /// <param name="services">The services of the app, which create the page</param>
    /// <returns>The row</returns>
    private SettingsRow Opens<TPage>(string title, IServiceProvider services) where TPage : AppPage
    {
        SettingsRow? row = null;

        row = new SettingsRow(title, () => this.ChooseAsync(() => TabsPage.Shown.OpenAsync(services.GetRequiredService<TPage>()), chosen => row!.Chosen = chosen));
        return row;
    }

    /// <summary>
    /// Shows the values of the rows on the main thread, for the events of the player raised on other threads
    /// </summary>
    private void OnChanged()
    {
        MainThread.BeginInvokeOnMainThread(this.Show);
    }

    /// <summary>
    /// Shows the values of the rows
    /// </summary>
    private void Show()
    {
        PlaybackSnapshot state = this._host.State;
        string luxdsp;
        string? zone;
        ListedOutput listed;

        this._player.Value = state.State switch
        {
            PlayerState.NoSource => this._texts["status.noSource"],
            PlayerState.WaitingForOutput => this._texts["status.waitingOutput"],
            PlayerState.WaitingForAccess => this._texts["status.waitingAccess"],
            PlayerState.WaitingForLocalNetwork => this._texts["status.waitingLocalNetwork"],
            PlayerState.Starting => this._texts["status.starting"],
            PlayerState.Stopped => this._texts["status.stopped"],
            PlayerState.NotReaching => this._texts["server.unreachable"],
            PlayerState.Playing => this._texts["status.playing"],
            PlayerState.Paused => this._texts["status.paused"],
            _ => this._texts["status.idle"],
        };
        this._player.Waiting = state.State is PlayerState.WaitingForOutput or PlayerState.WaitingForAccess or PlayerState.WaitingForLocalNetwork;
        this._running.IsVisible = state.Action != PlayerAction.RequestAccess;
        this._running.IsEnabled = state.Action == PlayerAction.Start || state.Action == PlayerAction.Stop;
        this._running.IsToggled = state.Action == PlayerAction.Stop;
        this._access.IsVisible = state.Action == PlayerAction.RequestAccess;
        this.ShowRemote();

        luxdsp = this._settings.Source.Chosen
            ? this._texts["common.pair", this._texts["source.luxdsp"], this._settings.Source.Server!.Authority].Value
            : this._texts["settings.noSource"].Value;
        zone = this._server.Info?.ZoneName == true && !this._server.Remote ? this._server.Current?.Player.Name : null;
        this._source.Value = zone is null ? luxdsp : this._texts["settings.sourceZone", luxdsp, zone];

        listed = this.ShowOutput();
        this._volume.Value = this._settings.Volume.AlignVolume ? this._texts["settings.volumeAligned"] : this._texts["settings.volumeNotAligned"];
        this._usb.IsVisible = (listed.Driver?.Id ?? this._settings.Output.DriverId) == AppSettingsStore.USB_DRIVER_ID;
        this._usb.Value = UsbPage.BufferLabel(this._texts, this._settings.Usb.Buffer);
        this._dac.IsVisible = listed.Output?.BuiltInDac == true;
        this._dac.Value = this._texts["common.pair", this._texts["dac.format." + this._settings.BuiltInDac.AudioFormat], this._texts["dac.buffer." + this._settings.BuiltInDac.Buffer]];
        this._behavior.Value = this.BehaviorValue();
        this._advanced.Value = this._settings.Advanced.PlayerName;
    }

    /// <summary>
    /// Shows the select of the player the app controls while the user stopped the player of the phone: the LuxDSP
    /// players of the music server but the phone, and the one chosen also while the music server does not list it. It
    /// is filled again only when they changed, so that its menu stays open meanwhile
    /// </summary>
    private void ShowRemote()
    {
        RemoteSettings remote = this._settings.Remote;
        List<Choice<string?>> choices = [.. this._server.Players
            .Where(player => player.LuxDspPlayerId != this._server.PhonePlayerId)
            .Select(player => new Choice<string?>(player.LuxDspPlayerId, player.Name))];

        this._remoteForm.IsVisible = this._host.StoppedByUser;
        if (remote.Chosen && !choices.Exists(choice => choice.Value == remote.PlayerId))
            choices.Add(new Choice<string?>(remote.PlayerId, remote.PlayerName!));
        if (choices.SequenceEqual(this._remoteChoices) && this._remote.Value == remote.PlayerId)
            return;
        this._remoteChoices = choices;
        this._remote.Fill(choices, remote.PlayerId);
    }

    /// <summary>
    /// Shows the value of the output: the automatic mode with the output and the driver it takes now, or the output
    /// chosen with its driver, which is saved even while its device is not connected
    /// </summary>
    /// <returns>The output and the driver the value shows; null each while there is none</returns>
    private ListedOutput ShowOutput()
    {
        AndroidOutputInfo? chosen;
        AndroidDriverInfo? driver;

        if (this._settings.Output.OutputId is null)
        {
            ListedOutput automatic = this._host.OutputList.Listed(null, null);
            string label = this._texts["output.automatic"];
            this._output.Value = automatic.Output is not null && automatic.Driver is not null
                ? this._texts["common.pair", label, this._texts["common.pair", this._texts.Output(automatic.Output), this._texts.Driver(automatic.Driver)]]
                : label;
            return automatic;
        }

        chosen = this._host.OutputList.Outputs().FirstOrDefault(item => item.Id == this._settings.Output.OutputId);
        driver = chosen?.Drivers.FirstOrDefault(item => item.Id == this._settings.Output.DriverId);
        this._output.Value = chosen is not null && driver is not null
            ? this._texts["common.pair", this._texts.Output(chosen), this._texts.Driver(driver)]
            : this._texts["settings.outputGone"];
        return new ListedOutput(chosen, driver);
    }

    /// <summary>
    /// The value of the behaviour: what a call and another app do, and what releases the DAC
    /// </summary>
    /// <returns>The value</returns>
    private string BehaviorValue()
    {
        BehaviorSettings behavior = this._settings.Behavior;
        string choices = this._texts["settings.behaviorValue",
            BehaviorPage.OnCallChoices(this._texts).First(choice => choice.Value == behavior.OnCall).Label,
            BehaviorPage.OnOtherAppChoices(this._texts).First(choice => choice.Value == behavior.OnOtherApp).Label].Value;
        List<string> released = new List<string>();

        if (behavior.ReleaseOnCall)
            released.Add(this._texts["settings.releaseCalls"].Value);
        if (behavior.ReleaseOnOtherApp)
            released.Add(this._texts["settings.releaseOtherApps"].Value);
        if (behavior.ReleaseOnHome)
            released.Add(this._texts["settings.releaseHome"].Value);
        if (released.Count == 0)
            return choices;
        return this._texts["common.pair", choices, this._texts["settings.behaviorRelease", string.Join(", ", released)]];
    }

    #endregion
}
