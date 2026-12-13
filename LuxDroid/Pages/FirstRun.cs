using LuxDroid.Pages.Settings;

namespace LuxDroid.Pages;

/// <summary>
/// The first run: Source, then Output, each with «Continue», then the tabs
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
        source = ActivatorUtilities.CreateInstance<SourcePage>(services, (Func<Task>)(() => source!.Navigation.PushAsync(
            ActivatorUtilities.CreateInstance<OutputPage>(services, (Func<Task>)(() =>
            {
                Application.Current!.Windows[0].Page = new TabsPage(services);
                return Task.CompletedTask;
            })))));
        return source;
    }
}
