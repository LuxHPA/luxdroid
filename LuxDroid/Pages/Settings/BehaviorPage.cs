// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxDroid.Settings;
using LuxDroid.Design;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// How the player lives with the DAC, the recent apps, the calls and the other apps. The DAC is released
/// while the music server pauses: with a music server that keeps playing there is nothing to release.
/// </summary>
public sealed class BehaviorPage : SettingsFormPage
{
    #region Class fields

    /// <summary>
    /// Whether the app starts when Android starts it for a DAC just plugged in
    /// </summary>
    private readonly ToggleRow _startOnAttach;

    /// <summary>
    /// Whether removing the app from the recent apps stops the player
    /// </summary>
    private readonly ToggleRow _stopOnTaskRemoval;

    /// <summary>
    /// What a call does to the music server
    /// </summary>
    private readonly Select<OnCall> _onCall;

    /// <summary>
    /// What another app playing does to the music server
    /// </summary>
    private readonly Select<OnOtherApp> _onOtherApp;

    /// <summary>
    /// Whether a call releases the USB DAC until it ends
    /// </summary>
    private readonly ToggleRow _releaseOnCall;

    /// <summary>
    /// Whether another app taking the audio focus releases the USB DAC
    /// </summary>
    private readonly ToggleRow _releaseOnOtherApp;

    /// <summary>
    /// Whether the player gives its USB DAC to Android while the app is off the screen
    /// </summary>
    private readonly ToggleRow _releaseOnHome;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="settings">The settings</param>
    public BehaviorPage(IStringLocalizer<AppTexts> texts, AppSettingsStore settings)
        : base(texts, settings, texts["settings.behavior"], null)
    {
        BehaviorSettings behavior = settings.Behavior;
        this._startOnAttach = new ToggleRow(texts["behavior.startOnAttach"], behavior.StartOnAttach);
        this._stopOnTaskRemoval = new ToggleRow(texts["behavior.stopOnTaskRemoval"], behavior.StopOnTaskRemoval);
        this._onCall = new Select<OnCall>(texts["behavior.phoneCalls"], OnCallChoices(texts), behavior.OnCall);
        this._onOtherApp = new Select<OnOtherApp>(texts["behavior.otherApps"], OnOtherAppChoices(texts), behavior.OnOtherApp);
        this._releaseOnCall = new ToggleRow(texts["behavior.releaseOnCall"], behavior.ReleaseOnCall);
        this._releaseOnOtherApp = new ToggleRow(texts["behavior.releaseOnOtherApp"], behavior.ReleaseOnOtherApp);
        this._releaseOnHome = new ToggleRow(texts["behavior.releaseOnHome"], behavior.ReleaseOnHome);
        this.AddFields(
            this._startOnAttach, this._stopOnTaskRemoval, this._onCall, this._onOtherApp, this._releaseOnCall, this._releaseOnOtherApp,
            this._releaseOnHome);
        this._onCall.Changed += this.Enable;
        this._onOtherApp.Changed += this.Enable;
        this.Enable();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// What a call does to the music server, with the labels of the settings
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <returns>The choices</returns>
    public static List<Choice<OnCall>> OnCallChoices(IStringLocalizer<AppTexts> texts)
    {
        return new List<Choice<OnCall>>
        {
            new Choice<OnCall>(OnCall.PauseAndResume, texts["behavior.pauseAndResume"]),
            new Choice<OnCall>(OnCall.Pause, texts["behavior.pause"]),
            new Choice<OnCall>(OnCall.KeepPlaying, texts["behavior.keepPlaying"]),
        };
    }

    /// <summary>
    /// What another app playing does to the music server, with the labels of the settings
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <returns>The choices</returns>
    public static List<Choice<OnOtherApp>> OnOtherAppChoices(IStringLocalizer<AppTexts> texts)
    {
        return new List<Choice<OnOtherApp>>
        {
            new Choice<OnOtherApp>(OnOtherApp.Pause, texts["behavior.pause"]),
            new Choice<OnOtherApp>(OnOtherApp.KeepPlaying, texts["behavior.keepPlaying"]),
        };
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override bool Collect()
    {
        this.Settings.Save(new BehaviorSettings(
            this._startOnAttach.On, this._stopOnTaskRemoval.On, this._onCall.Value, this._onOtherApp.Value, this._releaseOnCall.On,
            this._releaseOnOtherApp.On, this._releaseOnHome.On));
        return true;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Enables the release of the DAC only where the music server pauses
    /// </summary>
    private void Enable()
    {
        this._releaseOnCall.Enabled = this._onCall.Value != OnCall.KeepPlaying;
        this._releaseOnOtherApp.Enabled = this._onOtherApp.Value != OnOtherApp.KeepPlaying;
    }

    #endregion
}
