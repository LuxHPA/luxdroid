// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using LuxDroid.Design;
using LuxDroid.Localization;
using LuxDroid.Platform;
using LuxDroid.Playback;
using LuxDroid.Server;
using LuxHPA.Api;
using LuxHPA.Api.Presentation;
using System.Diagnostics;

namespace LuxDroid.Pages.Player;

/// <summary>
/// The signal path of the player the app controls in a sheet, as LuxDSP draws it: the state of the player with its
/// dot, the clipping when there is any, the route from the format of the source to the one of the device, and the steps
/// on the rail, the chain of SoX in a tile block with its engine and its speed, the live values at the end and the
/// details of a step on a tap. For the phone the last step is the phone, in place of the device step of LuxDSP: its
/// device and driver, the access, the format, the volume and the underruns. On a driver of Android the volume is the
/// music volume of Android, which takes the place of the volume step of LuxDSP. Another player ends with the device
/// step of LuxDSP.
/// While open and the app visible it follows the state at most every <see cref="s_period"/>.
/// </summary>
public sealed class SignalPathSheet : ScrollView
{
    #region Constants

    /// <summary>
    /// The key of the step of the phone
    /// </summary>
    private const string PHONE_KEY = "phone";

    #endregion

    #region Static fields

    /// <summary>
    /// The shortest time between two drawings of the sheet
    /// </summary>
    private static readonly TimeSpan s_period = TimeSpan.FromMilliseconds(500);

    #endregion

    #region Class fields

    /// <summary>
    /// LuxDSP as the phone sees it
    /// </summary>
    private readonly PhoneServer _server;

    /// <summary>
    /// The host of the player of the phone
    /// </summary>
    private readonly LuxDroidHost _host;

    /// <summary>
    /// The state of the phone and of LuxDSP
    /// </summary>
    private readonly PhoneStatus _status;

    /// <summary>
    /// The volume of the phone, followed while the sheet is open
    /// </summary>
    private readonly PhoneVolume _volume;

    /// <summary>
    /// The labels of numbers and rates
    /// </summary>
    private readonly Formats _formats;

    /// <summary>
    /// The texts of the path
    /// </summary>
    private readonly IStringLocalizer<PresentationTexts> _pathTexts;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The log of the drawings of the sheet
    /// </summary>
    private readonly ILogger<SignalPathSheet> _logger;

    /// <summary>
    /// The path
    /// </summary>
    private readonly SignalChain _chain = new SignalChain();

    /// <summary>
    /// The state changed since it was shown
    /// </summary>
    private bool _changed;

    /// <summary>
    /// The changes of the state while the sheet is open
    /// </summary>
    private int _changes;

    /// <summary>
    /// The drawings that built the views while the sheet is open
    /// </summary>
    private int _builds;

    /// <summary>
    /// The drawings that updated the views in place while the sheet is open
    /// </summary>
    private int _updates;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the sheet
    /// </summary>
    /// <param name="services">The services of the app</param>
    private SignalPathSheet(IServiceProvider services)
    {
        this._server = services.GetRequiredService<PhoneServer>();
        this._host = services.GetRequiredService<LuxDroidHost>();
        this._status = services.GetRequiredService<PhoneStatus>();
        this._volume = new PhoneVolume(services.GetRequiredService<LuxDroidPlayer>(), this._host, this._server, services.GetRequiredService<ILogger<PhoneVolume>>());
        this._formats = services.GetRequiredService<Formats>();
        this._pathTexts = services.GetRequiredService<IStringLocalizer<PresentationTexts>>();
        this._texts = services.GetRequiredService<IStringLocalizer<AppTexts>>();
        this._logger = services.GetRequiredService<ILogger<SignalPathSheet>>();
        this.Content = new VerticalStackLayout { new SheetTitle(this._pathTexts["signalPath.sheetTitle"]), this._chain };
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Opens the signal path of the player the app controls
    /// </summary>
    /// <param name="services">The services of the app</param>
    public static void Show(IServiceProvider services)
    {
        SignalPathSheet sheet = new SignalPathSheet(services);
        Stopwatch opened = Stopwatch.StartNew();
        VisibleTicker ticker = new VisibleTicker(Application.Current!.Dispatcher, services.GetRequiredService<AppVisibility>(), s_period, sheet.DrawChanges);

        sheet._server.Changed += sheet.OnChanged;
        sheet._host.StateChanged += sheet.OnChanged;
        sheet._volume.Changed += sheet.OnChanged;
        sheet.Draw();
        ticker.Start();
        Sheet.Show(sheet, null, () =>
        {
            ticker.Stop();
            sheet._server.Changed -= sheet.OnChanged;
            sheet._host.StateChanged -= sheet.OnChanged;
            sheet._volume.Dispose();
            sheet._logger.LogDebug(
                "signal path open {Seconds:F0} s: {Changes} changes of the state, {Builds} builds, {Updates} updates in place",
                opened.Elapsed.TotalSeconds, sheet._changes, sheet._builds, sheet._updates);
        });
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Takes note of a change of the state, which the next tick draws
    /// </summary>
    private void OnChanged()
    {
        this._changed = true;
        Interlocked.Increment(ref this._changes);
    }

    /// <summary>
    /// Draws the state when it changed since it was shown
    /// </summary>
    private void DrawChanges()
    {
        if (!this._changed)
            return;

        this._changed = false;
        this.Draw();
    }

    /// <summary>
    /// Shows the path as it stands now; for the phone with its own step at the end, which ends the path with its
    /// device, its underruns and how it plays
    /// </summary>
    private void Draw()
    {
        bool phone = !this._server.Remote;
        SignalPathPresence? signalPath = this._server.TargetStatus?.SignalPath;
        SignalPathView? path = signalPath is null ? null : new PhoneSignalPath(this._pathTexts, this._formats, phone, this._status.AndroidVolume).Describe(signalPath, null);
        List<SignalPathRow> rows = new List<SignalPathRow>(path?.Items ?? Array.Empty<SignalPathRow>());

        if (phone)
        {
            ulong? underruns = this._status.Underruns;
            List<SignalPathChip> phoneChips = new List<SignalPathChip>();

            if (underruns is not null)
                phoneChips.Add(new SignalPathChip(this._pathTexts["signalPath.underruns", this._formats.NumberLabel(underruns.Value)], Danger: underruns.Value > 0));
            rows.Add(new SignalPathRow(
                PHONE_KEY, this._texts["signalPath.phone"], this._status.Output, phoneChips, Array.Empty<SignalPathFact>(), string.Empty, underruns > 0,
                Array.Empty<SignalPathRow>(), this._status.Playing(this._volume)));
        }
        if (this._chain.Show(this._status.State, this._status.StateTone, path?.Clipping == true ? this._pathTexts["signalPath.clipping"].Value : null, path?.Route, rows))
            this._builds++;
        else
            this._updates++;
    }

    #endregion
}
