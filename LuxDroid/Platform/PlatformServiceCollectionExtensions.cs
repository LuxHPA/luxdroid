// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Logging;
using LuxDroid.Core;
using LuxDroid.Playback;

namespace LuxDroid.Platform;

/// <summary>
/// Registers the services of the phone: the visibility of the app, the output library, the player, the play test and
/// the diagnostic log
/// </summary>
public static class PlatformServiceCollectionExtensions
{
    #region Public methods

    /// <summary>
    /// Registers the services the app runs the player and the diagnostics with. The diagnostic log takes the lines of
    /// the app down to its own level, debug until the player connects, and the warnings of the frameworks.
    /// </summary>
    /// <param name="services">The services of the app</param>
    /// <returns><paramref name="services"/></returns>
    public static IServiceCollection AddLuxDroidPlatform(this IServiceCollection services)
    {
        services.AddSingleton<DiagnosticLog>();
        services.AddSingleton<ILoggerProvider>(provider => provider.GetRequiredService<DiagnosticLog>());
        // The logging of the app: MAUI registers loggers that write nothing in its place; the diagnostic log narrows
        // the lines of the app to the level of the player
        services.AddLogging(logging => logging.AddFilter<DiagnosticLog>(null, LogLevel.Warning).AddFilter<DiagnosticLog>(nameof(LuxDroid), LogLevel.Debug));
        services.AddSingleton<AppVisibility>();
        services.AddSingleton<OutputCallbacks>();
        services.AddSingleton<LuxDroidPlayer>();
        services.AddSingleton(provider => new PlayTest(path => Android.App.Application.Context.Assets!.Open(path), provider.GetRequiredService<ILogger<PlayTest>>()));
        services.AddSingleton<LuxDroidHost>();
        return services;
    }

    #endregion
}
