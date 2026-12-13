using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxDroid.Host;
using LuxDroid.Localization;
using LuxDroid.Platform;
using LuxDroid.Playback;
using LuxDroid.Settings;
using LuxHPA.Output;
using System.Text;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// The diagnostics: the diagnostic log with its export, and the play test of the raw test files on the output and
/// driver chosen in the settings, with what Android granted, the hardware volume of a USB DAC, the specifications of
/// the output and the version of the output library. The play test is read four times a second while the page is
/// shown. The specifications and the verification are rows of a name and a value, under the title of their section.
/// </summary>
public sealed class DiagnosticsPage : AppPage
{
    #region Static fields

    /// <summary>
    /// How often the page reads the play test
    /// </summary>
    private static readonly TimeSpan s_refreshPeriod = TimeSpan.FromMilliseconds(250);

    #endregion

    #region Class fields

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The player of the phone, which runs the play test
    /// </summary>
    private readonly LuxDroidHost _host;

    /// <summary>
    /// The settings
    /// </summary>
    private readonly AppSettingsStore _settings;

    /// <summary>
    /// The wording of the values the page shows
    /// </summary>
    private readonly Formats _formats;

    /// <summary>
    /// The output and the driver of the settings
    /// </summary>
    private readonly Label _chosenOutput = FormLook.Title();

    /// <summary>
    /// The test file to play
    /// </summary>
    private readonly ChoiceField<string> _file;

    /// <summary>
    /// Whether the test file plays in a loop
    /// </summary>
    private readonly SwitchField _repeat;

    /// <summary>
    /// Starts the play test
    /// </summary>
    private readonly Button _play;

    /// <summary>
    /// The progress of the play test, its underruns and its error
    /// </summary>
    private readonly Label _playback = FormLook.Secondary();

    /// <summary>
    /// The hardware volume of the USB DAC, while the play test plays on one that has it
    /// </summary>
    private readonly VerticalStackLayout _volume = new VerticalStackLayout { Spacing = 8 };

    /// <summary>
    /// The level of the hardware volume
    /// </summary>
    private readonly Label _volumeLevel = FormLook.Title();

    /// <summary>
    /// The hardware volume, in steps of the DAC from its lowest level
    /// </summary>
    private readonly Slider _volumeSlider = new Slider();

    /// <summary>
    /// The hardware mute
    /// </summary>
    private readonly SwitchField _mute;

    /// <summary>
    /// The log
    /// </summary>
    private readonly ILogger<DiagnosticsPage> _logger;

    /// <summary>
    /// What the driver granted
    /// </summary>
    private readonly VerticalStackLayout _verification = new VerticalStackLayout();

    /// <summary>
    /// The specifications of the output
    /// </summary>
    private readonly VerticalStackLayout _specs = new VerticalStackLayout();

    /// <summary>
    /// The verification the rows show, built again only when it changes
    /// </summary>
    private Verification? _verificationShown;

    /// <summary>
    /// The output and the driver of the settings, while they are among the outputs of the phone
    /// </summary>
    private OutputChoice? _chosen;

    /// <summary>
    /// Stops the reading of the play test when the page closes
    /// </summary>
    private CancellationTokenSource? _refreshing;

    /// <summary>
    /// Set while the user drags the hardware volume slider, which stands at the step of the drag
    /// </summary>
    private bool _dragging;

    /// <summary>
    /// Set while the page shows the hardware volume, when a change of the mute switch is not the user's
    /// </summary>
    private bool _showing;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="host">The player of the phone</param>
    /// <param name="log">The diagnostic log</param>
    /// <param name="saver">Saves the export of the log where the user picks</param>
    /// <param name="settings">The settings</param>
    /// <param name="formats">The wording of the values the page shows</param>
    /// <param name="logger">The log</param>
    public DiagnosticsPage(
        IStringLocalizer<AppTexts> texts, LuxDroidHost host, DiagnosticLog log, DocumentSaver saver, AppSettingsStore settings, Formats formats,
        ILogger<DiagnosticsPage> logger)
        : base(texts, texts["diagnostics.title"])
    {
        SwitchField record = new SwitchField(texts["diagnostics.record"], log.IsRecording);
        FilledButton export = new FilledButton(texts["diagnostics.export"]) { IsEnabled = log.HasLog, HorizontalOptions = LayoutOptions.Start };
        TestFile? testFile = host.TestFiles.FirstOrDefault(item => item.Id == host.TestState.FileId) ?? host.TestFiles.FirstOrDefault();
        List<Choice<string>> files = new List<Choice<string>>(host.TestFiles.Count);
        FilledButton stop = new FilledButton(texts["diagnostics.stop"]);
        ScrollView scroll;

        this._texts = texts;
        this._logger = logger;
        this._host = host;
        this._settings = settings;
        this._formats = formats;
        record.Switch.Toggled += (_, change) => this.Record(log, change.Value, export);
        export.Clicked += async (_, _) => await this.ExportAsync(log, saver);

        foreach (TestFile item in host.TestFiles)
            files.Add(new Choice<string>(item.Id, item.Name));
        this._file = new ChoiceField<string>(texts["diagnostics.testFile"], files, testFile?.Id!);
        this._repeat = new SwitchField(texts["diagnostics.repeat"], false);
        this._play = new FilledButton(texts["diagnostics.play"]);
        this._play.Clicked += (_, _) =>
        {
            TestFile? test = this._host.TestFiles.FirstOrDefault(item => item.Id == this._file.Value);
            if (test is not null)
                this.RunCommand(texts["diagnostics.playerRunning"], () => this._host.StartTest(test, this._repeat.On));
        };
        stop.Clicked += (_, _) => this._host.StopTest();

        // The DAC takes the level where a drag ends; meanwhile the level it reads does not move the slider
        this._volumeSlider.DragStarted += (_, _) => this._dragging = true;
        this._volumeSlider.DragCompleted += (_, _) =>
        {
            this._dragging = false;
            HardwareVolume? hardware = this._host.TestState.Verification?.HardwareVolume;
            if (hardware is not null && hardware.MinDb.HasValue && hardware.StepDb.HasValue)
                this.RunCommand(texts["player.commandFailed"], () => this._host.SetTestVolume(hardware.MinDb.Value + Math.Round(this._volumeSlider.Value) * hardware.StepDb.Value));
        };
        this._mute = new SwitchField(texts["diagnostics.mute"], false);
        this._mute.Switch.Toggled += (_, change) =>
        {
            if (!this._showing)
                this.RunCommand(texts["player.commandFailed"], () => this._host.SetTestMute(change.Value));
        };
        this._volume.Children.Add(this._volumeLevel);
        this._volume.Children.Add(this._volumeSlider);
        this._volume.Children.Add(this._mute);

        scroll = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16),
                Spacing = 12,
                Children =
                {
                    FormLook.Group(texts["diagnostics.log"]),
                    record,
                    export,
                    FormLook.Group(texts["diagnostics.playTest"]),
                    this._chosenOutput,
                    this._file,
                    this._repeat,
                    new HorizontalStackLayout { Spacing = 8, Children = { this._play, stop } },
                    this._playback,
                    this._volume,
                    FormLook.Group(texts["diagnostics.verification"]),
                    this._verification,
                    FormLook.Group(texts["diagnostics.specifications"]),
                    this._specs,
                    FormLook.Secondary(AndroidLibrary.Version()),
                },
            },
        };
        scroll.Scrolled += (_, scrolled) => this.Bar.Follow(scrolled.ScrollY);
        this.Body = scroll;
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override void OnAppearing()
    {
        base.OnAppearing();
        this._host.OutputsChanged += this.OnOutputChanged;
        this._settings.Changed += this.OnOutputChanged;
        this.ShowOutput();
        this._refreshing = new CancellationTokenSource();
        _ = this.RefreshAsync(this._refreshing.Token);
    }

    /// <inheritdoc />
    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        this._host.OutputsChanged -= this.OnOutputChanged;
        this._settings.Changed -= this.OnOutputChanged;
        this._refreshing?.Cancel();
        this._refreshing?.Dispose();
        this._refreshing = null;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Starts or stops the recording of the diagnostic log; a failure comes as a Snackbar
    /// </summary>
    /// <param name="log">The diagnostic log</param>
    /// <param name="on">Whether the log records</param>
    /// <param name="export">The export, enabled while there is a log</param>
    private void Record(DiagnosticLog log, bool on, Button export)
    {
        try
        {
            if (on)
            {
                log.Start();
            }
            else
            {
                log.Stop();
            }
            export.IsEnabled = log.HasLog;
        }
        catch (IOException error)
        {
            this._logger.LogWarning(error, "diagnostic log not recorded");
            Snackbars.Show(this._texts["diagnostics.recordFailed"], error: true);
        }
    }

    /// <summary>
    /// Saves the export of the diagnostic log where the user picks; the outcome comes as a Snackbar
    /// </summary>
    /// <param name="log">The diagnostic log</param>
    /// <param name="saver">Saves the export where the user picks</param>
    /// <returns>A task that completes once the export is saved or failed</returns>
    private async Task ExportAsync(DiagnosticLog log, DocumentSaver saver)
    {
        try
        {
            bool saved = await saver.SaveAsync(output =>
            {
                log.Export(output);
                return Task.CompletedTask;
            });
            if (saved)
                Snackbars.Show(this._texts["diagnostics.exported"]);
        }
        catch (IOException error)
        {
            this._logger.LogWarning(error, "diagnostic log not exported");
            Snackbars.Show(this._texts["diagnostics.exportFailed"], error: true);
        }
    }

    /// <summary>
    /// A row of a name and its value, the value at the end
    /// </summary>
    /// <param name="name">The name</param>
    /// <param name="value">The value</param>
    /// <returns>The row</returns>
    private static Grid SpecRow(string name, string value)
    {
        Grid row = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)],
            ColumnSpacing = 16,
            Padding = new Thickness(0, 6),
        };

        row.Add(FormLook.Secondary(name), 0);
        row.Add(new Label { Text = value, HorizontalTextAlignment = TextAlignment.End }
            .Typed(TypeRole.BodyMedium).Themed(Label.TextColorProperty, Palette.OnSurface), 1);
        return row;
    }

    /// <summary>
    /// Runs a command of the play test; a refusal of the player comes as a Snackbar with <paramref name="refused"/>
    /// </summary>
    /// <param name="refused">What the Snackbar says</param>
    /// <param name="command">The command</param>
    private void RunCommand(string refused, Action command)
    {
        try
        {
            command();
        }
        catch (InvalidOperationException error)
        {
            this._logger.LogWarning(error, "play test command refused");
            Snackbars.Show(refused, error: true);
        }
    }

    /// <summary>
    /// Shows the output again on the main thread, for the events raised on other threads
    /// </summary>
    private void OnOutputChanged()
    {
        MainThread.BeginInvokeOnMainThread(this.ShowOutput);
    }

    /// <summary>
    /// Shows the output and the driver of the settings, with the specifications of the output as the library
    /// reads them now
    /// </summary>
    private void ShowOutput()
    {
        this._chosen = this._host.OutputList.ChosenOutput();
        if (this._chosen.HasValue)
        {
            this._chosenOutput.Text = this._texts["common.pair", this._chosen.Value.Output.Name, this._chosen.Value.Driver.Name];
        }
        else
        {
            this._chosenOutput.Text = this._texts["diagnostics.noOutputChosen"];
        }

        this._specs.Clear();
        if (this._chosen.HasValue)
        {
            try
            {
                foreach (SpecSection section in AndroidLibrary.Specs(this._chosen.Value.Output.Id))
                {
                    this._specs.Add(new Label { Text = section.Title, Margin = new Thickness(0, 12, 0, 2) }
                        .Typed(TypeRole.TitleSmall).Themed(Label.TextColorProperty, Palette.OnSurface));
                    foreach (SpecItem item in section.Items)
                        this._specs.Add(SpecRow(item.Key, item.Value));
                }
            }
            catch (OutputException)
            {
                // The output left with its device since the list was read: it shows again with the next list
                this._specs.Clear();
            }
        }
        this.ShowTest();
    }

    /// <summary>
    /// Shows the play test every <see cref="s_refreshPeriod"/> until <paramref name="token"/> is cancelled
    /// </summary>
    /// <param name="token">Cancelled when the page closes</param>
    private async Task RefreshAsync(CancellationToken token)
    {
        using PeriodicTimer timer = new PeriodicTimer(s_refreshPeriod);
        try
        {
            while (await timer.WaitForNextTickAsync(token))
                this.ShowTest();
        }
        catch (OperationCanceledException)
        {
            // The page closed
        }
    }

    /// <summary>
    /// Shows the play test as it is now
    /// </summary>
    private void ShowTest()
    {
        PlayTestState test = this._host.TestState;
        HardwareVolume? hardware = test.Verification?.HardwareVolume;

        this._play.IsEnabled = this._chosen.HasValue && !this._chosen.Value.Driver.NeedsPermission && this._file.Picked;
        this._playback.Text = this.Playback(test);
        this._volume.IsVisible = test.Status == PlayTestStatus.Playing && hardware is not null && (hardware.HasVolume || hardware.HasMute);
        if (hardware is not null)
            this.ShowHardwareVolume(hardware);

        // The rows are built again only for another verification
        if (test.Verification != this._verificationShown)
        {
            this._verificationShown = test.Verification;
            this._verification.Clear();
            if (test.Verification is not null)
            {
                this._verification.Add(FormLook.Title(this._formats.Verification(test.Verification.Certainty)));
                foreach (SpecItem fact in test.Verification.Facts)
                    this._verification.Add(SpecRow(fact.Key, fact.Value));
                foreach (string reason in test.Verification.Reasons)
                    this._verification.Add(FormLook.Secondary("· " + reason));
            }
        }
    }

    /// <summary>
    /// The progress of the play test, its underruns once it started, and its error
    /// </summary>
    /// <param name="test">The play test</param>
    /// <returns>The text</returns>
    private string Playback(PlayTestState test)
    {
        StringBuilder playback = new StringBuilder();

        playback.Append(this._texts["diagnostics.position", this._texts["diagnostics.status." + test.Status], test.PositionSeconds, test.DurationSeconds].Value);
        if (test.Status != PlayTestStatus.Idle)
        {
            playback.Append('\n');
            if (test.Underruns.HasValue)
            {
                playback.Append(this._texts["diagnostics.xruns", test.Underruns.Value].Value);
            }
            else
            {
                playback.Append(this._texts["diagnostics.xrunsNotReported"].Value);
            }
        }
        if (test.Error is not null)
            playback.Append('\n').Append(this._texts["diagnostics.error", test.Error].Value);
        return playback.ToString();
    }

    /// <summary>
    /// Shows the hardware volume of the USB DAC: its level, the slider in steps of the DAC where the DAC tells its range,
    /// and the mute where it has one. The switch of the mute takes the state without taking it as the user's.
    /// </summary>
    /// <param name="hardware">The hardware volume</param>
    private void ShowHardwareVolume(HardwareVolume hardware)
    {
        string level;
        bool slides;

        this._showing = true;
        if (!hardware.HasVolume)
        {
            level = this._texts["diagnostics.hardwareVolumeAbsent"];
        }
        else if (hardware.Db.HasValue)
        {
            level = this._texts["diagnostics.hardwareVolumeDb", hardware.Db.Value];
        }
        else
        {
            level = this._texts["diagnostics.hardwareVolumeUnreadable"];
        }
        this._volumeLevel.Text = this._texts["diagnostics.hardwareVolume", level];

        slides = hardware.HasVolume && hardware.MinDb.HasValue && hardware.MaxDb.HasValue && hardware.StepDb.HasValue && hardware.StepDb.Value > 0;
        this._volumeSlider.IsVisible = slides;
        if (slides && !this._dragging)
        {
            this._volumeSlider.Maximum = Math.Round((hardware.MaxDb!.Value - hardware.MinDb!.Value) / hardware.StepDb!.Value);
            this._volumeSlider.Value = hardware.Db.HasValue ? Math.Round((hardware.Db.Value - hardware.MinDb.Value) / hardware.StepDb.Value) : 0;
        }
        this._mute.IsVisible = hardware.HasMute;
        this._mute.Switch.IsToggled = hardware.Muted == true;
        this._showing = false;
    }

    #endregion
}
