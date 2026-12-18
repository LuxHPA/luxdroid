// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Design;
using LuxDroid.Pages.Settings;

namespace LuxDroid.Pages;

/// <summary>
/// The first run: Source, then Output, each with «Continue», then the tabs. The frame shows the stem without
/// destinations and the foot without a track.
/// </summary>
public static class FirstRun
{
    /// <summary>
    /// The first page of the first run
    /// </summary>
    /// <param name="services">The services of the app, with its pages</param>
    /// <returns>The page of the source</returns>
    public static Page Start(IServiceProvider services)
    {
        SourcePage? source = null;

        services.GetRequiredService<LFrame>().Mode = FrameMode.FirstRun;
        source = ActivatorUtilities.CreateInstance<SourcePage>(services, (Func<Task>)(() => source!.Navigation.PushAsync(
            ActivatorUtilities.CreateInstance<OutputPage>(services, (Func<Task>)(() =>
            {
                Application.Current!.Windows[0].Page = new TabsPage(services);
                return Task.CompletedTask;
            })))));
        return source;
    }
}
