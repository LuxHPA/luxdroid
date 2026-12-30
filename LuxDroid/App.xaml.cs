// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Design;
using LuxDroid.Localization;
using LuxDroid.Pages;
using LuxDroid.Pages.Player;
using LuxDroid.Playback;
using LuxDroid.Server;
using LuxDroid.Settings;
using LuxDroid.Theme;
using LuxHPA.Api.Presentation;

namespace LuxDroid;

/// <summary>
/// The MAUI application, in the theme of the settings, with one window: the first run until a LuxDSP is set, then
/// the tabs. The errors of the player of the phone, and the tracks the player the app controls could not play, come as a
/// Snackbar over any page.
/// </summary>
public partial class App : Application
{
    #region Class fields

    /// <summary>
    /// The services of the app, with its pages
    /// </summary>
    private readonly IServiceProvider _services;

    /// <summary>
    /// The settings of the app
    /// </summary>
    private readonly AppSettingsStore _settings;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the application and opens LuxDSP
    /// </summary>
    /// <param name="services">The services of the app, with its pages</param>
    public App(IServiceProvider services)
    {
        IStringLocalizer<AppTexts> texts;

        this._services = services;
        this._settings = services.GetRequiredService<AppSettingsStore>();
        this.InitializeComponent();
        NightMode.Apply(this._settings.Advanced.Theme);
        // A modal page opens in a window of its own, which takes the volume keys as the activity does
        this.ModalPushed += (_, _) =>
        {
            if (Microsoft.Maui.ApplicationModel.Platform.CurrentActivity is Android.App.Activity activity)
                Platform.PlaybackService.HandKeys(activity);
        };
        texts = services.GetRequiredService<IStringLocalizer<AppTexts>>();
        services.GetRequiredService<LuxDroidHost>().Message += message => MainThread.BeginInvokeOnMainThread(
            () => Snackbar.Show(
                message.Kind switch
                {
                    PlayerMessageKind.StartFailed => texts["player.startFailed", message.Text],
                    PlayerMessageKind.Ended => texts["player.failed", message.Text],
                    _ => message.Text,
                },
                error: true));
        services.GetRequiredService<PhoneServer>().TrackFailed +=
            title => Snackbar.Show(texts.TrackFailure(title), error: true);
        services.GetRequiredService<PhoneServer>().SignInNeeded += () => SignInSheet.Show(services);
        services.GetRequiredService<PhoneServer>().Start();
        services.GetRequiredService<FootPlayer>().Start();
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override Window CreateWindow(IActivationState? activationState)
    {
        Page root;
        Window window;

        // A new theme of Android creates the activity again, and MAUI reads the theme of Android only at start or on a
        // configuration change the activity handles
        ((IApplication)this).ThemeChanged();
        root = this._settings.Source.Chosen ? new TabsPage(this._services) : new NavigationPage(FirstRun.Start(this._services));
        window = new Window(root) { Title = "LuxDroid" };
        // The pages let go of their views while the services of the window are there: MAUI disposes them as the window
        // goes, before the views of the tabs go, and a tab that never came in front ends its first navigation as its
        // view goes. The window goes at the stop of an activity that finishes, otherwise at its destruction.
        window.Destroying += (_, _) => window.Page?.DisconnectHandlers();
        this._services.GetRequiredService<WindowMetrics>().Follow(window);
        return window;
    }

    #endregion
}
