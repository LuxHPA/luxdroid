// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxDroid.Host;
using LuxDroid.Localization;
using LuxDroid.Playback;
using LuxDroid.Settings;
using LuxHPA.Api.Presentation;
using LuxHPA.Output;
using System.Text;
using LuxDroid.Design;
using LuxHPA.Design.Tokens;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// The diagnostics: the play test of the raw test files on the output and driver chosen in the settings, with what
/// Android granted, the hardware volume of a USB DAC, the specifications of the output, the version of the output
/// library and the export of its dump. The play test is read four times a second while the page is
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
    private readonly TextBlock _chosenOutput = new TextBlock();

    /// <summary>
    /// The test file to play
    /// </summary>
    private readonly Select<string> _file;

    /// <summary>
    /// Whether the test file plays in a loop
    /// </summary>
    private readonly ToggleRow _repeat;

    /// <summary>
    /// Starts the play test
    /// </summary>
    private readonly Button _play;

    /// <summary>
    /// The progress of the play test
    /// </summary>
    private readonly Tag _progress = new Tag(string.Empty);

    /// <summary>
    /// The underruns of the play test, once it started
    /// </summary>
    private readonly Tag _underruns = new Tag(string.Empty);

    /// <summary>
    /// The error of the play test
    /// </summary>
    private readonly Tag _testError = new Tag(string.Empty) { Tone = TagTone.Error };

    /// <summary>
    /// The hardware volume of the USB DAC, while the play test plays on one that has it
    /// </summary>
    private readonly VerticalStackLayout _volume = new VerticalStackLayout();

    /// <summary>
    /// The level of the hardware volume
    /// </summary>
    private readonly TextBlock _volumeLevel = new TextBlock();

    /// <summary>
    /// The hardware volume, in steps of the DAC from its lowest level
    /// </summary>
    private readonly Slider _volumeSlider = new Slider();

    /// <summary>
    /// The hardware mute
    /// </summary>
    private readonly ToggleRow _mute;

    /// <summary>
    /// The log
    /// </summary>
    private readonly ILogger<DiagnosticsPage> _logger;

    /// <summary>
    /// The header of what the driver granted, shown only with a verification
    /// </summary>
    private readonly GroupHeader _verificationHeader;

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

    /// <summary>
    /// The count of the readings of the specifications: a reading shows its rows while it is the last one
    /// </summary>
    private int _specsRead;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="host">The player of the phone</param>
    /// <param name="saver">Saves the dump where the user picks</param>
    /// <param name="settings">The settings</param>
    /// <param name="formats">The wording of the values the page shows</param>
    /// <param name="logger">The log</param>
    public DiagnosticsPage(
        IStringLocalizer<AppTexts> texts, LuxDroidHost host, DocumentSaver saver, AppSettingsStore settings, Formats formats,
        ILogger<DiagnosticsPage> logger)
        : base(texts["diagnostics.title"])
    {
        Button export = new Button(texts["diagnostics.export"]) { Ghost = true };
        TestFile? testFile = host.TestFiles.FirstOrDefault(item => item.Id == host.TestState.FileId) ?? host.TestFiles.FirstOrDefault();
        List<Choice<string>> files = new List<Choice<string>>(host.TestFiles.Count);
        Button stop = new Button(texts["diagnostics.stop"]) { Ghost = true };
        ScrollView scroll;

        this._texts = texts;
        this._logger = logger;
        this._host = host;
        this._settings = settings;
        this._formats = formats;
        export.Clicked += async (_, _) => await this.ExportAsync(saver);

        foreach (TestFile item in host.TestFiles)
            files.Add(new Choice<string>(item.Id, item.Name));
        this._file = new Select<string>(texts["diagnostics.testFile"], files, testFile?.Id!);
        this._repeat = new ToggleRow(texts["diagnostics.repeat"], false);
        this._play = new Button(texts["diagnostics.play"]);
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
        this._mute = new ToggleRow(texts["diagnostics.mute"], false);
        this._mute.Control.Toggled += (_, change) =>
        {
            if (!this._showing)
                this.RunCommand(texts["player.commandFailed"], () => this._host.SetTestMute(change.Value));
        };
        this._volume.Children.Add(this._volumeLevel);
        this._volume.Children.Add(this._volumeSlider);
        this._volume.Children.Add(this._mute);
        this._verificationHeader = new GroupHeader(texts["diagnostics.verification"]) { IsVisible = false };

        scroll = new ScrollView
        {
            Content = new FormColumn
            {
                new GroupHeader(texts["diagnostics.playTest"]),
                this._chosenOutput,
                this._file,
                this._repeat,
                new ActionRow(this._play, stop),
                new VerticalStackLayout { this._progress, this._underruns, this._testError },
                this._volume,
                this._verificationHeader,
                this._verification,
                new GroupHeader(texts["diagnostics.specifications"]),
                this._specs,
                new TextBlock(AndroidLibrary.Version(), secondary: true),
                new ActionRow(export),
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
        this._host.OutputsChanged += this.OnOutputChanged;
        this._settings.Changed += this.OnOutputChanged;
        this._refreshing = new CancellationTokenSource();
        this.ShowOutput();
        _ = this.RefreshAsync(this._refreshing.Token);
    }

    /// <inheritdoc />
    protected override void OnHidden()
    {
        base.OnHidden();
        this._host.OutputsChanged -= this.OnOutputChanged;
        this._settings.Changed -= this.OnOutputChanged;
        this._refreshing?.Cancel();
        this._refreshing?.Dispose();
        this._refreshing = null;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Saves the dump of the output library where the user picks, read once the user has picked; the outcome comes as
    /// a Snackbar
    /// </summary>
    /// <param name="saver">Saves the dump where the user picks</param>
    /// <returns>A task that completes once the dump is saved or failed</returns>
    private async Task ExportAsync(DocumentSaver saver)
    {
        try
        {
            bool saved = await saver.SaveAsync(async output =>
            {
                // The library reads every output and the audio policy: off the main thread
                string dump = await Task.Run(AndroidLibrary.Dump);
                await using StreamWriter writer = new StreamWriter(output, new UTF8Encoding(false), leaveOpen: true);
                await writer.WriteAsync(dump);
            });
            if (saved)
                Snackbar.Show(this._texts["diagnostics.exported"]);
        }
        catch (Exception error) when (error is IOException or OutputException)
        {
            this._logger.LogWarning(error, "dump not exported");
            Snackbar.Show(this._texts["diagnostics.exportFailed"], error: true);
        }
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
            Snackbar.Show(refused, error: true);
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
    /// Shows the output and the driver of the settings, then the specifications of the output as the library reads
    /// them now
    /// </summary>
    private void ShowOutput()
    {
        this._chosen = this._host.OutputList.ChosenOutput();
        if (this._chosen.HasValue)
        {
            this._chosenOutput.Text = this._texts["common.pair", this._texts.Device(this._chosen.Value.Output), this._texts.Driver(this._chosen.Value.Driver)];
        }
        else
        {
            this._chosenOutput.Text = this._texts["diagnostics.noOutputChosen"];
        }

        // A change that arrives once the page has closed waits for the page to show again
        if (this._refreshing is not null)
            _ = this.ShowSpecsAsync(this._chosen?.Output.Id, this._refreshing.Token);
        this.ShowTest();
    }

    /// <summary>
    /// Shows the specifications of the output <paramref name="outputId"/>, read off the main thread, once the page has
    /// entered: their rows laid out while the page enters would take the frames of its motion
    /// </summary>
    /// <param name="outputId">The identity of the output, null without an output</param>
    /// <param name="token">Cancelled when the page closes</param>
    /// <returns>A task that completes once the rows are shown</returns>
    private async Task ShowSpecsAsync(string? outputId, CancellationToken token)
    {
        int reading = ++this._specsRead;
        Task entered = Task.Delay(LuxMotion.Page.Duration, token);
        IReadOnlyList<SpecSection> sections = Array.Empty<SpecSection>();

        try
        {
            if (outputId is not null)
                sections = await Task.Run(() => AndroidLibrary.Specs(outputId));
        }
        catch (OutputException error)
        {
            // The output left with its device since the list was read: it shows again with the next list
            this._logger.LogDebug("specifications of {Output} not read: {Error}", outputId, error.Message);
        }
        try
        {
            await entered;
        }
        catch (OperationCanceledException)
        {
            // The page closed
            return;
        }
        if (reading != this._specsRead)
            return;

        this._specs.Clear();
        foreach (SpecSection section in sections)
        {
            this._specs.Add(new GroupHeader(section.Title));
            foreach (SpecItem item in section.Items)
                this._specs.Add(new KeyValue(item.Key, item.Value) { Mono = true });
        }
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
        this.ShowPlayback(test);
        this._volume.IsVisible = test.Status == PlayTestStatus.Playing && hardware is not null && (hardware.HasVolume || hardware.HasMute);
        if (hardware is not null)
            this.ShowHardwareVolume(hardware);

        // The rows are built again only for another verification
        if (test.Verification != this._verificationShown)
        {
            this._verificationShown = test.Verification;
            this._verification.Clear();
            this._verificationHeader.IsVisible = test.Verification is not null;
            if (test.Verification is not null)
            {
                this._verification.Add(new TextBlock(this._texts.Verification(this._formats, test.Verification.Certainty)));
                foreach (SpecItem fact in test.Verification.Facts)
                    this._verification.Add(new KeyValue(fact.Key, fact.Value) { Mono = true });
                foreach (string reason in test.Verification.Reasons)
                    this._verification.Add(new TextBlock("· " + reason, secondary: true));
            }
        }
    }

    /// <summary>
    /// Shows the progress of the play test, lit while it plays, its underruns once it started, and its error
    /// </summary>
    /// <param name="test">The play test</param>
    private void ShowPlayback(PlayTestState test)
    {
        this._progress.Text = this._texts["diagnostics.position", this._texts["diagnostics.status." + test.Status], test.PositionSeconds, test.DurationSeconds];
        this._progress.Tone = test.Status == PlayTestStatus.Playing ? TagTone.On : TagTone.Plain;
        this._underruns.IsVisible = test.Status != PlayTestStatus.Idle;
        this._underruns.Text = test.Underruns.HasValue
            ? this._texts["diagnostics.xruns", test.Underruns.Value]
            : this._texts["diagnostics.xrunsNotReported"];
        this._testError.IsVisible = test.Error is not null;
        this._testError.Text = test.Error is null ? null : this._texts["diagnostics.error", test.Error].Value;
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
        this._mute.Control.IsToggled = hardware.Muted == true;
        this._showing = false;
    }

    #endregion
}
