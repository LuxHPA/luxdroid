// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.LifecycleEvents;
using LuxDroid.Design;
using LuxDroid.Host;
using LuxDroid.Localization;
using LuxDroid.Pages;
using LuxDroid.Pages.Music;
using LuxDroid.Pages.Player;
using LuxDroid.Pages.Settings;
using LuxDroid.Platform;
using LuxDroid.Server;
using LuxDroid.Settings;
using LuxHPA.Api.Presentation;

namespace LuxDroid;

/// <summary>
/// Builds the app: its native pages and their services
/// </summary>
public static class MauiProgram
{
    #region Public methods

    /// <summary>
    /// Creates the app with its services and starts the Android drivers of the output library
    /// </summary>
    /// <returns>The app</returns>
    public static MauiApp CreateMauiApp()
    {
        MauiAppBuilder builder = MauiApp.CreateBuilder();
        MauiApp app;

        builder.UseMauiApp<App>();
        builder.ConfigureMauiHandlers(handlers =>
        {
            handlers.AddHandler<NativeView, NativeViewHandler>();
            handlers.AddHandler<PageContent, PageContentHandler>();
        });
        LuxHandlers.Register();
        builder.ConfigureLifecycleEvents(events => events.AddAndroid(android => android.OnActivityResult(
            (activity, requestCode, resultCode, data) =>
                IPlatformApplication.Current?.Services.GetRequiredService<DocumentSaver>().Picked(requestCode, resultCode, data))));
        builder.Services.AddLocalization();
        builder.Services.AddSingleton<IStringLocalizer<AppTexts>, ApplicationTexts<AppTexts, AppTexts>>();
        builder.Services.AddSingleton<IStringLocalizer<PresentationTexts>, ApplicationTexts<AppTexts, PresentationTexts>>();
        builder.Services.AddLuxDroidPlatform();
        builder.Services.AddSingleton(Preferences.Default);
        builder.Services.AddSingleton(SecureStorage.Default);
        builder.Services.AddSingleton(FileSystem.Current);
        builder.Services.AddSingleton<WindowMetrics>();
        builder.Services.AddSingleton<LFrame>();
        builder.Services.AddSingleton<AppSettingsStore>();
        builder.Services.AddSingleton<LuxDspCookies>();
        builder.Services.AddSingleton<LuxDspTrust>();
        builder.Services.AddSingleton<DocumentSaver>();
        builder.Services.AddSingleton<LuxDspClient>();
        builder.Services.AddSingleton<LiveHub>();
        builder.Services.AddSingleton<PhoneServer>();
        builder.Services.AddTransient<HomePage>();
        builder.Services.AddSingleton<Formats>();
        builder.Services.AddSingleton<MusicServerImages>();
        builder.Services.AddSingleton<MusicCommands>();
        builder.Services.AddSingleton<MusicNavigator>();
        builder.Services.AddSingleton<LibraryPages>();
        builder.Services.AddSingleton<PhoneStatus>();
        builder.Services.AddSingleton<FootPlayer>();
        builder.Services.AddTransient<SettingsPage>();
        builder.Services.AddTransient<SourcePage>();
        builder.Services.AddTransient<OutputPage>();
        builder.Services.AddTransient<VolumePage>();
        builder.Services.AddTransient<UsbPage>();
        builder.Services.AddTransient<BuiltInDacPage>();
        builder.Services.AddTransient<BehaviorPage>();
        builder.Services.AddTransient<AdvancedPage>();
        builder.Services.AddTransient<DiagnosticsPage>();
        builder.Services.AddTransient<LuxDspAdminPage>();
#if DEBUG
        builder.Logging.AddDebug();
#endif
        app = builder.Build();
        app.Services.GetRequiredService<OutputCallbacks>().Start();
        return app;
    }

    #endregion
}
