namespace LuxDroid.Pages.Player;

/// <summary>
/// The player at full screen, over the pages of the music tabs: Back, the arrow and a drag down close it
/// </summary>
public sealed class PlayerPage : ContentPage
{
    /// <summary>
    /// Creates the page
    /// </summary>
    /// <param name="services">The services of the app</param>
    public PlayerPage(IServiceProvider services)
    {
        NavigationPage.SetHasNavigationBar(this, false);
        this.Content = new PlayerView(services, () => _ = this.Navigation.PopModalAsync());
    }
}
